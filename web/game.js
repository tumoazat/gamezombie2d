/**
 * Dark Anime Pixel Survival - 3 Floors x 3 Stages Tactical Roguelite Engine
 * Upgrades:
 * 1. Towering Giant Boss (Scale 0.74, Radius 35) with 5 distinct telegraphed movesets:
 *    - LEAP SLAM: Locks onto player's zone with shrinking red target ring, leaps high in a parabolic arc, smashes down destroying props & triggering shockwave!
 *    - BULLDOZER CHARGE: Draws a long red charge corridor towards player, then rushes at 340 px/s crushing everything in path!
 *    - TOXIC MORTAR BARRAGE: Fires 3-5 airborne acid bombs landing around player with target warnings, creating bubbling acid pools!
 *    - SEISMIC RADIAL SLAM: AoE ground slam + ring of 8-12 toxic bone shards bursting outward in 360 degrees!
 *    - BRUTAL ARM SWEEP: Wide frontal cone slash with heavy knockback!
 * 2. Scarce Ammo & Limited Tactical Crafting:
 *    - Low starting reserve ammo (Pistol: 12+24, Shotgun: 6+10, SMG: 30+45). No free mag refill between stages.
 *    - Enemies & crates drop Scrap Metal (Outpost_Scrap_Metal) and Gunpowder (Outpost_Gunpowder).
 *    - Crafting [C] requires 6 Scrap + 1 Gunpowder (or 10 Scrap), gives fixed batch (+12 Pistol / +5 Shotgun / +24 SMG), and is strictly capped at 3 crafts per stage (modifiable by Buff Cards)!
 */

(function () {
  'use strict';

  const canvas = document.getElementById('gameCanvas');
  const ctx = canvas.getContext('2d');
  ctx.imageSmoothingEnabled = false;
  const assetStatusEl = document.getElementById('assetStatus');

  const V_WIDTH = 480;
  const V_HEIGHT = 270;
  const WORLD_W = 960;
  const WORLD_H = 640;
  const TILE_SIZE = 32;

  // ==========================================
  // 1. PROCEDURAL WEB AUDIO SYNTHESIZER & SPATIAL AUDIO
  // ==========================================
  let audioCtx = null;
  let isAudioMuted = false;
  let sfxMasterGain = null;
  let bgmMasterGain = null;
  let bgmOsc1 = null;
  let bgmOsc2 = null;
  let bgmLfo = null;
  let bgmFilter = null;
  let bgmPulseTimer = null;
  let isBgmRunning = false;
  let sharedNoiseBuffer = null;
  const rawAudio = {};
  const loadedAudioBuffers = {};
  const loadingAudioKeys = new Set();
  const activeVoices = {};

  function findAudioOnsetSeconds(audioBuffer, threshold = 0.035) {
    try {
      const data = audioBuffer.getChannelData(0);
      const sr = audioBuffer.sampleRate;
      for (let i = 0; i < data.length; i++) {
        if (Math.abs(data[i]) >= threshold) {
          return Math.max(0, (i / sr) - 0.004);
        }
      }
    } catch (_) {}
    return 0;
  }

  function preloadAudioClip(key, url) {
    if (!audioCtx || loadingAudioKeys.has(key) || loadedAudioBuffers[key]) return;
    loadingAudioKeys.add(key);
    (rawAudio[key]
      ? Promise.resolve(rawAudio[key].slice(0))
      : fetch(url).then(res => {
          if (!res.ok) throw new Error('Audio not found: ' + url);
          return res.arrayBuffer();
        }))
      .then(buf => audioCtx.decodeAudioData(buf))
      .then(decoded => {
        loadedAudioBuffers[key] = {
          buffer: decoded,
          onset: findAudioOnsetSeconds(decoded)
        };
      })
      .catch((err) => {
        console.warn('[Audio] Failed to load clip ' + key + ':', err);
        loadingAudioKeys.delete(key);
      });
  }

  function stopVoiceChannel(voiceChannel) {
    if (!audioCtx || !voiceChannel || !activeVoices[voiceChannel]) return;
    const now = audioCtx.currentTime;
    const v = activeVoices[voiceChannel];
    try {
      v.gain.gain.cancelScheduledValues(now);
      v.gain.gain.setValueAtTime(Math.max(0.0001, v.gain.gain.value), now);
      v.gain.gain.linearRampToValueAtTime(0.0001, now + 0.015);
      v.src.stop(now + 0.02);
    } catch (_) {}
    activeVoices[voiceChannel] = null;
  }

  function playTrimmedBuffer(key, volume, maxDuration, fadeOutSec, voiceChannel, sourceX) {
    const entry = loadedAudioBuffers[key];
    if (!entry || !entry.buffer || !audioCtx) return false;
    const now = audioCtx.currentTime;

    // Choke previous voice on the same channel with a snappy 15ms crossfade to eliminate muddy overlap
    if (voiceChannel && activeVoices[voiceChannel]) {
      const prev = activeVoices[voiceChannel];
      try {
        prev.gain.gain.cancelScheduledValues(now);
        prev.gain.gain.setValueAtTime(Math.max(0.0001, prev.gain.gain.value), now);
        prev.gain.gain.linearRampToValueAtTime(0.0001, now + 0.015);
        prev.src.stop(now + 0.02);
      } catch (_) {}
      activeVoices[voiceChannel] = null;
    }

    const availableDur = Math.max(0.05, entry.buffer.duration - entry.onset);
    const playDur = Math.min(maxDuration, availableDur);
    const fadeStart = now + Math.max(0.01, playDur - fadeOutSec);

    const src = audioCtx.createBufferSource();
    src.buffer = entry.buffer;
    const g = audioCtx.createGain();
    g.gain.setValueAtTime(volume, now);
    g.gain.setValueAtTime(volume, fadeStart);
    g.gain.exponentialRampToValueAtTime(0.001, now + playDur);

    src.connect(g);
    routeNode(g, sourceX);
    src.start(now, entry.onset, playDur);
    // Explicit hard stop guarantee so sound NEVER bleeds or hangs
    src.stop(now + playDur + 0.02);

    if (voiceChannel) {
      const voiceObj = { src, gain: g };
      activeVoices[voiceChannel] = voiceObj;
      src.onended = () => {
        if (activeVoices[voiceChannel] === voiceObj) {
          activeVoices[voiceChannel] = null;
        }
      };
    }
    return true;
  }

  function initAudio() {
    if (!audioCtx) {
      const AC = window.AudioContext || window.webkitAudioContext;
      if (AC) {
        audioCtx = new AC();
        sfxMasterGain = audioCtx.createGain();
        sfxMasterGain.gain.setValueAtTime(isAudioMuted ? 0 : 0.85, audioCtx.currentTime);
        sfxMasterGain.connect(audioCtx.destination);

        bgmMasterGain = audioCtx.createGain();
        bgmMasterGain.gain.setValueAtTime(isAudioMuted ? 0 : 0.12, audioCtx.currentTime);
        bgmMasterGain.connect(audioCtx.destination);

        // Pre-allocate shared white noise buffer for crisp procedural transients
        const noiseLen = Math.floor(audioCtx.sampleRate * 0.8);
        sharedNoiseBuffer = audioCtx.createBuffer(1, noiseLen, audioCtx.sampleRate);
        const nd = sharedNoiseBuffer.getChannelData(0);
        for (let i = 0; i < noiseLen; i++) {
          nd[i] = Math.random() * 2 - 1;
        }
      }
    }
    if (audioCtx) {
      // Resident Evil & Authentic Tactical Audio Suite Preload
      preloadAudioClip('pistol_matilda', 'audio/matilda-gun-sound-effect.mp3');
      preloadAudioClip('gun_m19', 'audio/m19-gun-sound-effect.mp3');
      preloadAudioClip('ui_select', 'audio/residentevil2-select.mp3');
      preloadAudioClip('pistol_tactical', 'audio/gunshot_pistol.wav');
      preloadAudioClip('shotgun_heavy', 'audio/gunshot_shotgun.wav');
      preloadAudioClip('rifle_punchy', 'audio/gunshot_rifle.wav');
      preloadAudioClip('zombie_growl_feral', 'audio/zombie_growl.wav');
      preloadAudioClip('zombie_snarl_attack', 'audio/zombie_attack.wav');
    }
    if (audioCtx && audioCtx.state === 'suspended') {
      audioCtx.resume();
    }
    if (audioCtx && !isBgmRunning && !isAudioMuted) {
      startProceduralBgm();
    }
  }

  function toggleAudioMute() {
    isAudioMuted = !isAudioMuted;
    if (audioCtx) {
      const now = audioCtx.currentTime;
      if (sfxMasterGain) {
        sfxMasterGain.gain.setTargetAtTime(isAudioMuted ? 0 : 0.85, now, 0.05);
      }
      if (bgmMasterGain) {
        bgmMasterGain.gain.setTargetAtTime(isAudioMuted ? 0 : 0.12, now, 0.05);
      }
    }
    updateAudioToggleButton();
    if (typeof player !== 'undefined' && player) {
      addFloatingText(isAudioMuted ? '🔇 ÂM THANH: TẮT' : '🔊 ÂM THANH: BẬT', player.x, player.y - 24, isAudioMuted ? '#f87171' : '#38bdf8');
    }
  }

  function updateAudioToggleButton() {
    const btn = document.getElementById('btn-audio-toggle');
    if (btn) {
      btn.innerHTML = isAudioMuted
        ? '<span>🔇</span> <span>ÂM THANH: TẮT</span>'
        : '<span>🔊</span> <span>ÂM THANH: BẬT</span>';
      btn.style.background = isAudioMuted ? 'rgba(239, 68, 68, 0.15)' : 'var(--bg-panel-elevated)';
      btn.style.color = isAudioMuted ? '#f87171' : 'var(--text-sub)';
      btn.style.borderColor = isAudioMuted ? 'rgba(239, 68, 68, 0.5)' : 'var(--border-subtle)';
    }
  }
  window.toggleAudioFromUI = function() {
    initAudio();
    toggleAudioMute();
  };

  function createSpatialPanner(sourceX) {
    if (!audioCtx || sourceX === undefined || sourceX === null) return null;
    try {
      if (audioCtx.createStereoPanner) {
        const panner = audioCtx.createStereoPanner();
        const pX = (typeof player !== 'undefined' && player) ? player.x : V_WIDTH / 2;
        const relX = (sourceX - pX) / 280;
        panner.pan.setValueAtTime(Math.max(-0.85, Math.min(0.85, relX)), audioCtx.currentTime);
        return panner;
      }
    } catch (_) {}
    return null;
  }

  function routeNode(node, sourceX) {
    const panner = createSpatialPanner(sourceX);
    const dest = sfxMasterGain || audioCtx.destination;
    if (panner) {
      node.connect(panner);
      panner.connect(dest);
    } else {
      node.connect(dest);
    }
  }

  function startProceduralBgm() {
    if (!audioCtx || isBgmRunning) return;
    try {
      isBgmRunning = true;
      const now = audioCtx.currentTime;

      // Dark tension drone: 2 detuned oscillators into modulated resonant lowpass
      bgmFilter = audioCtx.createBiquadFilter();
      bgmFilter.type = 'lowpass';
      bgmFilter.frequency.setValueAtTime(140, now);
      bgmFilter.Q.setValueAtTime(3.5, now);

      bgmOsc1 = audioCtx.createOscillator();
      bgmOsc1.type = 'sawtooth';
      bgmOsc1.frequency.setValueAtTime(55, now); // A1 note

      bgmOsc2 = audioCtx.createOscillator();
      bgmOsc2.type = 'triangle';
      bgmOsc2.frequency.setValueAtTime(55.6, now); // Detuned beat

      // Slow breathing LFO modulating filter cutoff
      bgmLfo = audioCtx.createOscillator();
      bgmLfo.type = 'sine';
      bgmLfo.frequency.setValueAtTime(0.09, now); // ~11s breathing sweep

      const lfoGain = audioCtx.createGain();
      lfoGain.gain.setValueAtTime(65, now);
      bgmLfo.connect(lfoGain);
      lfoGain.connect(bgmFilter.frequency);

      bgmOsc1.connect(bgmFilter);
      bgmOsc2.connect(bgmFilter);
      bgmFilter.connect(bgmMasterGain);

      bgmOsc1.start(now);
      bgmOsc2.start(now);
      bgmLfo.start(now);

      // Heartbeat pulse every 1.5s
      if (bgmPulseTimer) clearInterval(bgmPulseTimer);
      bgmPulseTimer = setInterval(() => {
        if (!audioCtx || isAudioMuted || gameState.status !== 'playing') return;
        const t = audioCtx.currentTime;
        try {
          const pulse = audioCtx.createOscillator();
          const pGain = audioCtx.createGain();
          pulse.type = 'sine';
          pulse.frequency.setValueAtTime(70, t);
          pulse.frequency.exponentialRampToValueAtTime(28, t + 0.25);
          pGain.gain.setValueAtTime(0.32, t);
          pGain.gain.exponentialRampToValueAtTime(0.001, t + 0.25);
          pulse.connect(pGain);
          pGain.connect(bgmMasterGain);
          pulse.start(t);
          pulse.stop(t + 0.25);
        } catch (_) {}
      }, 1500);
    } catch (_) {}
  }

  function playSound(type, sourceX = null) {
    if (!audioCtx || isAudioMuted) return;
    const now = audioCtx.currentTime;
    try {
      if (type === 'ui_select') {
        if (playTrimmedBuffer('ui_select', 0.55, 0.35, 0.08, 'ui', sourceX)) {
          return;
        }
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(880, now);
        osc.frequency.setValueAtTime(1320, now + 0.05);
        g.gain.setValueAtTime(0.25, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.12);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.12);
        return;
      } else if (type === 'pistol') {
        const isEnemyShot = sourceX !== null && sourceX !== undefined;
        if (playTrimmedBuffer('pistol_matilda', isEnemyShot ? 0.45 : 0.72, 0.22, 0.05, isEnemyShot ? 'enemy_gun' : 'player_gun', sourceX)) {
          return;
        }
        if (playTrimmedBuffer('pistol_tactical', isEnemyShot ? 0.45 : 0.70, 0.20, 0.05, isEnemyShot ? 'enemy_gun' : 'player_gun', sourceX)) {
          return;
        }
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(380, now);
        osc.frequency.exponentialRampToValueAtTime(65, now + 0.12);
        gain.gain.setValueAtTime(0.32, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.12);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.12);

        if (sharedNoiseBuffer) {
          const noise = audioCtx.createBufferSource();
          noise.buffer = sharedNoiseBuffer;
          const nGain = audioCtx.createGain();
          nGain.gain.setValueAtTime(0.24, now);
          nGain.gain.exponentialRampToValueAtTime(0.01, now + 0.03);
          noise.connect(nGain);
          routeNode(nGain, sourceX);
          noise.start(now);
          noise.stop(now + 0.03);
        }
      } else if (type === 'shotgun') {
        if (playTrimmedBuffer('shotgun_heavy', 0.88, 0.46, 0.10, 'player_gun', sourceX)) {
          return;
        }
        if (playTrimmedBuffer('gun_m19', 0.80, 0.42, 0.10, 'player_gun', sourceX)) {
          return;
        }
        // Sub-bass heavy boom
        const osc = audioCtx.createOscillator();
        const oscGain = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(145, now);
        osc.frequency.exponentialRampToValueAtTime(32, now + 0.28);
        oscGain.gain.setValueAtTime(0.65, now);
        oscGain.gain.exponentialRampToValueAtTime(0.01, now + 0.28);
        osc.connect(oscGain);
        routeNode(oscGain, sourceX);
        osc.start(now);
        osc.stop(now + 0.28);

        if (sharedNoiseBuffer) {
          const noise = audioCtx.createBufferSource();
          noise.buffer = sharedNoiseBuffer;
          const nGain = audioCtx.createGain();
          nGain.gain.setValueAtTime(0.60, now);
          nGain.gain.exponentialRampToValueAtTime(0.01, now + 0.22);
          noise.connect(nGain);
          routeNode(nGain, sourceX);
          noise.start(now);
          noise.stop(now + 0.22);
        }
      } else if (type === 'smg') {
        if (playTrimmedBuffer('rifle_punchy', 0.68, 0.11, 0.025, 'player_gun', sourceX)) {
          return;
        }
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(540, now);
        osc.frequency.exponentialRampToValueAtTime(95, now + 0.075);
        gain.gain.setValueAtTime(0.24, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.075);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.075);

        if (sharedNoiseBuffer) {
          const noise = audioCtx.createBufferSource();
          noise.buffer = sharedNoiseBuffer;
          const nGain = audioCtx.createGain();
          nGain.gain.setValueAtTime(0.20, now);
          nGain.gain.exponentialRampToValueAtTime(0.01, now + 0.04);
          noise.connect(nGain);
          routeNode(nGain, sourceX);
          noise.start(now);
          noise.stop(now + 0.04);
        }
      } else if (type === 'melee_push') {
        // Heavy low-end impact whoosh
        const osc = audioCtx.createOscillator();
        const oscGain = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(210, now);
        osc.frequency.exponentialRampToValueAtTime(38, now + 0.22);
        oscGain.gain.setValueAtTime(0.55, now);
        oscGain.gain.exponentialRampToValueAtTime(0.01, now + 0.22);
        osc.connect(oscGain);
        routeNode(oscGain, sourceX);
        osc.start(now);
        osc.stop(now + 0.22);

        // Punchy impact crunch
        const len = Math.floor(audioCtx.sampleRate * 0.14);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.exp(-i / (audioCtx.sampleRate * 0.035));
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const filter = audioCtx.createBiquadFilter();
        filter.type = 'lowpass';
        filter.frequency.setValueAtTime(320, now);
        const nGain = audioCtx.createGain();
        nGain.gain.setValueAtTime(0.48, now);
        nGain.gain.exponentialRampToValueAtTime(0.01, now + 0.14);
        noise.connect(filter);
        filter.connect(nGain);
        routeNode(nGain, sourceX);
        noise.start(now);
      } else if (type === 'craft') {
        // Metallic ratchet & magazine reload (2 consecutive ticks)
        const osc1 = audioCtx.createOscillator();
        const g1 = audioCtx.createGain();
        osc1.type = 'sine';
        osc1.frequency.setValueAtTime(1400, now);
        osc1.frequency.setValueAtTime(1100, now + 0.03);
        g1.gain.setValueAtTime(0.25, now);
        g1.gain.exponentialRampToValueAtTime(0.01, now + 0.07);
        osc1.connect(g1);
        routeNode(g1, sourceX);
        osc1.start(now);
        osc1.stop(now + 0.07);

        const osc2 = audioCtx.createOscillator();
        const g2 = audioCtx.createGain();
        osc2.type = 'square';
        osc2.frequency.setValueAtTime(780, now + 0.08);
        osc2.frequency.setValueAtTime(520, now + 0.14);
        g2.gain.setValueAtTime(0.28, now + 0.08);
        g2.gain.exponentialRampToValueAtTime(0.01, now + 0.20);
        osc2.connect(g2);
        routeNode(g2, sourceX);
        osc2.start(now + 0.08);
        osc2.stop(now + 0.20);
      } else if (type === 'dodge') {
        // Rushing air whoosh + cloth rustle + soft landing thud
        const len = Math.floor(audioCtx.sampleRate * 0.24);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.sin((i / len) * Math.PI);
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const filter = audioCtx.createBiquadFilter();
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(500, now);
        filter.frequency.exponentialRampToValueAtTime(1050, now + 0.09);
        filter.frequency.exponentialRampToValueAtTime(300, now + 0.24);
        filter.Q.setValueAtTime(2.2, now);
        const gain = audioCtx.createGain();
        gain.gain.setValueAtTime(0.40, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.24);
        noise.connect(filter);
        filter.connect(gain);
        routeNode(gain, sourceX);
        noise.start(now);

        // Quick boot roll thump at 0.14s
        const thump = audioCtx.createOscillator();
        const tG = audioCtx.createGain();
        thump.type = 'sine';
        thump.frequency.setValueAtTime(110, now + 0.14);
        thump.frequency.exponentialRampToValueAtTime(42, now + 0.23);
        tG.gain.setValueAtTime(0.28, now + 0.14);
        tG.gain.exponentialRampToValueAtTime(0.01, now + 0.23);
        thump.connect(tG);
        routeNode(tG, sourceX);
        thump.start(now + 0.14);
        thump.stop(now + 0.23);
      } else if (type === 'melee_impact') {
        // Meaty knockback connection crunch
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(175, now);
        osc.frequency.exponentialRampToValueAtTime(45, now + 0.14);
        g.gain.setValueAtTime(0.50, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.14);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.14);
      } else if (type === 'player_bite') {
        if (playTrimmedBuffer('zombie_snarl_attack', 0.85, 0.45, 0.10, 'creature_bite', sourceX)) {
          return;
        }
        // Sharp zombie bite chomp + flesh tear + female pain gasp
        const len = Math.floor(audioCtx.sampleRate * 0.16);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.exp(-i / (audioCtx.sampleRate * 0.045));
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const nFilter = audioCtx.createBiquadFilter();
        nFilter.type = 'bandpass';
        nFilter.frequency.setValueAtTime(1100, now);
        nFilter.Q.setValueAtTime(1.8, now);
        const nGain = audioCtx.createGain();
        nGain.gain.setValueAtTime(0.55, now);
        nGain.gain.exponentialRampToValueAtTime(0.01, now + 0.16);
        noise.connect(nFilter);
        nFilter.connect(nGain);
        routeNode(nGain, sourceX);
        noise.start(now);

        // Female pain vocal gasp (560Hz -> 290Hz)
        const vox = audioCtx.createOscillator();
        const vFilter = audioCtx.createBiquadFilter();
        const vGain = audioCtx.createGain();
        vox.type = 'sawtooth';
        vox.frequency.setValueAtTime(560, now + 0.03);
        vox.frequency.exponentialRampToValueAtTime(280, now + 0.24);
        vFilter.type = 'bandpass';
        vFilter.frequency.setValueAtTime(950, now + 0.03);
        vFilter.Q.setValueAtTime(3.0, now + 0.03);
        vGain.gain.setValueAtTime(0.01, now + 0.03);
        vGain.gain.linearRampToValueAtTime(0.36, now + 0.07);
        vGain.gain.exponentialRampToValueAtTime(0.01, now + 0.25);
        vox.connect(vFilter);
        vFilter.connect(vGain);
        routeNode(vGain, sourceX);
        vox.start(now + 0.03);
        vox.stop(now + 0.25);
      } else if (type === 'player_hurt') {
        // Bullet/explosion/boss impact + sharp gasp
        const thud = audioCtx.createOscillator();
        const tG = audioCtx.createGain();
        thud.type = 'sawtooth';
        thud.frequency.setValueAtTime(160, now);
        thud.frequency.exponentialRampToValueAtTime(48, now + 0.14);
        tG.gain.setValueAtTime(0.38, now);
        tG.gain.exponentialRampToValueAtTime(0.01, now + 0.14);
        thud.connect(tG);
        routeNode(tG, sourceX);
        thud.start(now);
        thud.stop(now + 0.14);

        const vox = audioCtx.createOscillator();
        const vFilter = audioCtx.createBiquadFilter();
        const vGain = audioCtx.createGain();
        vox.type = 'triangle';
        vox.frequency.setValueAtTime(490, now + 0.02);
        vox.frequency.exponentialRampToValueAtTime(250, now + 0.18);
        vFilter.type = 'bandpass';
        vFilter.frequency.setValueAtTime(880, now + 0.02);
        vGain.gain.setValueAtTime(0.30, now + 0.02);
        vGain.gain.exponentialRampToValueAtTime(0.01, now + 0.18);
        vox.connect(vFilter);
        vFilter.connect(vGain);
        routeNode(vGain, sourceX);
        vox.start(now + 0.02);
        vox.stop(now + 0.18);
      } else if (type === 'player_death') {
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(320, now);
        osc.frequency.exponentialRampToValueAtTime(42, now + 0.75);
        g.gain.setValueAtTime(0.45, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.75);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.75);
      } else if (type === 'zombie_growl' || type === 'growl_shambler') {
        if (playTrimmedBuffer('zombie_growl_feral', 0.65, 0.85, 0.20, 'zombie_growl', sourceX)) {
          return;
        }
        // Classic slow guttural shambler groan
        const carrier = audioCtx.createOscillator();
        const mod = audioCtx.createOscillator();
        const modGain = audioCtx.createGain();
        const cGain = audioCtx.createGain();
        const filter = audioCtx.createBiquadFilter();

        carrier.type = 'sawtooth';
        carrier.frequency.setValueAtTime(78, now);
        carrier.frequency.exponentialRampToValueAtTime(55, now + 0.48);

        mod.type = 'sine';
        mod.frequency.setValueAtTime(14, now);
        modGain.gain.setValueAtTime(36, now);

        filter.type = 'lowpass';
        filter.frequency.setValueAtTime(380, now);

        cGain.gain.setValueAtTime(0.01, now);
        cGain.gain.linearRampToValueAtTime(0.28, now + 0.12);
        cGain.gain.exponentialRampToValueAtTime(0.01, now + 0.48);

        mod.connect(modGain);
        modGain.connect(carrier.frequency);
        carrier.connect(filter);
        filter.connect(cGain);
        routeNode(cGain, sourceX);

        carrier.start(now);
        mod.start(now);
        carrier.stop(now + 0.48);
        mod.stop(now + 0.48);
      } else if (type === 'growl_runner') {
        // Feral high-pitched screech & hiss for fast Runner
        const osc = audioCtx.createOscillator();
        const mod = audioCtx.createOscillator();
        const modG = audioCtx.createGain();
        const filter = audioCtx.createBiquadFilter();
        const g = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(240, now);
        osc.frequency.exponentialRampToValueAtTime(460, now + 0.12);
        osc.frequency.exponentialRampToValueAtTime(180, now + 0.34);
        mod.type = 'square';
        mod.frequency.setValueAtTime(32, now);
        modG.gain.setValueAtTime(55, now);
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(950, now);
        filter.Q.setValueAtTime(2.5, now);
        g.gain.setValueAtTime(0.01, now);
        g.gain.linearRampToValueAtTime(0.26, now + 0.06);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.34);
        mod.connect(modG);
        modG.connect(osc.frequency);
        osc.connect(filter);
        filter.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        mod.start(now);
        osc.stop(now + 0.34);
        mod.stop(now + 0.34);
      } else if (type === 'growl_tank') {
        // Deep heavy sub-bass beastly rumble for Tank
        const osc = audioCtx.createOscillator();
        const mod = audioCtx.createOscillator();
        const modG = audioCtx.createGain();
        const filter = audioCtx.createBiquadFilter();
        const g = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(56, now);
        osc.frequency.exponentialRampToValueAtTime(34, now + 0.58);
        mod.type = 'sine';
        mod.frequency.setValueAtTime(9, now);
        modG.gain.setValueAtTime(22, now);
        filter.type = 'lowpass';
        filter.frequency.setValueAtTime(240, now);
        g.gain.setValueAtTime(0.01, now);
        g.gain.linearRampToValueAtTime(0.42, now + 0.14);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.58);
        mod.connect(modG);
        modG.connect(osc.frequency);
        osc.connect(filter);
        filter.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        mod.start(now);
        osc.stop(now + 0.58);
        mod.stop(now + 0.58);
      } else if (type === 'growl_spitter') {
        // Wet bubbling acid gurgle
        const osc = audioCtx.createOscillator();
        const lfo = audioCtx.createOscillator();
        const lfoG = audioCtx.createGain();
        const filter = audioCtx.createBiquadFilter();
        const g = audioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(190, now);
        osc.frequency.exponentialRampToValueAtTime(120, now + 0.36);
        lfo.type = 'sine';
        lfo.frequency.setValueAtTime(22, now);
        lfoG.gain.setValueAtTime(380, now);
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(620, now);
        filter.Q.setValueAtTime(5.5, now);
        g.gain.setValueAtTime(0.28, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.36);
        lfo.connect(lfoG);
        lfoG.connect(filter.frequency);
        osc.connect(filter);
        filter.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        lfo.start(now);
        osc.stop(now + 0.36);
        lfo.stop(now + 0.36);
      } else if (type === 'growl_juggernaut') {
        // Muffled helmet breathing + metallic stomp
        const osc = audioCtx.createOscillator();
        const filter = audioCtx.createBiquadFilter();
        const g = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(66, now);
        osc.frequency.exponentialRampToValueAtTime(44, now + 0.42);
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(320, now);
        filter.Q.setValueAtTime(4.0, now);
        g.gain.setValueAtTime(0.32, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.42);
        osc.connect(filter);
        filter.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.42);
      } else if (type === 'armor_clang') {
        // Metallic ricochet ping off riot armor
        const o1 = audioCtx.createOscillator();
        const o2 = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        o1.type = 'square';
        o2.type = 'triangle';
        o1.frequency.setValueAtTime(1380, now);
        o2.frequency.setValueAtTime(2190, now);
        g.gain.setValueAtTime(0.22, now);
        g.gain.exponentialRampToValueAtTime(0.008, now + 0.14);
        o1.connect(g);
        o2.connect(g);
        routeNode(g, sourceX);
        o1.start(now);
        o2.start(now);
        o1.stop(now + 0.14);
        o2.stop(now + 0.14);
      } else if (type === 'soldier_radio') {
        // Military walkie-talkie chirp + static burst
        const beep = audioCtx.createOscillator();
        const bG = audioCtx.createGain();
        beep.type = 'sine';
        beep.frequency.setValueAtTime(1850, now);
        beep.frequency.setValueAtTime(1520, now + 0.045);
        bG.gain.setValueAtTime(0.18, now);
        bG.gain.exponentialRampToValueAtTime(0.008, now + 0.09);
        beep.connect(bG);
        routeNode(bG, sourceX);
        beep.start(now);
        beep.stop(now + 0.09);

        const len = Math.floor(audioCtx.sampleRate * 0.08);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1);
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const filt = audioCtx.createBiquadFilter();
        filt.type = 'bandpass';
        filt.frequency.setValueAtTime(2200, now);
        const nG = audioCtx.createGain();
        nG.gain.setValueAtTime(0.14, now);
        nG.gain.exponentialRampToValueAtTime(0.01, now + 0.08);
        noise.connect(filt);
        filt.connect(nG);
        routeNode(nG, sourceX);
        noise.start(now);
      } else if (type === 'soldier_rifle') {
        // Sharp military rifle crack (distinct from player handgun)
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'square';
        osc.frequency.setValueAtTime(620, now);
        osc.frequency.exponentialRampToValueAtTime(110, now + 0.09);
        g.gain.setValueAtTime(0.24, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.09);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.09);

        const len = Math.floor(audioCtx.sampleRate * 0.045);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.exp(-i / (audioCtx.sampleRate * 0.012));
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const nG = audioCtx.createGain();
        nG.gain.setValueAtTime(0.28, now);
        noise.connect(nG);
        routeNode(nG, sourceX);
        noise.start(now);
      } else if (type === 'soldier_death') {
        // Grunt + radio disconnect squelch
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(195, now);
        osc.frequency.exponentialRampToValueAtTime(85, now + 0.24);
        g.gain.setValueAtTime(0.28, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.24);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.24);

        const beep = audioCtx.createOscillator();
        const bG = audioCtx.createGain();
        beep.type = 'sine';
        beep.frequency.setValueAtTime(1100, now + 0.14);
        bG.gain.setValueAtTime(0.14, now + 0.14);
        bG.gain.exponentialRampToValueAtTime(0.008, now + 0.30);
        beep.connect(bG);
        routeNode(bG, sourceX);
        beep.start(now + 0.14);
        beep.stop(now + 0.30);
      } else if (type === 'zombie_death' || type === 'death_shambler') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(115, now);
        osc.frequency.exponentialRampToValueAtTime(32, now + 0.35);
        gain.gain.setValueAtTime(0.35, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.35);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.35);
      } else if (type === 'death_runner') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(380, now);
        osc.frequency.exponentialRampToValueAtTime(75, now + 0.26);
        gain.gain.setValueAtTime(0.30, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.26);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.26);
      } else if (type === 'death_tank' || type === 'death_juggernaut') {
        // Heavy collapse thud + low death groan
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(82, now);
        osc.frequency.exponentialRampToValueAtTime(22, now + 0.52);
        gain.gain.setValueAtTime(0.58, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.52);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.52);
      } else if (type === 'death_spitter') {
        // Acid sac pop + hiss
        const len = Math.floor(audioCtx.sampleRate * 0.30);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.exp(-i / (audioCtx.sampleRate * 0.08));
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const filt = audioCtx.createBiquadFilter();
        filt.type = 'bandpass';
        filt.frequency.setValueAtTime(1400, now);
        filt.frequency.exponentialRampToValueAtTime(350, now + 0.30);
        const g = audioCtx.createGain();
        g.gain.setValueAtTime(0.36, now);
        noise.connect(filt);
        filt.connect(g);
        routeNode(g, sourceX);
        noise.start(now);
      } else if (type === 'boss_roar') {
        // Massive multi-layer Bio-Titan roar (sub + FM growl + scream noise)
        const sub = audioCtx.createOscillator();
        const subG = audioCtx.createGain();
        sub.type = 'sawtooth';
        sub.frequency.setValueAtTime(62, now);
        sub.frequency.exponentialRampToValueAtTime(26, now + 0.85);
        subG.gain.setValueAtTime(0.55, now);
        subG.gain.exponentialRampToValueAtTime(0.01, now + 0.85);
        sub.connect(subG);
        routeNode(subG, sourceX);
        sub.start(now);
        sub.stop(now + 0.85);

        const carrier = audioCtx.createOscillator();
        const mod = audioCtx.createOscillator();
        const modG = audioCtx.createGain();
        const filt = audioCtx.createBiquadFilter();
        const cG = audioCtx.createGain();
        carrier.type = 'sawtooth';
        carrier.frequency.setValueAtTime(135, now);
        carrier.frequency.exponentialRampToValueAtTime(52, now + 0.85);
        mod.type = 'sine';
        mod.frequency.setValueAtTime(24, now);
        modG.gain.setValueAtTime(65, now);
        filt.type = 'lowpass';
        filt.frequency.setValueAtTime(750, now);
        cG.gain.setValueAtTime(0.02, now);
        cG.gain.linearRampToValueAtTime(0.50, now + 0.14);
        cG.gain.exponentialRampToValueAtTime(0.01, now + 0.85);
        mod.connect(modG);
        modG.connect(carrier.frequency);
        carrier.connect(filt);
        filt.connect(cG);
        routeNode(cG, sourceX);
        carrier.start(now);
        mod.start(now);
        carrier.stop(now + 0.85);
        mod.stop(now + 0.85);
      } else if (type === 'boss_step') {
        // Heavy Tyrant/Mr.X seismic footstep
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(62, now);
        osc.frequency.exponentialRampToValueAtTime(22, now + 0.18);
        g.gain.setValueAtTime(0.36, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.18);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.18);
      } else if (type === 'boss_charge') {
        // Furious rising bull-roar rush
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(75, now);
        osc.frequency.exponentialRampToValueAtTime(195, now + 0.25);
        osc.frequency.exponentialRampToValueAtTime(55, now + 0.55);
        g.gain.setValueAtTime(0.45, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.55);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.55);
      } else if (type === 'boss_mortar') {
        // Biological cannon thump + wet acid launch
        const osc = audioCtx.createOscillator();
        const g = audioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(160, now);
        osc.frequency.exponentialRampToValueAtTime(42, now + 0.26);
        g.gain.setValueAtTime(0.48, now);
        g.gain.exponentialRampToValueAtTime(0.01, now + 0.26);
        osc.connect(g);
        routeNode(g, sourceX);
        osc.start(now);
        osc.stop(now + 0.26);
      } else if (type === 'boss_sweep') {
        // Giant arm cleave whoosh + heavy smash
        const len = Math.floor(audioCtx.sampleRate * 0.28);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.sin((i / len) * Math.PI);
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const filt = audioCtx.createBiquadFilter();
        filt.type = 'bandpass';
        filt.frequency.setValueAtTime(220, now);
        filt.frequency.exponentialRampToValueAtTime(680, now + 0.14);
        filt.frequency.exponentialRampToValueAtTime(160, now + 0.28);
        const g = audioCtx.createGain();
        g.gain.setValueAtTime(0.55, now);
        noise.connect(filt);
        filt.connect(g);
        routeNode(g, sourceX);
        noise.start(now);
      } else if (type === 'acid_spit') {
        const len = Math.floor(audioCtx.sampleRate * 0.20);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1);
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const filter = audioCtx.createBiquadFilter();
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(600, now);
        filter.frequency.exponentialRampToValueAtTime(1800, now + 0.20);
        filter.Q.setValueAtTime(4.0, now);
        const gain = audioCtx.createGain();
        gain.gain.setValueAtTime(0.32, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.20);
        noise.connect(filter);
        filter.connect(gain);
        routeNode(gain, sourceX);
        noise.start(now);
      } else if (type === 'reload' || type === 'empty') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(type === 'empty' ? 180 : 320, now);
        osc.frequency.setValueAtTime(type === 'empty' ? 140 : 640, now + 0.07);
        gain.gain.setValueAtTime(0.2, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.16);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.16);
      } else if (type === 'boss_jump') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(110, now);
        osc.frequency.exponentialRampToValueAtTime(360, now + 0.22);
        gain.gain.setValueAtTime(0.38, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.22);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.22);
      } else if (type === 'hit') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(140, now);
        osc.frequency.exponentialRampToValueAtTime(55, now + 0.11);
        gain.gain.setValueAtTime(0.24, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.11);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.11);
      } else if (type === 'explosion' || type === 'boss_slam') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(110, now);
        osc.frequency.exponentialRampToValueAtTime(18, now + 0.60);
        gain.gain.setValueAtTime(0.90, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.60);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.60);

        // Heavy debris noise
        const len = Math.floor(audioCtx.sampleRate * 0.45);
        const buf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const d = buf.getChannelData(0);
        for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.exp(-i / (audioCtx.sampleRate * 0.12));
        const noise = audioCtx.createBufferSource();
        noise.buffer = buf;
        const nGain = audioCtx.createGain();
        nGain.gain.setValueAtTime(0.55, now);
        noise.connect(nGain);
        routeNode(nGain, sourceX);
        noise.start(now);
      } else if (type === 'heal' || type === 'stage_clear') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(380, now);
        osc.frequency.setValueAtTime(540, now + 0.09);
        osc.frequency.setValueAtTime(740, now + 0.18);
        gain.gain.setValueAtTime(0.26, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.35);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.35);
      } else if (type === 'pickup') {
        const osc = audioCtx.createOscillator();
        const gain = audioCtx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(720, now);
        osc.frequency.setValueAtTime(1080, now + 0.06);
        gain.gain.setValueAtTime(0.24, now);
        gain.gain.exponentialRampToValueAtTime(0.01, now + 0.14);
        osc.connect(gain);
        routeNode(gain, sourceX);
        osc.start(now);
        osc.stop(now + 0.14);
      }
    } catch (_) {}
  }

  // ==========================================
  // 2. EMBEDDED SPRITE ATLAS & INSTANT IMAGE LOADER
  // ==========================================
  const EMBEDDED_SPRITES = {"player":{"Player_Idle_Down":{"x":0,"y":480,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Idle_Side":{"x":96,"y":480,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Idle_Up":{"x":192,"y":480,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Idle_ThreeQuarter":{"x":288,"y":480,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Empty_0":{"x":384,"y":480,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Down_0":{"x":0,"y":384,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Down_1":{"x":96,"y":384,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Down_2":{"x":192,"y":384,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Down_3":{"x":288,"y":384,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Empty_1":{"x":384,"y":384,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Side_0":{"x":0,"y":288,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Side_1":{"x":96,"y":288,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Side_2":{"x":192,"y":288,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Side_3":{"x":288,"y":288,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Empty_2":{"x":384,"y":288,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Up_0":{"x":0,"y":192,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Up_1":{"x":96,"y":192,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Up_2":{"x":192,"y":192,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Run_Up_3":{"x":288,"y":192,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Empty_3":{"x":384,"y":192,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Shoot_Side_0":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Shoot_Side_1":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Shoot_Side_2":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Shoot_Side_3":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Empty_4":{"x":384,"y":96,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Dodge_0":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Dodge_1":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Dodge_2":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Dodge_3":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.08},"Player_Dodge_4":{"x":384,"y":0,"w":96,"h":96,"px":0.5,"py":0.08}},"zombies":{"Zombie_Shambler_Walk_0":{"x":0,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Walk_1":{"x":112,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Walk_2":{"x":224,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Walk_3":{"x":336,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Walk_4":{"x":448,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Walk_5":{"x":560,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Hurt_0":{"x":672,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Hurt_1":{"x":784,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Death_0":{"x":896,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Shambler_Death_1":{"x":1008,"y":224,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Walk_0":{"x":0,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Walk_1":{"x":112,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Walk_2":{"x":224,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Walk_3":{"x":336,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Walk_4":{"x":448,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Walk_5":{"x":560,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Attack_0":{"x":672,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Attack_1":{"x":784,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Death_0":{"x":896,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Runner_Death_1":{"x":1008,"y":112,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Walk_0":{"x":0,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Walk_1":{"x":112,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Walk_2":{"x":224,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Walk_3":{"x":336,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Walk_4":{"x":448,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Walk_5":{"x":560,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Attack_0":{"x":672,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Attack_1":{"x":784,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Death_0":{"x":896,"y":0,"w":112,"h":112,"px":0.5,"py":0.07},"Zombie_Tank_Death_1":{"x":1008,"y":0,"w":112,"h":112,"px":0.5,"py":0.07}},"mutants":{"Zombie_AcidSpitter_Walk_0":{"x":0,"y":112,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_AcidSpitter_Walk_1":{"x":112,"y":112,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_AcidSpitter_Walk_2":{"x":224,"y":112,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_AcidSpitter_Attack_0":{"x":336,"y":112,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_AcidSpitter_Attack_1":{"x":448,"y":112,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_AcidSpitter_Death_0":{"x":560,"y":112,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_ArmoredJuggernaut_Walk_0":{"x":0,"y":0,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_ArmoredJuggernaut_Walk_1":{"x":112,"y":0,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_ArmoredJuggernaut_Walk_2":{"x":224,"y":0,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_ArmoredJuggernaut_Attack_0":{"x":336,"y":0,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_ArmoredJuggernaut_Attack_1":{"x":448,"y":0,"w":112,"h":112,"px":0.5,"py":0.08},"Zombie_ArmoredJuggernaut_Death_0":{"x":560,"y":0,"w":112,"h":112,"px":0.5,"py":0.08}},"soldier":{"Soldier_Walk_0":{"x":0,"y":128,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Walk_1":{"x":64,"y":128,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Walk_2":{"x":128,"y":128,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Walk_3":{"x":192,"y":128,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Aim_0":{"x":0,"y":64,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Aim_1":{"x":64,"y":64,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Fire_0":{"x":128,"y":64,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Fire_1":{"x":192,"y":64,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Hurt_0":{"x":0,"y":0,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Hurt_1":{"x":64,"y":0,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Death_0":{"x":128,"y":0,"w":64,"h":64,"px":0.5,"py":0.09},"Soldier_Death_1":{"x":192,"y":0,"w":64,"h":64,"px":0.5,"py":0.09}},"boss":{"Boss_Idle_0":{"x":0,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Idle_1":{"x":160,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Slam_0":{"x":320,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Slam_1":{"x":480,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Sweep_0":{"x":640,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Sweep_1":{"x":800,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Enraged":{"x":960,"y":0,"w":160,"h":160,"px":0.5,"py":0.08},"Boss_Death":{"x":1120,"y":0,"w":160,"h":160,"px":0.5,"py":0.08}},"bossHud":{"Telegraph_Circle_GroundSlam":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Telegraph_Cone_ArmSweep":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Telegraph_WeakPoint_Marker":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Telegraph_Shockwave_Ring":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Boss_HUD_Frame":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Boss_HUD_Fill":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Boss_HUD_Phase2_Badge":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Boss_HUD_WeakPoint_Icon":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.5}},"vfx":{"VFX_Muzzle_Small":{"x":0,"y":64,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Muzzle_Medium":{"x":64,"y":64,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Muzzle_Large":{"x":128,"y":64,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Impact_0":{"x":192,"y":64,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Impact_1":{"x":256,"y":64,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Impact_2":{"x":320,"y":64,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Blood_0":{"x":0,"y":0,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Blood_1":{"x":64,"y":0,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Blood_2":{"x":128,"y":0,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Blood_Large":{"x":192,"y":0,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Explosion_0":{"x":256,"y":0,"w":64,"h":64,"px":0.5,"py":0.5},"VFX_Explosion_1":{"x":320,"y":0,"w":64,"h":64,"px":0.5,"py":0.5}},"hazards":{"Hazard_Acid_Pool_0":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Acid_Pool_1":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Fire_Pool_0":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Fire_Pool_1":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Toxic_Cloud_0":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Projectile_Acid":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Sparks_Burst":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Hazard_Scorch_Decal":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.5}},"tiles":{"Tile_Floor_Concrete_Clean":{"x":0,"y":96,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Metal_Grate":{"x":32,"y":96,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Cracked":{"x":64,"y":96,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Bloodstained":{"x":96,"y":96,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Asphalt":{"x":0,"y":64,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Hazard_Stripe":{"x":32,"y":64,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Reinforced_Slab":{"x":64,"y":64,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Floor_Dirt_Walkway":{"x":96,"y":64,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Wall_Concrete_Mid":{"x":0,"y":32,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Wall_Concrete_Top":{"x":32,"y":32,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Wall_Reinforced":{"x":64,"y":32,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Wall_Corner":{"x":96,"y":32,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Wall_BlastDoor_Left":{"x":0,"y":0,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Wall_BlastDoor_Right":{"x":32,"y":0,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Military_Fence_Mid":{"x":64,"y":0,"w":32,"h":32,"px":0.5,"py":0.5},"Tile_Military_Fence_Post":{"x":96,"y":0,"w":32,"h":32,"px":0.5,"py":0.5}},"props":{"Prop_WoodenCrate_Stack":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Toxic_Barrel":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Concrete_Rubble":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Military_SupplyCrate":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Ammo_Canister":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Sandbag_Barricade":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Concrete_Jersey_Barrier":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.1},"Prop_Diesel_Generator":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.1}},"outpost":{"Outpost_Scrap_Metal":{"x":0,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Gunpowder":{"x":96,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Medkit_Small":{"x":192,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Ammo_Crate":{"x":288,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Attachment_Suppressor":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Attachment_Magazine":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Attachment_RedDot":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Attachment_Scope":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Weapon_Rifle":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Workbench":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Military_Barricade":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Outpost_Radar_Terminal":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.5}},"gate":{"Extraction_Gate_Locked":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Extraction_Gate_Unlocked":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Keycard_Zone_Escape":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Objective_Banner_Frame":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Icon_Lock_Closed":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Icon_Lock_Open":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Badge_Victory_Extraction":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Badge_Defeat_Skull":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.5}},"weapons":{"Weapon_Pistol":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Weapon_Shotgun":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Weapon_SMG":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Weapon_Rifle":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Weapon_Heavy":{"x":384,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"Attachment_Suppressor":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Attachment_Magazine":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Attachment_Stock":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Attachment_RedDot":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"Attachment_Scope":{"x":384,"y":0,"w":96,"h":96,"px":0.5,"py":0.5}},"hud":{"HUD_Icon_Health":{"x":0,"y":288,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Bar_Health":{"x":96,"y":288,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Icon_Ammo":{"x":192,"y":288,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Bar_Ammo":{"x":288,"y":288,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Icon_Reload":{"x":0,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Icon_Dodge":{"x":96,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Icon_Interact":{"x":192,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_QuickSlot_1":{"x":288,"y":192,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_QuickSlot_2":{"x":0,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_QuickSlot_3":{"x":96,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Radar_Frame":{"x":192,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Crosshair_Default":{"x":288,"y":96,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Crosshair_Aim":{"x":0,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Crosshair_Spread":{"x":96,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Crosshair_Hit":{"x":192,"y":0,"w":96,"h":96,"px":0.5,"py":0.5},"HUD_Warning_Biohazard":{"x":288,"y":0,"w":96,"h":96,"px":0.5,"py":0.5}}};

  const ASSET_VER = 'v=3.0';
  const IMAGE_MANIFEST = {
    player: 'assets/Characters/Player/player_spritesheet.png?' + ASSET_VER,
    zombies: 'assets/Characters/Zombies/zombies_spritesheet.png?' + ASSET_VER,
    mutants: 'assets/Characters/Zombies/phase4_mutated_zombies_spritesheet.png?' + ASSET_VER,
    soldier: 'assets/Characters/CleanupForce/cleanup_soldier_spritesheet.png?' + ASSET_VER,
    boss: 'assets/Characters/Boss/boss_giant_spritesheet.png?' + ASSET_VER,
    bossHud: 'assets/VFX/boss_telegraph_hud_spritesheet.png?' + ASSET_VER,
    vfx: 'assets/VFX/combat_vfx_spritesheet.png?' + ASSET_VER,
    hazards: 'assets/VFX/phase4_hazards_spritesheet.png?' + ASSET_VER,
    tiles: 'assets/Environment/Tiles/environment_tiles_sheet.png?' + ASSET_VER,
    props: 'assets/Environment/Props/environment_props_sheet.png?' + ASSET_VER,
    outpost: 'assets/Outpost/phase4_outpost_loot_spritesheet.png?' + ASSET_VER,
    gate: 'assets/Environment/final_escape_gate_ui_spritesheet.png?' + ASSET_VER,
    weapons: 'assets/Weapons/weapons_spritesheet.png?' + ASSET_VER,
    hud: 'assets/UI/hud_ui_spritesheet.png?' + ASSET_VER
  };

  const AUDIO_MANIFEST = {
    pistol_matilda: 'audio/matilda-gun-sound-effect.mp3',
    gun_m19: 'audio/m19-gun-sound-effect.mp3',
    ui_select: 'audio/residentevil2-select.mp3',
    pistol_tactical: 'audio/gunshot_pistol.wav',
    shotgun_heavy: 'audio/gunshot_shotgun.wav',
    rifle_punchy: 'audio/gunshot_rifle.wav',
    zombie_growl_feral: 'audio/zombie_growl.wav',
    zombie_snarl_attack: 'audio/zombie_attack.wav'
  };
  const sheets = {};
  const totalImages = Object.keys(IMAGE_MANIFEST).length;
  const totalAssets = totalImages + Object.keys(AUDIO_MANIFEST).length;
  let loadedAssetsCount = 0;
  let failedAssetsCount = 0;
  let lastLoadedLabel = 'kh?i d?ng...';
  let allAssetsReady = false;

  // Real progress: advances only when a file has genuinely finished downloading
  // (or permanently failed after all retries). The start button unlocks only at 100%.
  function onAssetSettled(label, ok) {
    loadedAssetsCount++;
    if (!ok) failedAssetsCount++;
    lastLoadedLabel = label;
    const percent = Math.min(100, Math.floor((loadedAssetsCount / totalAssets) * 100));
    if (loadedAssetsCount >= totalAssets) {
      allAssetsReady = true;
      if (assetStatusEl) {
        if (failedAssetsCount > 0) {
          assetStatusEl.textContent = 'SYSTEM: ONLINE � ' + failedAssetsCount + ' FILE L?I (F5)';
          assetStatusEl.style.color = '#fbbf24';
        } else {
          assetStatusEl.textContent = 'SYSTEM: ONLINE � 60 FPS';
          assetStatusEl.style.color = '#34d399';
          assetStatusEl.style.borderColor = 'rgba(52, 211, 153, 0.4)';
        }
      }
    } else if (assetStatusEl) {
      assetStatusEl.textContent = '�ANG T?I ' + loadedAssetsCount + '/' + totalAssets + ' (' + percent + '%)';
      assetStatusEl.style.color = '#fbbf24';
    }
  }
  if (assetStatusEl) assetStatusEl.textContent = '�ANG T?I 0/' + totalAssets + ' (0%)';

  const MAX_RETRIES = 6;
  for (const key of Object.keys(AUDIO_MANIFEST)) {
    let attempt = 0;
    const url = AUDIO_MANIFEST[key];
    const tryFetch = () => {
      fetch(attempt === 0 ? url : url + '?r=' + attempt + '_' + Date.now(), { cache: 'no-cache' })
        .then(res => {
          if (!res.ok) throw new Error('HTTP ' + res.status);
          return res.arrayBuffer();
        })
        .then(buf => {
          rawAudio[key] = buf;
          onAssetSettled(url.split('/').pop(), true);
        })
        .catch(err => {
          attempt++;
          console.warn('[Audio] ' + key + ' failed (attempt ' + attempt + '):', err);
          if (attempt <= MAX_RETRIES) setTimeout(tryFetch, 400 * attempt);
          else onAssetSettled(url.split('/').pop(), false);
        });
    };
    tryFetch();
  }

  for (const key of Object.keys(IMAGE_MANIFEST)) {
    let done = false;
    let attempt = 0;
    const sheet = { img: null, sprites: EMBEDDED_SPRITES[key] || {} };
    sheets[key] = sheet;
    const label = IMAGE_MANIFEST[key].split('?')[0].split('/').pop();
    const finish = (ok) => {
      if (done) return;
      done = true;
      onAssetSettled(label, ok);
    };
    const load = () => {
      const img = new Image();
      img.decoding = 'sync';
      img.onload = () => {
        sheet.img = img; // only swap in a fully loaded image
        finish(true);
      };
      img.onerror = () => {
        attempt++;
        console.warn('[Assets] ' + key + ' failed (attempt ' + attempt + ')');
        if (attempt <= MAX_RETRIES) {
          setTimeout(load, 400 * attempt);
        } else {
          finish(false);
        }
      };
      const sep = IMAGE_MANIFEST[key].indexOf('?') >= 0 ? '&' : '?';
      img.src = attempt === 0 ? IMAGE_MANIFEST[key] : IMAGE_MANIFEST[key] + sep + 'r=' + attempt + '_' + Date.now();
    };
    load();
  }

  function drawSprite(sheetKey, spriteName, x, y, scale = 1, flipX = false, alpha = 1, rotation = 0, centered = false) {
    const sheet = sheets[sheetKey];
    if (!sheet) return false;
    const s = sheet.sprites[spriteName];
    if (!s) return false;

    const img = sheet.img;
    const dw = s.w * scale;
    const dh = s.h * scale;
    const px = centered ? 0.5 : (s.px !== undefined ? s.px : 0.5);
    const py = centered ? 0.5 : (s.py !== undefined ? s.py : 0.1);

    ctx.save();
    if (alpha < 1) ctx.globalAlpha = Math.max(0, alpha);
    ctx.translate(Math.round(x), Math.round(y));
    if (rotation !== 0) ctx.rotate(rotation);
    if (flipX) ctx.scale(-1, 1);

    if (img && img.naturalWidth > 0 && img.naturalHeight > 0) {
      const sy = img.naturalHeight - s.y - s.h;
      ctx.drawImage(
        img,
        s.x, sy, s.w, s.h,
        -Math.round(dw * px),
        -Math.round(dh * (1 - py)),
        Math.round(dw),
        Math.round(dh)
      );
    } else {
      // Clean fallback silhouette so nothing is ever an invisible ghost
      ctx.fillStyle = sheetKey === 'player' ? '#fb7185' : (sheetKey === 'boss' ? '#ef4444' : '#64748b');
      ctx.beginPath();
      ctx.arc(0, 0, Math.max(6, Math.round(dw * 0.35)), 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.restore();
    return true;
  }

  function drawUiSprite(sheetKey, spriteName, x, y, w, h, alpha = 1) {
    const sheet = sheets[sheetKey];
    if (!sheet) return false;
    const s = sheet.sprites[spriteName];
    if (!s) return false;

    const img = sheet.img;
    ctx.save();
    if (alpha < 1) ctx.globalAlpha = Math.max(0, alpha);
    if (img && img.naturalWidth > 0 && img.naturalHeight > 0) {
      const sy = img.naturalHeight - s.y - s.h;
      ctx.drawImage(img, s.x, sy, s.w, s.h, Math.round(x), Math.round(y), Math.round(w), Math.round(h));
    }
    ctx.restore();
    return true;
  }


  // ==========================================
  // 3. CAMPAIGN: 3 FLOORS x 3 STAGES (9 MÀN CHƠI)
  // ==========================================
  const CAMPAIGN_STAGES = [
    // ---------------- TẦNG 1: NGOẠI VI PHONG TỎA ----------------
    {
      id: '1-1', floor: 1, stageInFloor: 1,
      name: 'TẦNG 1-1: TRẠM GÁC NGOẠI VI',
      mutatorDesc: 'DEBUFF MÀN: Đạn Dược Khan Hiếm • Sương Độc (-10% Hồi Stamina)',
      mutator: { enemyHpMult: 1.0, enemySpdMult: 1.0, enemyDmgMult: 1.0, staminaRegenMult: 0.90, staminaCostMult: 1.0 },
      spawns: [
        { type: 'shambler', x: 130, y: 120 }, { type: 'shambler', x: WORLD_W - 130, y: 120 },
        { type: 'shambler', x: 130, y: WORLD_H - 120 }, { type: 'shambler', x: WORLD_W - 130, y: WORLD_H - 120 },
        { type: 'shambler', x: WORLD_W / 2, y: 115 }, { type: 'runner', x: WORLD_W / 2, y: WORLD_H - 110 }
      ],
      props: [
        { type: 'barrel', x: 280, y: 210 }, { type: 'barrel', x: WORLD_W - 280, y: 210 },
        { type: 'crate', x: 230, y: WORLD_H - 170 }, { type: 'crate', x: WORLD_W - 230, y: WORLD_H - 170 },
        { type: 'sandbag', x: WORLD_W / 2 - 110, y: WORLD_H / 2 - 30 }, { type: 'sandbag', x: WORLD_W / 2 + 110, y: WORLD_H / 2 - 30 }
      ]
    },
    {
      id: '1-2', floor: 1, stageInFloor: 2,
      name: 'TẦNG 1-2: KHO CHỨA HÓA CHẤT',
      mutatorDesc: 'DEBUFF MÀN: Virus Kích Động (+12% Tốc độ quái, +15% Máu quái)',
      mutator: { enemyHpMult: 1.15, enemySpdMult: 1.12, enemyDmgMult: 1.0, staminaRegenMult: 0.90, staminaCostMult: 1.0 },
      spawns: [
        { type: 'shambler', x: 120, y: 130 }, { type: 'shambler', x: WORLD_W - 120, y: 130 },
        { type: 'shambler', x: 120, y: WORLD_H - 130 }, { type: 'shambler', x: WORLD_W - 120, y: WORLD_H - 130 },
        { type: 'runner', x: 140, y: WORLD_H / 2 }, { type: 'runner', x: WORLD_W - 140, y: WORLD_H / 2 },
        { type: 'acid_spitter', x: 260, y: 120 }, { type: 'acid_spitter', x: WORLD_W - 260, y: 120 }
      ],
      props: [
        { type: 'barrel', x: WORLD_W / 2, y: 185 }, { type: 'barrel', x: 240, y: WORLD_H - 180 }, { type: 'barrel', x: WORLD_W - 240, y: WORLD_H - 180 },
        { type: 'barrier', x: WORLD_W / 2 - 130, y: 260 }, { type: 'barrier', x: WORLD_W / 2 + 130, y: 260 },
        { type: 'military_crate', x: 190, y: 230 }, { type: 'military_crate', x: WORLD_W - 190, y: 230 }
      ]
    },
    {
      id: '1-3', floor: 1, stageInFloor: 3,
      name: 'TẦNG 1-3: CHỐT CHẶN QUÂN SỰ (MINI-BOSS BIO-BRUTE)',
      mutatorDesc: 'DEBUFF MÀN: Giáp Sinh Học Tầng 1 (+25% Máu quái, +15% Stamina tiêu hao)',
      mutator: { enemyHpMult: 1.25, enemySpdMult: 1.12, enemyDmgMult: 1.10, staminaRegenMult: 0.90, staminaCostMult: 1.15 },
      spawns: [
        { type: 'boss', x: WORLD_W / 2, y: 135, isMiniBoss: true },
        { type: 'shambler', x: 130, y: 130 }, { type: 'shambler', x: WORLD_W - 130, y: 130 },
        { type: 'runner', x: 115, y: WORLD_H / 2 }, { type: 'runner', x: WORLD_W - 115, y: WORLD_H / 2 },
        { type: 'acid_spitter', x: 240, y: 130 }, { type: 'acid_spitter', x: WORLD_W - 240, y: 130 }
      ],
      props: [
        { type: 'sandbag', x: WORLD_W / 2 - 115, y: 230 }, { type: 'sandbag', x: WORLD_W / 2 + 115, y: 230 },
        { type: 'generator', x: 250, y: WORLD_H - 200 }, { type: 'generator', x: WORLD_W - 250, y: WORLD_H - 200 },
        { type: 'barrel', x: 330, y: 170 }, { type: 'barrel', x: WORLD_W - 330, y: 170 },
        { type: 'crate', x: 180, y: WORLD_H - 150 }, { type: 'crate', x: WORLD_W - 180, y: WORLD_H - 150 }
      ]
    },

    // ---------------- TẦNG 2: KHU CÔNG NGHIỆP ĐỘT BIẾN ----------------
    {
      id: '2-1', floor: 2, stageInFloor: 1,
      name: 'TẦNG 2-1: ĐƯỜNG HẦM ĐỘC HẠI',
      mutatorDesc: 'DEBUFF MÀN: Khí Độc Đậm Đặc (+35% Máu quái, -20% Tốc độ hồi Stamina)',
      mutator: { enemyHpMult: 1.35, enemySpdMult: 1.15, enemyDmgMult: 1.15, staminaRegenMult: 0.80, staminaCostMult: 1.15 },
      spawns: [
        { type: 'soldier', x: 160, y: 150 }, { type: 'soldier', x: WORLD_W - 160, y: 150 },
        { type: 'acid_spitter', x: 280, y: 120 }, { type: 'acid_spitter', x: WORLD_W - 280, y: 120 },
        { type: 'runner', x: 115, y: 240 }, { type: 'runner', x: WORLD_W - 115, y: 240 },
        { type: 'runner', x: 140, y: WORLD_H - 125 }, { type: 'runner', x: WORLD_W - 140, y: WORLD_H - 125 },
        { type: 'shambler', x: 220, y: WORLD_H - 130 }, { type: 'shambler', x: WORLD_W - 220, y: WORLD_H - 130 },
        { type: 'shambler', x: WORLD_W / 2 - 80, y: 120 }, { type: 'shambler', x: WORLD_W / 2 + 80, y: 120 }
      ],
      props: [
        { type: 'barrier', x: WORLD_W / 2, y: 215 },
        { type: 'rubble', x: 250, y: 290 }, { type: 'rubble', x: WORLD_W - 250, y: 290 },
        { type: 'barrel', x: 190, y: 195 }, { type: 'barrel', x: WORLD_W - 190, y: 195 },
        { type: 'military_crate', x: WORLD_W / 2, y: WORLD_H - 160 },
        { type: 'crate', x: 180, y: WORLD_H - 170 }, { type: 'crate', x: WORLD_W - 180, y: WORLD_H - 170 }
      ]
    },
    {
      id: '2-2', floor: 2, stageInFloor: 2,
      name: 'TẦNG 2-2: ĐỘI QUÂN THANH TRỪNG',
      mutatorDesc: 'DEBUFF MÀN: Hỏa Lực Thanh Trừng (+45% Máu quái, +25% Sát thương quái)',
      mutator: { enemyHpMult: 1.45, enemySpdMult: 1.18, enemyDmgMult: 1.25, staminaRegenMult: 0.80, staminaCostMult: 1.20 },
      spawns: [
        { type: 'tank', x: 240, y: 130 }, { type: 'tank', x: WORLD_W - 240, y: 130 },
        { type: 'soldier', x: 130, y: 180 }, { type: 'soldier', x: WORLD_W - 130, y: 180 }, { type: 'soldier', x: WORLD_W / 2, y: 115 },
        { type: 'acid_spitter', x: 220, y: WORLD_H - 130 }, { type: 'acid_spitter', x: WORLD_W - 220, y: WORLD_H - 130 },
        { type: 'runner', x: 120, y: 310 }, { type: 'runner', x: WORLD_W - 120, y: 310 },
        { type: 'runner', x: 150, y: WORLD_H - 120 }, { type: 'runner', x: WORLD_W - 150, y: WORLD_H - 120 },
        { type: 'shambler', x: 320, y: 120 }, { type: 'shambler', x: WORLD_W - 320, y: 120 }, { type: 'shambler', x: WORLD_W / 2, y: WORLD_H - 110 }
      ],
      props: [
        { type: 'sandbag', x: 290, y: 230 }, { type: 'sandbag', x: WORLD_W - 290, y: 230 },
        { type: 'generator', x: WORLD_W / 2 - 120, y: WORLD_H - 190 }, { type: 'generator', x: WORLD_W / 2 + 120, y: WORLD_H - 190 },
        { type: 'barrel', x: WORLD_W / 2, y: 210 }, { type: 'crate', x: 200, y: 360 }, { type: 'crate', x: WORLD_W - 200, y: 360 }
      ]
    },
    {
      id: '2-3', floor: 2, stageInFloor: 3,
      name: 'TẦNG 2-3: PHÁO ĐÀI THIẾT GIÁP (BOSS TITAN VANGUARD)',
      mutatorDesc: 'DEBUFF MÀN: Thiết Giáp Hạng Nặng (+55% Máu quái, +25% Stamina tiêu hao)',
      mutator: { enemyHpMult: 1.55, enemySpdMult: 1.20, enemyDmgMult: 1.25, staminaRegenMult: 0.78, staminaCostMult: 1.25 },
      spawns: [
        { type: 'boss', x: WORLD_W / 2, y: 140, isMiniBoss: true },
        { type: 'juggernaut', x: 210, y: 140 }, { type: 'juggernaut', x: WORLD_W - 210, y: 140 },
        { type: 'soldier', x: 130, y: 190 }, { type: 'soldier', x: WORLD_W - 130, y: 190 },
        { type: 'acid_spitter', x: 260, y: 125 }, { type: 'acid_spitter', x: WORLD_W - 260, y: 125 },
        { type: 'runner', x: 115, y: 290 }, { type: 'runner', x: WORLD_W - 115, y: 290 },
        { type: 'shambler', x: 180, y: WORLD_H - 130 }, { type: 'shambler', x: WORLD_W - 180, y: WORLD_H - 130 }
      ],
      props: [
        { type: 'barrier', x: WORLD_W / 2 - 125, y: 235 }, { type: 'barrier', x: WORLD_W / 2 + 125, y: 235 },
        { type: 'rubble', x: 240, y: 340 }, { type: 'rubble', x: WORLD_W - 240, y: 340 },
        { type: 'barrel', x: 340, y: 170 }, { type: 'barrel', x: WORLD_W - 340, y: 170 },
        { type: 'military_crate', x: 200, y: WORLD_H - 175 }, { type: 'military_crate', x: WORLD_W - 200, y: WORLD_H - 175 }
      ]
    },

    // ---------------- TẦNG 3: LÕI SINH HỌC TỐI MẬT ----------------
    {
      id: '3-1', floor: 3, stageInFloor: 1,
      name: 'TẦNG 3-1: HÀNH LANG TỬ THẦN',
      mutatorDesc: 'DEBUFF MÀN: Đột Biến Cấp Cao (+65% Máu quái, +22% Tốc độ quái, +30% Sát thương)',
      mutator: { enemyHpMult: 1.65, enemySpdMult: 1.22, enemyDmgMult: 1.30, staminaRegenMult: 0.75, staminaCostMult: 1.25 },
      spawns: [
        { type: 'juggernaut', x: 240, y: 130 }, { type: 'juggernaut', x: WORLD_W - 240, y: 130 },
        { type: 'tank', x: WORLD_W / 2, y: 130 },
        { type: 'soldier', x: 130, y: 170 }, { type: 'soldier', x: WORLD_W - 130, y: 170 }, { type: 'soldier', x: 130, y: WORLD_H - 150 },
        { type: 'acid_spitter', x: 290, y: 120 }, { type: 'acid_spitter', x: WORLD_W - 290, y: 120 },
        { type: 'acid_spitter', x: WORLD_W - 130, y: WORLD_H - 150 }, { type: 'acid_spitter', x: WORLD_W / 2, y: WORLD_H - 115 },
        { type: 'runner', x: 115, y: 260 }, { type: 'runner', x: WORLD_W - 115, y: 260 },
        { type: 'runner', x: 115, y: 360 }, { type: 'runner', x: WORLD_W - 115, y: 360 }, { type: 'runner', x: 240, y: WORLD_H - 120 },
        { type: 'shambler', x: 180, y: 125 }, { type: 'shambler', x: WORLD_W - 180, y: 125 }, { type: 'shambler', x: WORLD_W - 240, y: WORLD_H - 120 }
      ],
      props: [
        { type: 'generator', x: 290, y: 230 }, { type: 'generator', x: WORLD_W - 290, y: 230 },
        { type: 'barrier', x: 260, y: WORLD_H - 210 }, { type: 'barrier', x: WORLD_W - 260, y: WORLD_H - 210 },
        { type: 'barrel', x: WORLD_W / 2, y: 210 }, { type: 'barrel', x: 210, y: 310 }, { type: 'barrel', x: WORLD_W - 210, y: 310 },
        { type: 'military_crate', x: 175, y: WORLD_H - 170 }, { type: 'military_crate', x: WORLD_W - 175, y: WORLD_H - 170 }
      ]
    },
    {
      id: '3-2', floor: 3, stageInFloor: 2,
      name: 'TẦNG 3-2: PHÒNG TUYẾN CUỐI CÙNG',
      mutatorDesc: 'DEBUFF MÀN: Cơn Ác Mộng Sinh Học (+80% Máu quái, +35% Sát thương, +30% Stamina tốn)',
      mutator: { enemyHpMult: 1.80, enemySpdMult: 1.25, enemyDmgMult: 1.35, staminaRegenMult: 0.72, staminaCostMult: 1.30 },
      spawns: [
        { type: 'juggernaut', x: 220, y: 130 }, { type: 'juggernaut', x: WORLD_W - 220, y: 130 },
        { type: 'tank', x: 340, y: 130 }, { type: 'tank', x: WORLD_W - 340, y: 130 },
        { type: 'soldier', x: 125, y: 160 }, { type: 'soldier', x: WORLD_W - 125, y: 160 },
        { type: 'soldier', x: 125, y: WORLD_H - 140 }, { type: 'soldier', x: WORLD_W - 125, y: WORLD_H - 140 },
        { type: 'acid_spitter', x: 200, y: 125 }, { type: 'acid_spitter', x: WORLD_W - 200, y: 125 },
        { type: 'acid_spitter', x: 220, y: WORLD_H - 125 }, { type: 'acid_spitter', x: WORLD_W - 220, y: WORLD_H - 125 },
        { type: 'runner', x: 115, y: 240 }, { type: 'runner', x: WORLD_W - 115, y: 240 },
        { type: 'runner', x: 115, y: 340 }, { type: 'runner', x: WORLD_W - 115, y: 340 },
        { type: 'runner', x: 320, y: WORLD_H - 120 }, { type: 'runner', x: WORLD_W - 320, y: WORLD_H - 120 },
        { type: 'shambler', x: WORLD_W / 2 - 60, y: 120 }, { type: 'shambler', x: WORLD_W / 2 + 60, y: 120 }, { type: 'shambler', x: WORLD_W / 2, y: WORLD_H - 115 }
      ],
      props: [
        { type: 'sandbag', x: WORLD_W / 2 - 120, y: 220 }, { type: 'sandbag', x: WORLD_W / 2 + 120, y: 220 },
        { type: 'rubble', x: 240, y: 320 }, { type: 'rubble', x: WORLD_W - 240, y: 320 },
        { type: 'barrel', x: 330, y: 210 }, { type: 'barrel', x: WORLD_W - 330, y: 210 },
        { type: 'military_crate', x: WORLD_W / 2, y: WORLD_H - 170 }
      ]
    },
    {
      id: '3-3', floor: 3, stageInFloor: 3,
      name: 'TẦNG 3-3: SÀO HUYỆT THE BIO-TITAN (TRÙM CUỐI)',
      mutatorDesc: 'DEBUFF MÀN: Áp Lực Bio-Titan (Boss 5 Movesets • +90% Máu quái • +30% Stamina tốn)',
      mutator: { enemyHpMult: 1.90, enemySpdMult: 1.25, enemyDmgMult: 1.40, staminaRegenMult: 0.70, staminaCostMult: 1.30 },
      spawns: [
        { type: 'boss', x: WORLD_W / 2, y: 150, isMiniBoss: false },
        { type: 'juggernaut', x: 185, y: 155 }, { type: 'juggernaut', x: WORLD_W - 185, y: 155 },
        { type: 'tank', x: 290, y: 140 }, { type: 'tank', x: WORLD_W - 290, y: 140 },
        { type: 'soldier', x: 125, y: 210 }, { type: 'soldier', x: WORLD_W - 125, y: 210 }, { type: 'soldier', x: WORLD_W / 2, y: WORLD_H - 115 },
        { type: 'acid_spitter', x: 160, y: WORLD_H - 135 }, { type: 'acid_spitter', x: WORLD_W - 160, y: WORLD_H - 135 },
        { type: 'runner', x: 115, y: 310 }, { type: 'runner', x: WORLD_W - 115, y: 310 },
        { type: 'runner', x: 260, y: WORLD_H - 120 }, { type: 'runner', x: WORLD_W - 260, y: WORLD_H - 120 }
      ],
      props: [
        { type: 'barrier', x: 270, y: 245 }, { type: 'barrier', x: WORLD_W - 270, y: 245 },
        { type: 'generator', x: 240, y: WORLD_H - 210 }, { type: 'generator', x: WORLD_W - 240, y: WORLD_H - 210 },
        { type: 'barrel', x: 180, y: 240 }, { type: 'barrel', x: WORLD_W - 180, y: 240 },
        { type: 'military_crate', x: 340, y: WORLD_H - 170 }, { type: 'military_crate', x: WORLD_W - 340, y: WORLD_H - 170 }
      ]
    }
  ];

  // ==========================================
  // 4. PER-STAGE BUFF & DEBUFF CARD POOL
  // ==========================================
  function generateDraftCards(floorTier) {
    const t = floorTier;
    const pool = [
      {
        id: 'berserk_serum',
        title: `HUYẾT THANH CUỒNG NỘ [T${t}]`,
        buffText: `+${25 + t * 15}% Sát thương mọi vũ khí`,
        debuffText: `-${8 + t * 5} Máu tối đa & +${10 + t * 5}% Stamina bắn`,
        apply: (m) => {
          m.dmgMult += 0.25 + t * 0.15;
          m.maxHpBonus -= (8 + t * 5);
          m.fireStaminaMult += 0.10 + t * 0.05;
        }
      },
      {
        id: 'titan_carapace',
        title: `GIÁP TITAN HẠNG NẶNG [T${t}]`,
        buffText: `+${25 + t * 15} Máu tối đa & -${12 + t * 6}% Sát thương nhận`,
        debuffText: `-${6 + t * 3}% Tốc độ chạy & +${12 + t * 5}% Stamina lăn`,
        apply: (m) => {
          m.maxHpBonus += 25 + t * 15;
          m.dmgTakenMult *= (1 - (0.12 + t * 0.06));
          m.moveSpeedMult *= (1 - (0.06 + t * 0.03));
          m.dodgeStaminaMult += 0.12 + t * 0.05;
        }
      },
      {
        id: 'adrenaline_overclock',
        title: `ADRENALINE QUÁ TẢI [T${t}]`,
        buffText: `+${30 + t * 15}% Hồi Stamina & +${10 + t * 4}% Tốc độ chạy`,
        debuffText: `Quái di chuyển nhanh hơn +${8 + t * 4}%`,
        apply: (m) => {
          m.staminaRegenMult += 0.30 + t * 0.15;
          m.moveSpeedMult += 0.10 + t * 0.04;
          m.enemySpeedBonus += 0.08 + t * 0.04;
        }
      },
      {
        id: 'field_munitions',
        title: `CHUYÊN GIA QUÂN NHU [T${t}]`,
        buffText: `+${1 + Math.floor(t / 2)} Lượt Craft/màn & +${25 + t * 15}% Đạn khi Craft`,
        debuffText: `-${8 + t * 3}% Tốc độ di chuyển & +10% Thời gian nạp`,
        apply: (m) => {
          m.extraCraftsPerStage += 1 + Math.floor(t / 2);
          m.craftYieldMult += 0.25 + t * 0.15;
          m.moveSpeedMult *= (1 - (0.08 + t * 0.03));
          m.reloadTimeMult += 0.10;
        }
      },
      {
        id: 'vampiric_nanites',
        title: `KÝ SINH HÚT MÁU [T${t}]`,
        buffText: `Hồi +${2 + t * 2} HP và +${4 + t * 2} Stamina mỗi khi diệt quái`,
        debuffText: `Medkit hồi ít hơn -${15 + t * 5}% & Quái +${10 + t * 6}% Máu`,
        apply: (m) => {
          m.healOnKill += 2 + t * 2;
          m.staminaOnKill += 4 + t * 2;
          m.medkitHealMult *= (1 - (0.15 + t * 0.05));
          m.enemyHpBonus += 0.10 + t * 0.06;
        }
      },
      {
        id: 'rail_piercer',
        title: `ĐẠN XUYÊN GIÁP SIÊU THANH [T${t}]`,
        buffText: `Đạn bắn xuyên +${t} mục tiêu & +${15 + t * 10}% Đẩy lùi`,
        debuffText: `+${15 + t * 6}% Thời gian nạp đạn & +${8 + t * 4}% Stamina bắn`,
        apply: (m) => {
          m.pierceCount += t;
          m.knockbackMult += 0.15 + t * 0.10;
          m.reloadTimeMult += 0.15 + t * 0.06;
          m.fireStaminaMult += 0.08 + t * 0.04;
        }
      }
    ];

    for (let i = pool.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      const tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
    }
    return pool.slice(0, 3);
  }

  // ==========================================
  // 5. WEAPONS & SCARCE AMMO CRAFTING CONFIG
  // ==========================================
  const WEAPONS = {
    1: { name: 'PISTOL', sprite: 'Weapon_Pistol', fireMode: 'semi', damage: 28, magSize: 12, ammoType: 'handgun', fireRate: 0.22, reloadTime: 1.0, spread: 0.035, pellets: 1, range: 440, sound: 'pistol', knockback: 14, muzzle: 'VFX_Muzzle_Small', staminaCost: 3.5, craftBatch: 12 },
    2: { name: 'SHOTGUN', sprite: 'Weapon_Shotgun', fireMode: 'semi', damage: 21, magSize: 6, ammoType: 'shotgun', fireRate: 0.60, reloadTime: 1.4, spread: 0.24, pellets: 5, range: 275, sound: 'shotgun', knockback: 26, muzzle: 'VFX_Muzzle_Large', staminaCost: 11.0, craftBatch: 5 },
    3: { name: 'SMG', sprite: 'Weapon_SMG', fireMode: 'auto', damage: 18, magSize: 30, ammoType: 'smg', fireRate: 0.095, reloadTime: 1.2, spread: 0.10, pellets: 1, range: 380, sound: 'smg', knockback: 8, muzzle: 'VFX_Muzzle_Medium', staminaCost: 2.2, craftBatch: 24 }
  };

  // ==========================================
  // 6. INPUT HANDLING
  // ==========================================
  const keys = {};
  const mouse = { x: V_WIDTH / 2, y: V_HEIGHT / 2, worldX: 0, worldY: 0, isDown: false, wasPressed: false };

  window.addEventListener('keydown', (e) => {
    initAudio();
    keys[e.code] = true;

    if (gameState.status === 'start_menu') {
      if (e.code === 'Enter' || e.code === 'Space') {
        e.preventDefault();
        if (!allAssetsReady) return;
        playSound('ui_select');
        openBuffDraft();
      }
      return;
    }

    if (gameState.status === 'buff_draft') {
      if (e.code === 'Digit1') chooseDraftCard(0);
      if (e.code === 'Digit2') chooseDraftCard(1);
      if (e.code === 'Digit3') chooseDraftCard(2);
      return;
    }

    if (e.code === 'Digit1') { stopVoiceChannel('player_gun'); switchWeapon(1); }
    if (e.code === 'Digit2') { stopVoiceChannel('player_gun'); switchWeapon(2); }
    if (e.code === 'Digit3') { stopVoiceChannel('player_gun'); switchWeapon(3); }

    if (e.code === 'KeyR') {
      stopVoiceChannel('player_gun');
      if (gameState.status === 'game_over' || gameState.status === 'won') {
        resetCampaign();
        openBuffDraft();
      } else {
        reloadWeapon();
      }
    }
    if (gameState.status === 'ready_gate') {
      gameState.status = 'playing';
      playSound('reload');
      return;
    }

    if (e.code === 'KeyQ') tryMeleePush();
    if (e.code === 'KeyH') useMedkit();
    if (e.code === 'KeyC') quickCraft();
    if (e.code === 'KeyE') tryInteract();
    if (e.code === 'KeyM') toggleAudioMute();

    if (e.code === 'Enter' || e.code === 'Space') {
      if (gameState.status === 'ready_gate') {
        gameState.status = 'playing';
        playSound('reload');
        return;
      }
      if (gameState.status === 'stage_clear') {
        e.preventDefault();
        loadStageByIndex(gameState.stageIndex + 1, true);
        openBuffDraft();
        return;
      }
    }
    if (e.code === 'Space') {
      e.preventDefault();
      tryDodge();
    }
  });

  window.addEventListener('keyup', (e) => {
    keys[e.code] = false;
  });

  canvas.addEventListener('mousemove', (e) => {
    const rect = canvas.getBoundingClientRect();
    mouse.x = (e.clientX - rect.left) * (canvas.width / rect.width);
    mouse.y = (e.clientY - rect.top) * (canvas.height / rect.height);
  });

  canvas.addEventListener('mousedown', (e) => {
    initAudio();
    if (e.button === 0) {
      if (gameState.status === 'start_menu') {
        if (!allAssetsReady) return;
        playSound('ui_select');
        openBuffDraft();
        return;
      }
      if (gameState.status === 'buff_draft') {
        for (let i = 0; i < 3; i++) {
          const cx = 24 + i * 148;
          const cy = 58;
          if (mouse.x >= cx && mouse.x <= cx + 136 && mouse.y >= cy && mouse.y <= cy + 172) {
            chooseDraftCard(i);
            return;
          }
        }
        return;
      }
      if (gameState.status === 'ready_gate') {
        gameState.status = 'playing';
        playSound('reload');
        return;
      }
      if (gameState.status === 'stage_clear') {
        loadStageByIndex(gameState.stageIndex + 1, true);
        openBuffDraft();
        return;
      }
      mouse.isDown = true;
      mouse.wasPressed = true;
    }
  });

  window.addEventListener('mouseup', (e) => {
    if (e.button === 0) {
      mouse.isDown = false;
      stopVoiceChannel('player_gun');
    }
  });

  // ==========================================
  // 7. GAME STATE, MODIFIERS & PLAYER
  // ==========================================
  const gameState = {
    stageIndex: 0,
    status: 'start_menu',
    screenShake: 0,
    enemiesKilled: 0,
    shotsFired: 0,
    hasEscapeKey: false,
    bannerTimer: 1.0,
    globalTime: 0,
    craftsLeftThisStage: 3,
    maxCraftsThisStage: 3,
    draftCards: [],
    chosenCards: []
  };

  function createDefaultMods() {
    return {
      dmgMult: 1.0,
      maxHpBonus: 0,
      dmgTakenMult: 1.0,
      moveSpeedMult: 1.0,
      staminaRegenMult: 1.0,
      dodgeStaminaMult: 1.0,
      fireStaminaMult: 1.0,
      fireRateMult: 1.0,
      reloadTimeMult: 1.0,
      knockbackMult: 1.0,
      pierceCount: 0,
      healOnKill: 0,
      staminaOnKill: 0,
      medkitHealMult: 1.0,
      extraCraftsPerStage: 0,
      craftYieldMult: 1.0,
      enemySpeedBonus: 0,
      enemyHpBonus: 0,
      enemyDmgBonus: 0
    };
  }

  let playerMods = createDefaultMods();

  const player = {
    x: WORLD_W / 2,
    y: WORLD_H / 2 + 110,
    moveX: 0,
    moveY: 0,
    radius: 11,
    baseSpeed: 92,
    baseMaxHp: 100,
    maxHp: 100,
    hp: 100,
    maxStamina: 100,
    stamina: 100,
    staminaRegenDelay: 0,
    invulnerableTimer: 0,
    isDodging: false,
    dodgeTimer: 0,
    dodgeDuration: 0.32,
    dodgeCooldown: 0,
    dodgeDirX: 1,
    dodgeDirY: 0,
    activeSlot: 1,
    weaponTier: 1,
    // Scarce starting reserve ammo! Must scavenge Scrap & Gunpowder to craft!
    ammo: { handgun: 24, shotgun: 10, smg: 45 },
    currentMag: { 1: 12, 2: 6, 3: 30 },
    scrap: 12,
    gunpowder: 2,
    medkits: 2,
    fireTimer: 0,
    shootAnimTimer: 0,
    meleePushTimer: 0,
    meleeCooldown: 0,
    isReloading: false,
    reloadTimer: 0,
    facingAngle: 0,
    flipX: false,
    isMoving: false,
    animTimer: 0,
    afterimages: []
  };

  const camera = {
    x: 0,
    y: 0,
    update: function (tx, ty) {
      const lookX = Math.cos(player.facingAngle) * 24;
      const lookY = Math.sin(player.facingAngle) * 24;
      this.x += (tx + lookX - V_WIDTH / 2 - this.x) * 0.14;
      this.y += (ty + lookY - V_HEIGHT / 2 - this.y) * 0.14;
      this.x = Math.max(0, Math.min(WORLD_W - V_WIDTH, this.x));
      this.y = Math.max(0, Math.min(WORLD_H - V_HEIGHT, this.y));
    }
  };

  const extractionGate = { x: WORLD_W / 2, y: 44, radius: 22 };
  const workbench = { x: 105, y: WORLD_H - 95, radius: 18 };

  const bullets = [];
  const acidProjectiles = [];
  const mortarBombs = [];
  const vfxSprites = [];
  const corpses = [];
  const hazards = [];
  const pickups = [];
  const props = [];
  const floatingTexts = [];
  const enemies = [];
  let zombieGrowlCooldown = 3.0;

  function updateStageButtonsUI(idx) {
    const btns = document.querySelectorAll('.stage-btn');
    btns.forEach((btn) => {
      const bIdx = parseInt(btn.getAttribute('data-stage'), 10);
      btn.classList.toggle('active', bIdx === idx);
    });
  }

  function spawnVfx(spriteName, x, y, scale = 0.45, duration = 0.18, sheetKey = 'vfx', rotation = 0) {
    vfxSprites.push({ sheetKey, spriteName, x, y, scale, life: duration, maxLife: duration, rotation });
  }

  function addFloatingText(text, x, y, color = '#ffffff') {
    floatingTexts.push({ text, x, y, color, life: 1.2 });
  }

  function recalcPlayerMaxHp() {
    const prevMax = player.maxHp;
    player.maxHp = Math.max(40, player.baseMaxHp + playerMods.maxHpBonus);
    if (player.maxHp > prevMax) {
      player.hp += (player.maxHp - prevMax);
    }
    player.hp = Math.min(player.maxHp, player.hp);
  }

  function openBuffDraft() {
    const st = CAMPAIGN_STAGES[gameState.stageIndex] || CAMPAIGN_STAGES[0];
    gameState.draftCards = generateDraftCards(st.floor);
    gameState.status = 'buff_draft';
    playSound('reload');
  }

  function chooseDraftCard(cardIdx) {
    const card = gameState.draftCards[cardIdx];
    if (!card) return;
    playSound('ui_select');
    card.apply(playerMods);
    gameState.chosenCards.push(card);
    recalcPlayerMaxHp();

    loadStageByIndex(gameState.stageIndex, false);
    gameState.status = 'ready_gate';
    playSound('stage_clear');
  }

  function resetCampaign() {
    playerMods = createDefaultMods();
    gameState.chosenCards = [];
    player.baseMaxHp = 100;
    player.maxHp = 100;
    player.hp = 100;
    player.stamina = 100;
    player.medkits = 2;
    player.scrap = 12;
    player.gunpowder = 2;
    player.weaponTier = 1;
    player.ammo = { handgun: 24, shotgun: 10, smg: 45 };
    player.currentMag = { 1: 12, 2: 6, 3: 30 };
    gameState.enemiesKilled = 0;
    gameState.shotsFired = 0;
    loadStageByIndex(0, false);
  }

  function loadStageByIndex(idx, giveInterStageSupply = false) {
    const st = CAMPAIGN_STAGES[idx];
    if (!st) return;

    gameState.stageIndex = idx;
    gameState.bannerTimer = 1.0;
    gameState.hasEscapeKey = false;
    gameState.maxCraftsThisStage = 3 + playerMods.extraCraftsPerStage;
    gameState.craftsLeftThisStage = gameState.maxCraftsThisStage;

    enemies.length = 0;
    bullets.length = 0;
    acidProjectiles.length = 0;
    mortarBombs.length = 0;
    vfxSprites.length = 0;
    corpses.length = 0;
    hazards.length = 0;
    pickups.length = 0;
    props.length = 0;

    player.x = WORLD_W / 2;
    player.y = WORLD_H / 2 + 125;
    player.invulnerableTimer = 1.0;
    player.isDodging = false;
    player.stamina = player.maxStamina;

    if (giveInterStageSupply) {
      player.hp = Math.min(player.maxHp, player.hp + 20);
      player.scrap += 6;
      player.gunpowder += 1;
    }

    for (const pr of (st.props || [])) {
      spawnProp(pr.type, pr.x, pr.y);
    }

    for (const sp of st.spawns) {
      spawnEnemy(sp.type, sp.x, sp.y, st.mutator, !!sp.isMiniBoss);
    }

    camera.x = player.x - V_WIDTH / 2;
    camera.y = player.y - V_HEIGHT / 2;
    updateStageButtonsUI(idx);
  }

  window.selectStageFromUI = (idx) => {
    initAudio();
    loadStageByIndex(idx, false);
    openBuffDraft();
  };

  function spawnProp(type, x, y) {
    const p = {
      type, x, y,
      hp: 45, maxHp: 45,
      radius: 15,
      destructible: true,
      explosive: false,
      sprite: 'Prop_WoodenCrate_Stack'
    };
    if (type === 'barrel') {
      p.hp = 25; p.maxHp = 25; p.radius = 13; p.explosive = true; p.sprite = 'Prop_Toxic_Barrel';
    } else if (type === 'military_crate') {
      p.hp = 55; p.maxHp = 55; p.radius = 16; p.sprite = 'Prop_Military_SupplyCrate';
    } else if (type === 'sandbag') {
      p.hp = 150; p.maxHp = 150; p.radius = 18; p.destructible = false; p.sprite = 'Prop_Sandbag_Barricade';
    } else if (type === 'barrier') {
      p.hp = 200; p.maxHp = 200; p.radius = 19; p.destructible = false; p.sprite = 'Prop_Concrete_Jersey_Barrier';
    } else if (type === 'generator') {
      p.hp = 180; p.maxHp = 180; p.radius = 19; p.destructible = false; p.sprite = 'Prop_Diesel_Generator';
    } else if (type === 'rubble') {
      p.hp = 180; p.maxHp = 180; p.radius = 17; p.destructible = false; p.sprite = 'Prop_Concrete_Rubble';
    }
    props.push(p);
  }

  // ==========================================
  // 8. SOLID COLLISION RESOLUTION
  // ==========================================
  function resolveEntityObstacleCollisions(ent, ignoreProps = false) {
    if (!ignoreProps) {
      for (const pr of props) {
        const dx = ent.x - pr.x;
        const dy = ent.y - pr.y;
        const dist = Math.hypot(dx, dy);
        const minDist = ent.radius + pr.radius;
        if (dist < minDist) {
          const nx = dist > 0.001 ? dx / dist : 1;
          const ny = dist > 0.001 ? dy / dist : 0;
          ent.x = pr.x + nx * minDist;
          ent.y = pr.y + ny * minDist;
        }
      }
    }

    {
      const dx = ent.x - workbench.x;
      const dy = ent.y - workbench.y;
      const dist = Math.hypot(dx, dy);
      const minDist = ent.radius + workbench.radius;
      if (dist < minDist) {
        const nx = dist > 0.001 ? dx / dist : 1;
        const ny = dist > 0.001 ? dy / dist : 0;
        ent.x = workbench.x + nx * minDist;
        ent.y = workbench.y + ny * minDist;
      }
    }

    if (!gameState.hasEscapeKey) {
      const dx = ent.x - extractionGate.x;
      const dy = ent.y - extractionGate.y;
      const dist = Math.hypot(dx, dy);
      const minDist = ent.radius + extractionGate.radius;
      if (dist < minDist) {
        const nx = dist > 0.001 ? dx / dist : 0;
        const ny = dist > 0.001 ? dy / dist : 1;
        ent.x = extractionGate.x + nx * minDist;
        ent.y = extractionGate.y + ny * minDist;
      }
    }

    ent.x = Math.max(32 + ent.radius, Math.min(WORLD_W - 32 - ent.radius, ent.x));
    ent.y = Math.max(36 + ent.radius, Math.min(WORLD_H - 32 - ent.radius, ent.y));
  }

  function spawnEnemy(type, x, y, stageMutator, isMiniBoss = false) {
    const m = stageMutator || { enemyHpMult: 1, enemySpdMult: 1, enemyDmgMult: 1 };
    const totalHpMult = m.enemyHpMult * (1 + playerMods.enemyHpBonus);
    const totalSpdMult = m.enemySpdMult * (1 + playerMods.enemySpeedBonus);
    const totalDmgMult = m.enemyDmgMult * (1 + playerMods.enemyDmgBonus);

    const e = {
      type, x, y, radius: 11,
      hp: 45, maxHp: 45, speed: 36, attackDamage: 10,
      armorMultiplier: 1.0,
      isMiniBoss,
      stagger: 0, hurtTimer: 0, attackAnimTimer: 0, aimTimer: 0,
      animTimer: Math.random() * 10, flipX: false,
      // Boss Multi-Moveset State Machine
      actionTimer: 2.4,
      moveState: 'idle', // idle, telegraph, executing
      currentAttack: null, // leap, charge, mortar, radial_slam, sweep
      telegraphTimer: 0,
      telegraphDuration: 1.0,
      execTimer: 0,
      execDuration: 0.5,
      telegraphRadius: 85,
      telegraphAngle: 0,
      targetX: x,
      targetY: y,
      startX: x,
      startY: y,
      jumpHeight: 0,
      chargeDirX: 0,
      chargeDirY: 0,
      lastMoveUsed: '',
      weakPointTimer: 0,
      isEnraged: false
    };

    if (type === 'shambler') {
      e.radius = 11; e.hp = 45; e.speed = 35; e.attackDamage = 10;
    } else if (type === 'runner') {
      e.radius = 10; e.hp = 35; e.speed = 66; e.attackDamage = 12;
    } else if (type === 'tank') {
      e.radius = 19; e.hp = 190; e.speed = 26; e.attackDamage = 20;
    } else if (type === 'acid_spitter') {
      e.radius = 11; e.hp = 55; e.speed = 34; e.attackDamage = 10; e.spitTimer = 2.4;
    } else if (type === 'juggernaut') {
      e.radius = 20; e.hp = 240; e.speed = 24; e.attackDamage = 22; e.armorMultiplier = 0.65;
    } else if (type === 'soldier') {
      e.radius = 11; e.hp = 65; e.speed = 42; e.shootTimer = 2.1; e.attackDamage = 11;
    } else if (type === 'boss') {
      // Giant Towering Boss!
      e.radius = isMiniBoss ? 28 : 35;
      e.hp = isMiniBoss ? 480 : 1250;
      e.speed = isMiniBoss ? 36 : 38;
      e.attackDamage = isMiniBoss ? 20 : 25;
      e.actionTimer = 2.2;
    }

    e.hp = Math.round(e.hp * totalHpMult);
    e.maxHp = e.hp;
    e.speed = e.speed * totalSpdMult;
    e.attackDamage = Math.round(e.attackDamage * totalDmgMult);

    enemies.push(e);
  }

  function triggerBarrelExplosion(x, y) {
    gameState.screenShake = 14;
    playSound('explosion');
    spawnVfx('VFX_Explosion_0', x, y, 0.9, 0.22);
    spawnVfx('VFX_Explosion_1', x, y, 1.1, 0.35);
    hazards.push({ x, y, radius: 26, duration: 6.0, type: 'fire' });

    const radius = 85;
    for (let j = enemies.length - 1; j >= 0; j--) {
      const e = enemies[j];
      if (Math.hypot(e.x - x, e.y - y) <= radius) {
        applyDamageToEnemy(j, 115, x, y, 36);
      }
    }
    if (Math.hypot(player.x - x, player.y - y) <= radius) {
      damagePlayer(22);
    }
  }

  function switchWeapon(slot) {
    if (player.activeSlot === slot) return;
    player.activeSlot = slot;
    player.isReloading = false;
    player.reloadTimer = 0;
    playSound('reload');
  }

  function reloadWeapon() {
    const w = WEAPONS[player.activeSlot];
    if (player.isReloading || player.currentMag[player.activeSlot] >= w.magSize) return;
    if (player.ammo[w.ammoType] <= 0) {
      playSound('empty');
      addFloatingText('HẾT ĐẠN DỰ TRỮ! NHẶT ĐỒ & BẤM [C] ĐỂ CRAFT!', player.x, player.y - 20, '#fb7185');
      return;
    }
    player.isReloading = true;
    player.reloadTimer = w.reloadTime * playerMods.reloadTimeMult;
    playSound('reload');
  }

  function useMedkit() {
    if (player.medkits > 0 && player.hp < player.maxHp && player.hp > 0) {
      player.medkits--;
      const healAmt = Math.max(15, Math.round(45 * playerMods.medkitHealMult));
      player.hp = Math.min(player.maxHp, player.hp + healAmt);
      playSound('heal');
      addFloatingText(`+${healAmt} HP`, player.x, player.y - 18, '#4ade80');
    }
  }

  // ==========================================
  // LIMITED TACTICAL AMMO CRAFTING [C]
  // ==========================================
  function quickCraft() {
    if (gameState.status !== 'playing') return;
    const w = WEAPONS[player.activeSlot];

    if (gameState.craftsLeftThisStage <= 0) {
      playSound('empty');
      addFloatingText(`ĐÃ HẾT LƯỢT CRAFT MÀN NÀY (0/${gameState.maxCraftsThisStage})!`, player.x, player.y - 20, '#fb7185');
      return;
    }

    const hasGunpowderRecipe = player.scrap >= 6 && player.gunpowder >= 1;
    const hasScrapOnlyRecipe = player.scrap >= 10;

    if (!hasGunpowderRecipe && !hasScrapOnlyRecipe) {
      playSound('empty');
      addFloatingText('CẦN 6 SCRAP + 1 THUỐC SÚNG (HOẶC 10 SCRAP)!', player.x, player.y - 20, '#f87171');
      return;
    }

    if (hasGunpowderRecipe) {
      player.scrap -= 6;
      player.gunpowder -= 1;
    } else {
      player.scrap -= 10;
    }

    gameState.craftsLeftThisStage--;
    const added = Math.round(w.craftBatch * playerMods.craftYieldMult);
    player.ammo[w.ammoType] += added;
    playSound('craft', player.x);
    addFloatingText(`+${added} ${w.name} AMMO (Còn ${gameState.craftsLeftThisStage}/${gameState.maxCraftsThisStage} lượt)`, player.x, player.y - 20, '#38bdf8');
  }

  // ==========================================
  // TACTICAL MELEE KNOCKBACK PUSH [Q]
  // ==========================================
  function tryMeleePush() {
    if (player.meleeCooldown > 0 || player.isDodging || player.hp <= 0 || gameState.status !== 'playing') return;

    const st = CAMPAIGN_STAGES[gameState.stageIndex] || CAMPAIGN_STAGES[0];
    const pushStaminaCost = Math.round(20 * playerMods.dodgeStaminaMult * st.mutator.staminaCostMult);

    if (player.stamina < pushStaminaCost) {
      addFloatingText(`CẦN ${pushStaminaCost} STAMINA ĐỂ ĐẨY QUÁI!`, player.x, player.y - 18, '#f59e0b');
      return;
    }

    player.stamina = Math.max(0, player.stamina - pushStaminaCost);
    player.staminaRegenDelay = 0.50;
    player.meleeCooldown = 0.75;
    player.meleePushTimer = 0.22;
    gameState.screenShake = 6;
    playSound('melee_push', player.x);

    // Spawn visual slash / impact shockwave in front of player
    const pushAngle = player.facingAngle;
    const fxX = player.x + Math.cos(pushAngle) * 20;
    const fxY = player.y + Math.sin(pushAngle) * 20;
    spawnVfx('Telegraph_Shockwave_Ring', fxX, fxY, 0.45, 0.22, 'bossHud');
    spawnVfx('VFX_Impact_1', fxX, fxY, 0.45, 0.16);

    const PUSH_RANGE = 48; // Phạm vi cận chiến áp sát
    let pushedCount = 0;

    for (let j = enemies.length - 1; j >= 0; j--) {
      const e = enemies[j];
      const dx = e.x - player.x;
      const dy = e.y - player.y;
      const dist = Math.hypot(dx, dy);

      if (dist <= PUSH_RANGE + e.radius) {
        // Kiểm tra góc quét phía trước (khoảng 140 độ) hoặc cực sát người
        const angToEnemy = Math.atan2(dy, dx);
        let angDiff = Math.abs(angToEnemy - pushAngle);
        if (angDiff > Math.PI) angDiff = Math.PI * 2 - angDiff;

        if (angDiff < 1.35 || dist < 24) {
          pushedCount++;
          const pushForce = e.type === 'boss' ? 32 : (e.type === 'tank' || e.type === 'juggernaut' ? 58 : 92);
          const pushDirX = dist > 0.001 ? dx / dist : Math.cos(pushAngle);
          const pushDirY = dist > 0.001 ? dy / dist : Math.sin(pushAngle);

          e.x += pushDirX * pushForce;
          e.y += pushDirY * pushForce;
          e.stagger = 0.45;
          e.hurtTimer = 0.28;
          resolveEntityObstacleCollisions(e);

          // Gây chút sát thương va đập và choáng
          e.hp -= 12;
          spawnVfx('VFX_Impact_0', e.x, e.y, 0.35, 0.14);
          addFloatingText('STUN & PUSH!', e.x, e.y - 18, '#38bdf8');

          if (e.hp <= 0) {
            applyDamageToEnemy(j, 1, e.x, e.y, 0);
          }
        }
      }
    }

    if (pushedCount > 0) {
      playSound('melee_impact', player.x);
      addFloatingText(`ĐÃ ĐẨY VĂNG ${pushedCount} QUÁI!`, player.x, player.y - 28, '#38bdf8');
    } else {
      addFloatingText('CẬN CHIẾN ĐẨY LÙI [Q]', player.x, player.y - 20, '#94a3b8');
    }
  }

  function tryDodge() {
    if (player.dodgeCooldown > 0 || player.isDodging || player.hp <= 0 || gameState.status !== 'playing') return;

    const st = CAMPAIGN_STAGES[gameState.stageIndex] || CAMPAIGN_STAGES[0];
    const dodgeCost = Math.round(35 * playerMods.dodgeStaminaMult * st.mutator.staminaCostMult);

    if (player.stamina < dodgeCost) {
      addFloatingText(`CẦN ${dodgeCost} STAMINA ĐỂ LĂN!`, player.x, player.y - 18, '#f59e0b');
      return;
    }

    player.stamina = Math.max(0, player.stamina - dodgeCost);
    player.staminaRegenDelay = 0.55;
    player.isDodging = true;
    player.dodgeTimer = player.dodgeDuration;
    player.dodgeCooldown = 0.55;
    player.invulnerableTimer = 0.38;

    const len = Math.hypot(player.moveX, player.moveY);
    if (len > 0) {
      player.dodgeDirX = player.moveX / len;
      player.dodgeDirY = player.moveY / len;
    } else {
      player.dodgeDirX = Math.cos(player.facingAngle);
      player.dodgeDirY = Math.sin(player.facingAngle);
    }
    playSound('dodge', player.x);
  }

  function tryInteract() {
    if (gameState.status !== 'playing') return;

    if (Math.hypot(player.x - workbench.x, player.y - workbench.y) < 52) {
      const cost = player.weaponTier * 18;
      if (player.weaponTier >= 4) {
        addFloatingText('VŨ KHÍ ĐÃ ĐẠT TIER 4 TỐI ĐA!', workbench.x, workbench.y - 24, '#facc15');
      } else if (player.scrap >= cost) {
        player.scrap -= cost;
        player.weaponTier++;
        playSound('stage_clear');
        addFloatingText(`NÂNG CẤP SÚNG TIER ${player.weaponTier} (+20% DMG)!`, workbench.x, workbench.y - 24, '#4ade80');
      } else {
        addFloatingText(`CẦN ${cost} SCRAP ĐỂ NÂNG CẤP TIER ${player.weaponTier + 1}`, workbench.x, workbench.y - 24, '#f87171');
      }
      return;
    }

    if (gameState.stageIndex === 8 && Math.hypot(player.x - extractionGate.x, player.y - extractionGate.y) < 62) {
      if (gameState.hasEscapeKey) {
        gameState.status = 'won';
        playSound('stage_clear');
      } else {
        addFloatingText('CỔNG KHÓA • HẠ BOSS BIO-TITAN ĐỂ LẤY KEYCARD!', extractionGate.x, extractionGate.y + 24, '#f87171');
      }
    }
  }

  function fireCurrentWeapon() {
    const w = WEAPONS[player.activeSlot];
    if (player.fireTimer > 0 || player.isReloading || player.hp <= 0 || gameState.status !== 'playing') return;
    if (player.currentMag[player.activeSlot] <= 0) {
      reloadWeapon();
      return;
    }

    const st = CAMPAIGN_STAGES[gameState.stageIndex] || CAMPAIGN_STAGES[0];
    const sCost = w.staminaCost * playerMods.fireStaminaMult * st.mutator.staminaCostMult;
    const isExhausted = player.stamina < sCost;

    player.stamina = Math.max(0, player.stamina - sCost);
    player.staminaRegenDelay = 0.42;

    player.currentMag[player.activeSlot]--;
    player.fireTimer = w.fireRate * playerMods.fireRateMult * (isExhausted ? 1.55 : 1.0);
    player.shootAnimTimer = 0.22;
    gameState.shotsFired++;
    playSound(w.sound);
    gameState.screenShake = player.activeSlot === 2 ? 5.5 : 2.2;

    const baseAngle = Math.atan2(mouse.worldY - player.y, mouse.worldX - player.x);
    const muzzleX = player.x + Math.cos(baseAngle) * 15;
    const muzzleY = player.y + Math.sin(baseAngle) * 15;
    spawnVfx(w.muzzle, muzzleX, muzzleY, 0.35, 0.09, 'vfx', baseAngle);

    const tierBonus = (1 + (player.weaponTier - 1) * 0.2) * playerMods.dmgMult;
    for (let i = 0; i < w.pellets; i++) {
      const angle = baseAngle + (Math.random() - 0.5) * w.spread * (w.pellets > 1 ? 2 : 1);
      bullets.push({
        x: muzzleX,
        y: muzzleY,
        vx: Math.cos(angle) * 760,
        vy: Math.sin(angle) * 760,
        damage: Math.round(w.damage * tierBonus),
        knockback: w.knockback * playerMods.knockbackMult,
        range: w.range,
        distTravelled: 0,
        pierceLeft: playerMods.pierceCount,
        hitSet: new Set(),
        isPlayer: true
      });
    }
  }

  function applyDamageToEnemy(enemyIdx, rawDamage, hitX, hitY, knockback) {
    const e = enemies[enemyIdx];
    if (!e) return;

    // Boss jumping high in the air evades bullets
    if (e.type === 'boss' && e.moveState === 'executing' && e.currentAttack === 'leap' && e.jumpHeight > 25) {
      return;
    }

    let finalDamage = Math.round(rawDamage * (e.armorMultiplier || 1));
    let isCrit = false;
    if (e.type === 'boss' && e.weakPointTimer > 0) {
      finalDamage = Math.round(rawDamage * 2.0);
      isCrit = true;
    }

    e.hp -= finalDamage;
    e.stagger = e.type === 'boss' ? 0 : 0.11;
    e.hurtTimer = 0.22;

    if (e.type !== 'boss') {
      const kbScale = e.type === 'tank' || e.type === 'juggernaut' ? 0.30 : 1.0;
      const dx = e.x - hitX;
      const dy = e.y - hitY;
      const len = Math.hypot(dx, dy) || 1;
      e.x += (dx / len) * (knockback * kbScale);
      e.y += (dy / len) * (knockback * kbScale);
      resolveEntityObstacleCollisions(e);
    }

    if (e.type === 'juggernaut' && (e.armorMultiplier || 1) < 0.8) {
      playSound('armor_clang', e.x);
    }

    spawnVfx(`VFX_Blood_${Math.floor(Math.random() * 3)}`, e.x, e.y, 0.38, 0.22);
    spawnVfx(`VFX_Impact_${Math.floor(Math.random() * 3)}`, hitX, hitY, 0.3, 0.14);
    addFloatingText(isCrit ? `CRIT -${finalDamage}!` : `-${finalDamage}`, e.x, e.y - 16, isCrit ? '#facc15' : '#fca5a5');

    if (e.hp <= 0) {
      gameState.enemiesKilled++;
      if (e.type === 'boss') {
        playSound('boss_roar', e.x);
        playSound('boss_slam', e.x);
      } else if (e.type === 'soldier') {
        playSound('soldier_death', e.x);
      } else if (e.type === 'runner') {
        playSound('death_runner', e.x);
      } else if (e.type === 'tank') {
        playSound('death_tank', e.x);
      } else if (e.type === 'juggernaut') {
        playSound('death_juggernaut', e.x);
      } else if (e.type === 'acid_spitter') {
        playSound('death_spitter', e.x);
      } else {
        playSound('death_shambler', e.x);
      }
      spawnVfx('VFX_Blood_Large', e.x, e.y, 0.55, 0.45);

      if (playerMods.healOnKill > 0) {
        player.hp = Math.min(player.maxHp, player.hp + playerMods.healOnKill);
      }
      if (playerMods.staminaOnKill > 0) {
        player.stamina = Math.min(player.maxStamina, player.stamina + playerMods.staminaOnKill);
      }

      corpses.push({ type: e.type, x: e.x, y: e.y, flipX: e.flipX, age: 0, life: 6.0 });

      // Drops focus on crafting materials (Scrap & Gunpowder)!
      if (e.type === 'boss' && !e.isMiniBoss) {
        gameState.hasEscapeKey = true;
        pickups.push({ x: e.x, y: e.y, type: 'key', radius: 14 });
        addFloatingText('BIO-TITAN DEFEATED! NHẶT KEYCARD MỞ CỔNG [E]!', e.x, e.y - 28, '#facc15');
      } else {
        if (Math.random() < 0.72) pickups.push({ x: e.x - 6, y: e.y, type: 'scrap', amount: 4 + Math.floor(Math.random() * 4), radius: 10 });
        if (Math.random() < 0.45) pickups.push({ x: e.x + 6, y: e.y, type: 'gunpowder', amount: 1, radius: 10 });
        if (Math.random() < 0.12) pickups.push({ x: e.x, y: e.y + 8, type: 'ammo', amount: 1, radius: 10 });
        if (Math.random() < 0.14) pickups.push({ x: e.x, y: e.y - 8, type: 'medkit', amount: 1, radius: 10 });
      }
      enemies.splice(enemyIdx, 1);
    }
  }

  function damagePlayer(rawAmount, sourceType = 'hurt') {
    if (player.invulnerableTimer > 0 || player.hp <= 0) return;
    const amount = Math.max(1, Math.round(rawAmount * playerMods.dmgTakenMult));
    player.hp = Math.max(0, player.hp - amount);
    player.invulnerableTimer = 0.72;
    spawnVfx('VFX_Blood_0', player.x, player.y, 0.4, 0.25);
    if (player.hp <= 0) {
      playSound('player_death', player.x);
      gameState.status = 'game_over';
    } else if (sourceType === 'bite') {
      playSound('player_bite', player.x);
    } else {
      playSound('player_hurt', player.x);
    }
    addFloatingText(`-${amount} HP`, player.x, player.y - 16, '#ef4444');
  }

  // ==========================================
  // 9. BOSS 5-MOVESET AI CONTROLLER
  // ==========================================
  function chooseNextBossMoveset(e, distToPlayer) {
    const moves = ['leap', 'charge', 'mortar', 'radial_slam', 'sweep'];
    let candidates = moves.filter((m) => m !== e.lastMoveUsed);

    if (distToPlayer > 140) {
      // Far away: prefer Leap Slam, Bulldozer Charge, or Toxic Mortar!
      candidates = ['leap', 'charge', 'mortar'].filter((m) => m !== e.lastMoveUsed);
    } else if (distToPlayer < 85) {
      // Close range: prefer Radial Slam, Arm Sweep, or Leap on top!
      candidates = ['radial_slam', 'sweep', 'leap'].filter((m) => m !== e.lastMoveUsed);
    }

    const chosen = candidates[Math.floor(Math.random() * candidates.length)] || 'leap';
    e.lastMoveUsed = chosen;
    e.currentAttack = chosen;
    e.moveState = 'telegraph';

    const dx = player.x - e.x;
    const dy = player.y - e.y;
    const dist = Math.hypot(dx, dy) || 1;

    if (chosen === 'leap') {
      // Lock onto player's current position (clamped inside arena)
      e.targetX = Math.max(65, Math.min(WORLD_W - 65, player.x));
      e.targetY = Math.max(70, Math.min(WORLD_H - 65, player.y));
      e.startX = e.x;
      e.startY = e.y;
      e.telegraphRadius = 82;
      e.telegraphDuration = e.isEnraged ? 0.90 : 1.15;
      e.telegraphTimer = e.telegraphDuration;
      addFloatingText('⚠ BIO-TITAN LEAPING! NÉ KHỎI VÒNG ĐỎ!', e.targetX, e.targetY - 26, '#fb7185');
    } else if (chosen === 'charge') {
      e.chargeDirX = dx / dist;
      e.chargeDirY = dy / dist;
      e.telegraphAngle = Math.atan2(dy, dx);
      e.telegraphDuration = e.isEnraged ? 0.72 : 0.92;
      e.telegraphTimer = e.telegraphDuration;
      addFloatingText('⚠ BULLDOZER CHARGE! LĂN NÉ NGANG!', e.x, e.y - 36, '#facc15');
    } else if (chosen === 'mortar') {
      e.telegraphDuration = 0.65;
      e.telegraphTimer = e.telegraphDuration;
      addFloatingText('⚠ TOXIC MORTAR BARRAGE!', e.x, e.y - 36, '#4ade80');
    } else if (chosen === 'radial_slam') {
      e.telegraphRadius = 92;
      e.telegraphDuration = e.isEnraged ? 0.85 : 1.05;
      e.telegraphTimer = e.telegraphDuration;
      addFloatingText('⚠ SEISMIC SLAM + SHARD NOVA!', e.x, e.y - 36, '#ef4444');
    } else if (chosen === 'sweep') {
      e.telegraphRadius = 84;
      e.telegraphAngle = Math.atan2(dy, dx);
      e.telegraphDuration = e.isEnraged ? 0.65 : 0.82;
      e.telegraphTimer = e.telegraphDuration;
    }
  }

  function updateBossAI(e, dt) {
    const dx = player.x - e.x;
    const dy = player.y - e.y;
    const dist = Math.hypot(dx, dy) || 1;
    e.flipX = dx < 0;

    if (!e.isEnraged && e.hp <= e.maxHp * 0.55) {
      e.isEnraged = true;
      e.speed *= 1.25;
      gameState.screenShake = 16;
      playSound('boss_roar', e.x);
      addFloatingText('THE BIO-TITAN ENRAGED (PHASE 2: FASTER MOVESETS)!', e.x, e.y - 46, '#ef4444');
    }

    // 1. TELEGRAPH PHASE
    if (e.moveState === 'telegraph') {
      e.telegraphTimer -= dt;
      if (e.telegraphTimer <= 0) {
        e.moveState = 'executing';

        if (e.currentAttack === 'leap') {
          e.execDuration = 0.48;
          e.execTimer = e.execDuration;
          playSound('boss_jump', e.x);
        } else if (e.currentAttack === 'charge') {
          e.execDuration = 0.62;
          e.execTimer = e.execDuration;
          playSound('boss_charge', e.x);
        } else if (e.currentAttack === 'mortar') {
          // Spawn 3 to 5 airborne mortar bombs targeting around player
          const bombCount = e.isEnraged ? 5 : 3;
          for (let b = 0; b < bombCount; b++) {
            const offsetAngle = (b / bombCount) * Math.PI * 2 + Math.random() * 0.5;
            const offsetDist = b === 0 ? 12 : (38 + Math.random() * 48);
            const tx = Math.max(55, Math.min(WORLD_W - 55, player.x + Math.cos(offsetAngle) * offsetDist));
            const ty = Math.max(60, Math.min(WORLD_H - 55, player.y + Math.sin(offsetAngle) * offsetDist));
            mortarBombs.push({
              startX: e.x,
              startY: e.y - 20,
              targetX: tx,
              targetY: ty,
              timer: 0.85 + b * 0.16,
              duration: 0.85 + b * 0.16,
              radius: 34
            });
          }
          playSound('boss_mortar', e.x);
          e.moveState = 'idle';
          e.currentAttack = null;
          e.actionTimer = e.isEnraged ? 2.1 : 2.8;
        } else if (e.currentAttack === 'radial_slam') {
          e.attackAnimTimer = 0.5;
          e.weakPointTimer = 1.9;
          gameState.screenShake = 16;
          playSound('boss_slam', e.x);
          spawnVfx('Telegraph_Shockwave_Ring', e.x, e.y, 1.15, 0.38, 'bossHud');

          if (dist <= e.telegraphRadius) {
            damagePlayer(28);
          }

          // Fire radial ring of 8 (or 12 in Phase 2) toxic shards!
          const shardCount = e.isEnraged ? 12 : 8;
          for (let s = 0; s < shardCount; s++) {
            const ang = (s / shardCount) * Math.PI * 2;
            bullets.push({
              x: e.x + Math.cos(ang) * 20,
              y: e.y + Math.sin(ang) * 20,
              vx: Math.cos(ang) * 235,
              vy: Math.sin(ang) * 235,
              damage: 14,
              range: 260,
              distTravelled: 0,
              isPlayer: false
            });
          }

          e.moveState = 'idle';
          e.currentAttack = null;
          e.actionTimer = e.isEnraged ? 2.2 : 3.1;
        } else if (e.currentAttack === 'sweep') {
          e.attackAnimTimer = 0.45;
          e.weakPointTimer = 1.5;
          gameState.screenShake = 11;
          playSound('boss_sweep', e.x);

          // Lunge slightly forward
          e.x += Math.cos(e.telegraphAngle) * 24;
          e.y += Math.sin(e.telegraphAngle) * 24;
          resolveEntityObstacleCollisions(e);

          const angleToPlayer = Math.atan2(player.y - e.y, player.x - e.x);
          let angleDiff = Math.abs(angleToPlayer - e.telegraphAngle);
          if (angleDiff > Math.PI) angleDiff = Math.PI * 2 - angleDiff;

          if (dist <= e.telegraphRadius + 10 && angleDiff <= 1.05) {
            damagePlayer(24);
            // Knock player back!
            player.x += Math.cos(e.telegraphAngle) * 42;
            player.y += Math.sin(e.telegraphAngle) * 42;
            resolveEntityObstacleCollisions(player);
          }

          e.moveState = 'idle';
          e.currentAttack = null;
          e.actionTimer = e.isEnraged ? 1.9 : 2.6;
        }
      }
      return;
    }

    // 2. EXECUTING PHASE (FOR LEAP SLAM & BULLDOZER CHARGE)
    if (e.moveState === 'executing') {
      e.execTimer -= dt;

      if (e.currentAttack === 'leap') {
        const t = 1 - Math.max(0, e.execTimer / e.execDuration);
        e.x = e.startX + (e.targetX - e.startX) * t;
        e.y = e.startY + (e.targetY - e.startY) * t;
        e.jumpHeight = Math.sin(t * Math.PI) * 95; // High parabolic jump arc!

        if (e.execTimer <= 0) {
          e.jumpHeight = 0;
          e.attackAnimTimer = 0.5;
          e.weakPointTimer = 2.0; // Expose weakpoint after landing!
          gameState.screenShake = 20;
          playSound('boss_slam');
          spawnVfx('Telegraph_Shockwave_Ring', e.x, e.y, 1.25, 0.42, 'bossHud');
          spawnVfx('VFX_Explosion_1', e.x, e.y, 1.1, 0.35);

          // Crush nearby destructible props on landing!
          for (let pIdx = props.length - 1; pIdx >= 0; pIdx--) {
            const pr = props[pIdx];
            if (Math.hypot(pr.x - e.x, pr.y - e.y) <= e.telegraphRadius) {
              if (pr.explosive) {
                const px = pr.x, py = pr.y;
                props.splice(pIdx, 1);
                triggerBarrelExplosion(px, py);
              } else if (pr.destructible) {
                props.splice(pIdx, 1);
              }
            }
          }

          resolveEntityObstacleCollisions(e);

          if (Math.hypot(player.x - e.x, player.y - e.y) <= e.telegraphRadius) {
            damagePlayer(32);
          }

          e.moveState = 'idle';
          e.currentAttack = null;
          e.actionTimer = e.isEnraged ? 2.1 : 3.0;
        }
        return;
      }

      if (e.currentAttack === 'charge') {
        const chargeSpeed = e.isEnraged ? 380 : 335;
        e.x += e.chargeDirX * chargeSpeed * dt;
        e.y += e.chargeDirY * chargeSpeed * dt;

        // Smash destructible crates/barrels in charge path
        for (let pIdx = props.length - 1; pIdx >= 0; pIdx--) {
          const pr = props[pIdx];
          if (Math.hypot(pr.x - e.x, pr.y - e.y) <= e.radius + pr.radius + 4) {
            if (pr.explosive) {
              const px = pr.x, py = pr.y;
              props.splice(pIdx, 1);
              triggerBarrelExplosion(px, py);
            } else if (pr.destructible) {
              props.splice(pIdx, 1);
            }
          }
        }

        resolveEntityObstacleCollisions(e);

        if (Math.hypot(player.x - e.x, player.y - e.y) <= e.radius + player.radius + 6) {
          damagePlayer(26);
        }

        if (e.execTimer <= 0) {
          e.weakPointTimer = 1.6;
          e.moveState = 'idle';
          e.currentAttack = null;
          e.actionTimer = e.isEnraged ? 2.0 : 2.8;
        }
        return;
      }
    }

    // 3. IDLE / CHASE PHASE
    e.actionTimer -= dt;
    if (e.actionTimer <= 0) {
      chooseNextBossMoveset(e, dist);
      return;
    }

    if (dist > 34) {
      e.x += (dx / dist) * e.speed * dt;
      e.y += (dy / dist) * e.speed * dt;
      e.stepSoundTimer = (e.stepSoundTimer || 0) - dt;
      if (e.stepSoundTimer <= 0) {
        playSound('boss_step', e.x);
        e.stepSoundTimer = e.isEnraged ? 0.42 : 0.56;
      }
    }
    resolveEntityObstacleCollisions(e);

    if (dist < e.radius + player.radius) {
      e.attackAnimTimer = 0.35;
      damagePlayer(e.attackDamage, 'bite');
    }
  }

  // ==========================================
  // 10. UPDATE LOOP (60 FPS)
  // ==========================================
  let lastTime = performance.now();

  function update(dt) {
    gameState.globalTime += dt;
    if (gameState.screenShake > 0) gameState.screenShake = Math.max(0, gameState.screenShake - dt * 26);
    if (gameState.bannerTimer > 0) gameState.bannerTimer -= dt;

    mouse.worldX = mouse.x + camera.x;
    mouse.worldY = mouse.y + camera.y;

    if (gameState.status !== 'playing') return;

    const currentStage = CAMPAIGN_STAGES[gameState.stageIndex] || CAMPAIGN_STAGES[0];

    if (enemies.length === 0 && gameState.stageIndex < 8) {
      gameState.status = 'stage_clear';
      playSound('stage_clear');
      return;
    }

    if (player.invulnerableTimer > 0) player.invulnerableTimer -= dt;
    if (player.shootAnimTimer > 0) player.shootAnimTimer -= dt;
    if (player.meleePushTimer > 0) player.meleePushTimer -= dt;
    if (player.meleeCooldown > 0) player.meleeCooldown -= dt;
    if (player.fireTimer > 0) player.fireTimer -= dt;
    if (player.dodgeCooldown > 0) player.dodgeCooldown -= dt;

    if (player.staminaRegenDelay > 0) {
      player.staminaRegenDelay -= dt;
    } else if (!player.isDodging && player.stamina < player.maxStamina) {
      const baseRegen = player.isMoving ? 22 : 32;
      const regenRate = baseRegen * playerMods.staminaRegenMult * currentStage.mutator.staminaRegenMult;
      player.stamina = Math.min(player.maxStamina, player.stamina + regenRate * dt);
    }

    const exhaustedSpeedMult = player.stamina < 5 ? 0.80 : 1.0;
    const aimingPenalty = player.shootAnimTimer > 0 ? 0.80 : 1.0;
    const effectiveSpeed = player.baseSpeed * playerMods.moveSpeedMult * exhaustedSpeedMult * aimingPenalty;

    if (player.isDodging) {
      player.dodgeTimer -= dt;
      player.x += player.dodgeDirX * (player.baseSpeed * 2.25) * dt;
      player.y += player.dodgeDirY * (player.baseSpeed * 2.25) * dt;
      resolveEntityObstacleCollisions(player);

      if (Math.random() > 0.3) {
        const progress = 1 - Math.max(0, player.dodgeTimer / player.dodgeDuration);
        const dFrame = Math.min(4, Math.floor(progress * 5));
        player.afterimages.push({
          x: player.x, y: player.y,
          sprite: `Player_Dodge_${dFrame}`,
          flipX: player.flipX,
          life: 0.18
        });
      }
      if (player.dodgeTimer <= 0) player.isDodging = false;
    } else {
      let mx = 0, my = 0;
      if (keys['KeyW'] || keys['ArrowUp']) my -= 1;
      if (keys['KeyS'] || keys['ArrowDown']) my += 1;
      if (keys['KeyA'] || keys['ArrowLeft']) mx -= 1;
      if (keys['KeyD'] || keys['ArrowRight']) mx += 1;
      player.moveX = mx;
      player.moveY = my;
      const len = Math.hypot(mx, my);
      player.isMoving = len > 0;
      if (len > 0) {
        player.x += (mx / len) * effectiveSpeed * dt;
        player.y += (my / len) * effectiveSpeed * dt;
        player.animTimer += dt * 8.5;
      }
      resolveEntityObstacleCollisions(player);
    }

    if (player.isReloading) {
      player.reloadTimer -= dt;
      if (player.reloadTimer <= 0) {
        const w = WEAPONS[player.activeSlot];
        const needed = w.magSize - player.currentMag[player.activeSlot];
        const avail = Math.min(needed, player.ammo[w.ammoType]);
        player.currentMag[player.activeSlot] += avail;
        player.ammo[w.ammoType] -= avail;
        player.isReloading = false;
      }
    }

    player.facingAngle = Math.atan2(mouse.worldY - player.y, mouse.worldX - player.x);
    player.flipX = Math.cos(player.facingAngle) < -0.05;

    if (WEAPONS[player.activeSlot].fireMode === 'auto') {
      if (mouse.isDown) fireCurrentWeapon();
    } else if (mouse.wasPressed) {
      fireCurrentWeapon();
      mouse.wasPressed = false;
    }

    for (let i = player.afterimages.length - 1; i >= 0; i--) {
      player.afterimages[i].life -= dt;
      if (player.afterimages[i].life <= 0) player.afterimages.splice(i, 1);
    }

    camera.update(player.x, player.y);

    // Bullets update
    for (let i = bullets.length - 1; i >= 0; i--) {
      const b = bullets[i];
      const sx = b.vx * dt;
      const sy = b.vy * dt;
      b.x += sx;
      b.y += sy;
      b.distTravelled += Math.hypot(sx, sy);

      let removeBullet = false;

      for (let pIdx = props.length - 1; pIdx >= 0; pIdx--) {
        const pr = props[pIdx];
        if (Math.hypot(b.x - pr.x, b.y - pr.y) < pr.radius + 2) {
          removeBullet = true;
          spawnVfx('VFX_Impact_0', b.x, b.y, 0.28, 0.12);
          if (pr.destructible) {
            pr.hp -= b.damage;
            if (pr.hp <= 0) {
              const px = pr.x, py = pr.y, isExp = pr.explosive;
              props.splice(pIdx, 1);
              if (isExp) {
                triggerBarrelExplosion(px, py);
              } else {
                playSound('hit');
                // Crates drop Scrap + Gunpowder for crafting!
                pickups.push({ x: px - 6, y: py, type: 'scrap', amount: 6, radius: 10 });
                pickups.push({ x: px + 6, y: py, type: 'gunpowder', amount: 1, radius: 10 });
              }
            }
          }
          break;
        }
      }

      if (!removeBullet && b.isPlayer) {
        for (let j = enemies.length - 1; j >= 0; j--) {
          const e = enemies[j];
          if (b.hitSet && b.hitSet.has(e)) continue;
          if (Math.hypot(b.x - e.x, b.y - e.y) < e.radius + 4) {
            if (b.hitSet) b.hitSet.add(e);
            applyDamageToEnemy(j, b.damage, b.x - b.vx * 0.02, b.y - b.vy * 0.02, b.knockback);
            if (b.pierceLeft > 0) {
              b.pierceLeft--;
            } else {
              removeBullet = true;
            }
            break;
          }
        }
      } else if (!removeBullet && !b.isPlayer) {
        if (Math.hypot(b.x - player.x, b.y - player.y) < player.radius + 3) {
          damagePlayer(b.damage);
          removeBullet = true;
        }
      }

      if (removeBullet || b.distTravelled >= b.range || b.x < 18 || b.x > WORLD_W - 18 || b.y < 18 || b.y > WORLD_H - 18) {
        bullets.splice(i, 1);
      }
    }

    // Acid Projectiles
    for (let i = acidProjectiles.length - 1; i >= 0; i--) {
      const ap = acidProjectiles[i];
      ap.x += ap.vx * dt;
      ap.y += ap.vy * dt;
      ap.life -= dt;
      if (Math.hypot(ap.x - player.x, ap.y - player.y) < player.radius + 5) {
        damagePlayer(12);
        ap.life = 0;
      }
      if (ap.life <= 0) {
        hazards.push({ x: ap.x, y: ap.y, radius: 24, duration: 5.0, type: 'acid' });
        acidProjectiles.splice(i, 1);
      }
    }

    // Boss Airborne Mortar Bombs
    for (let i = mortarBombs.length - 1; i >= 0; i--) {
      const mb = mortarBombs[i];
      mb.timer -= dt;
      if (mb.timer <= 0) {
        playSound('hit');
        spawnVfx('VFX_Explosion_0', mb.targetX, mb.targetY, 0.55, 0.22);
        hazards.push({ x: mb.targetX, y: mb.targetY, radius: 26, duration: 5.5, type: 'acid' });
        if (Math.hypot(player.x - mb.targetX, player.y - mb.targetY) <= mb.radius) {
          damagePlayer(18);
        }
        mortarBombs.splice(i, 1);
      }
    }

    // Distinct creature ambient vocals with 2D spatial stereo audio
    zombieGrowlCooldown -= dt;
    if (zombieGrowlCooldown <= 0 && enemies.length > 0) {
      let nearest = null;
      let minDist = 260;
      for (let i = 0; i < enemies.length; i++) {
        const en = enemies[i];
        if (en.type === 'boss') continue;
        const d = Math.hypot(en.x - player.x, en.y - player.y);
        if (d < minDist) {
          minDist = d;
          nearest = en;
        }
      }
      if (nearest) {
        if (nearest.type === 'runner') playSound('growl_runner', nearest.x);
        else if (nearest.type === 'tank') playSound('growl_tank', nearest.x);
        else if (nearest.type === 'acid_spitter') playSound('growl_spitter', nearest.x);
        else if (nearest.type === 'juggernaut') playSound('growl_juggernaut', nearest.x);
        else if (nearest.type === 'soldier') playSound('soldier_radio', nearest.x);
        else playSound('growl_shambler', nearest.x);
        zombieGrowlCooldown = 2.8 + Math.random() * 2.8;
      } else {
        zombieGrowlCooldown = 1.2;
      }
    }

    // Enemies AI
    for (let i = 0; i < enemies.length; i++) {
      const e = enemies[i];
      e.animTimer += dt * 8;
      if (e.hurtTimer > 0) e.hurtTimer -= dt;
      if (e.attackAnimTimer > 0) e.attackAnimTimer -= dt;
      if (e.aimTimer > 0) e.aimTimer -= dt;
      if (e.weakPointTimer > 0) e.weakPointTimer -= dt;

      if (e.type === 'boss') {
        updateBossAI(e, dt);
        continue;
      }

      if (e.stagger > 0) {
        e.stagger -= dt;
        continue;
      }

      const dx = player.x - e.x;
      const dy = player.y - e.y;
      const dist = Math.hypot(dx, dy) || 1;
      e.flipX = dx < 0;

      if (e.type === 'soldier') {
        if (dist > 175) {
          e.x += (dx / dist) * e.speed * dt;
          e.y += (dy / dist) * e.speed * dt;
        } else if (dist < 105) {
          e.x -= (dx / dist) * e.speed * 0.75 * dt;
          e.y -= (dy / dist) * e.speed * 0.75 * dt;
        }
        resolveEntityObstacleCollisions(e);
        e.shootTimer -= dt;
        if (e.shootTimer <= 0.45 && e.shootTimer > 0) {
          e.aimTimer = 0.1;
          if (!e.radioChirpPlayed) {
            e.radioChirpPlayed = true;
            playSound('soldier_radio', e.x);
          }
        }
        if (e.shootTimer <= 0) {
          e.shootTimer = 2.0 + Math.random() * 0.5;
          e.radioChirpPlayed = false;
          e.attackAnimTimer = 0.35;
          bullets.push({
            x: e.x, y: e.y,
            vx: (dx / dist) * 350,
            vy: (dy / dist) * 350,
            damage: e.attackDamage, range: 330, distTravelled: 0, isPlayer: false
          });
          spawnVfx('VFX_Muzzle_Small', e.x + (dx / dist) * 10, e.y + (dy / dist) * 10, 0.28, 0.08);
          playSound('soldier_rifle', e.x);
        }
        continue;
      }

      if (e.type === 'acid_spitter') {
        if (dist > 145) {
          e.x += (dx / dist) * e.speed * dt;
          e.y += (dy / dist) * e.speed * dt;
        }
        resolveEntityObstacleCollisions(e);
        e.spitTimer -= dt;
        if (e.spitTimer <= 0) {
          e.spitTimer = 2.6;
          e.attackAnimTimer = 0.45;
          const travelTime = Math.min(0.85, dist / 240);
          acidProjectiles.push({
            x: e.x, y: e.y,
            vx: (dx / dist) * 240,
            vy: (dy / dist) * 240,
            life: Math.max(0.25, travelTime)
          });
          playSound('acid_spit', e.x);
        }
        continue;
      }

      if (dist > 6) {
        e.x += (dx / dist) * e.speed * dt;
        e.y += (dy / dist) * e.speed * dt;
      }

      for (let k = i + 1; k < enemies.length; k++) {
        const other = enemies[k];
        const sdx = e.x - other.x;
        const sdy = e.y - other.y;
        const sdist = Math.hypot(sdx, sdy);
        const minSep = (e.radius + other.radius) * 0.85;
        if (sdist > 0.001 && sdist < minSep) {
          const push = (minSep - sdist) * 0.5;
          e.x += (sdx / sdist) * push;
          e.y += (sdy / sdist) * push;
          other.x -= (sdx / sdist) * push;
          other.y -= (sdy / sdist) * push;
        }
      }

      resolveEntityObstacleCollisions(e);

      if (dist < e.radius + player.radius + 2) {
        e.attackAnimTimer = 0.35;
        damagePlayer(e.attackDamage, 'bite');
      }
    }

    // Hazards
    for (let i = hazards.length - 1; i >= 0; i--) {
      const h = hazards[i];
      h.duration -= dt;
      if (Math.hypot(player.x - h.x, player.y - h.y) < h.radius) {
        damagePlayer(h.type === 'fire' ? 9 : 7);
      }
      if (h.duration <= 0) hazards.splice(i, 1);
    }

    // Pickups (Scrap, Gunpowder, Sparse Ammo, Medkit, Keycard)
    for (let i = pickups.length - 1; i >= 0; i--) {
      const p = pickups[i];
      if (Math.hypot(player.x - p.x, player.y - p.y) < player.radius + p.radius + 12) {
        if (p.type === 'scrap') {
          player.scrap += p.amount;
          addFloatingText(`+${p.amount} SCRAP`, p.x, p.y, '#38bdf8');
        } else if (p.type === 'gunpowder') {
          player.gunpowder += p.amount;
          addFloatingText(`+${p.amount} THUỐC SÚNG`, p.x, p.y, '#fb923c');
        } else if (p.type === 'ammo') {
          player.ammo.handgun += 8;
          player.ammo.shotgun += 3;
          player.ammo.smg += 15;
          addFloatingText('+SMALL AMMO PACK', p.x, p.y, '#f59e0b');
        } else if (p.type === 'medkit') {
          player.medkits++;
          addFloatingText('+1 MEDKIT', p.x, p.y, '#4ade80');
        } else if (p.type === 'key') {
          gameState.hasEscapeKey = true;
          addFloatingText('KEYCARD ACQUIRED! RA CỔNG THOÁT [E]!', p.x, p.y, '#facc15');
        }
        playSound('pickup');
        pickups.splice(i, 1);
      }
    }

    for (let i = vfxSprites.length - 1; i >= 0; i--) {
      vfxSprites[i].life -= dt;
      if (vfxSprites[i].life <= 0) vfxSprites.splice(i, 1);
    }
    for (let i = corpses.length - 1; i >= 0; i--) {
      corpses[i].age += dt;
      corpses[i].life -= dt;
      if (corpses[i].life <= 0) corpses.splice(i, 1);
    }
    for (let i = floatingTexts.length - 1; i >= 0; i--) {
      floatingTexts[i].y -= dt * 22;
      floatingTexts[i].life -= dt;
      if (floatingTexts[i].life <= 0) floatingTexts.splice(i, 1);
    }
  }

  // ==========================================
  // 11. SPRITE ANIMATION RESOLVERS
  // ==========================================
  function getPlayerSpriteName() {
    if (player.isDodging) {
      const progress = 1 - Math.max(0, player.dodgeTimer / player.dodgeDuration);
      const idx = Math.min(4, Math.max(0, Math.floor(progress * 5)));
      return `Player_Dodge_${idx}`;
    }
    if (player.shootAnimTimer > 0) {
      const idx = Math.floor((0.22 - player.shootAnimTimer) / 0.055) % 4;
      return `Player_Shoot_Side_${Math.max(0, idx)}`;
    }
    if (player.isMoving) {
      const f = Math.floor(player.animTimer) % 4;
      if (Math.abs(player.moveY) > Math.abs(player.moveX)) {
        return player.moveY < 0 ? `Player_Run_Up_${f}` : `Player_Run_Down_${f}`;
      }
      return `Player_Run_Side_${f}`;
    }
    const deg = (player.facingAngle * 180) / Math.PI;
    if (deg < -45 && deg > -135) return 'Player_Idle_Up';
    if (deg > 45 && deg < 135) return 'Player_Idle_Down';
    if (deg >= -45 && deg <= 45 && deg < -15) return 'Player_Idle_ThreeQuarter';
    return 'Player_Idle_Side';
  }

  function drawEnemyWithAnimation(e) {
    const f6 = Math.floor(e.animTimer) % 6;
    const f4 = Math.floor(e.animTimer) % 4;
    const f3 = Math.floor(e.animTimer) % 3;
    const f2 = Math.floor(e.animTimer) % 2;

    if (e.type === 'shambler') {
      const name = e.hurtTimer > 0 ? `Zombie_Shambler_Hurt_${f2}` : `Zombie_Shambler_Walk_${f6}`;
      return drawSprite('zombies', name, e.x, e.y + 12, 0.28, e.flipX);
    }
    if (e.type === 'runner') {
      const name = e.attackAnimTimer > 0 ? `Zombie_Runner_Attack_${f2}` : `Zombie_Runner_Walk_${f6}`;
      return drawSprite('zombies', name, e.x, e.y + 12, 0.27, e.flipX);
    }
    if (e.type === 'tank') {
      const name = e.attackAnimTimer > 0 ? `Zombie_Tank_Attack_${f2}` : `Zombie_Tank_Walk_${f6}`;
      return drawSprite('zombies', name, e.x, e.y + 16, 0.44, e.flipX);
    }
    if (e.type === 'acid_spitter') {
      const name = e.attackAnimTimer > 0 ? `Zombie_AcidSpitter_Attack_${f2}` : `Zombie_AcidSpitter_Walk_${f3}`;
      return drawSprite('mutants', name, e.x, e.y + 12, 0.30, e.flipX);
    }
    if (e.type === 'juggernaut') {
      const name = e.attackAnimTimer > 0 ? `Zombie_ArmoredJuggernaut_Attack_${f2}` : `Zombie_ArmoredJuggernaut_Walk_${f3}`;
      return drawSprite('mutants', name, e.x, e.y + 16, 0.46, e.flipX);
    }
    if (e.type === 'soldier') {
      let name = `Soldier_Walk_${f4}`;
      if (e.hurtTimer > 0) name = `Soldier_Hurt_${f2}`;
      else if (e.attackAnimTimer > 0) name = `Soldier_Fire_${f2}`;
      else if (e.aimTimer > 0) name = `Soldier_Aim_${f2}`;
      return drawSprite('soldier', name, e.x, e.y + 12, 0.45, e.flipX);
    }
    if (e.type === 'boss') {
      const bossScale = e.isMiniBoss ? 0.56 : 0.74; // Towering Giant Boss!
      let name = e.isEnraged ? 'Boss_Enraged' : `Boss_Idle_${f2}`;
      if (e.moveState === 'telegraph' || e.moveState === 'executing' || e.attackAnimTimer > 0) {
        const atkFrame = e.moveState === 'telegraph' ? 0 : 1;
        name = (e.currentAttack === 'sweep' || e.currentAttack === 'charge')
          ? `Boss_Sweep_${atkFrame}`
          : `Boss_Slam_${atkFrame}`;
      }
      // Draw shadow on ground when leaping high
      if (e.jumpHeight > 0) {
        ctx.fillStyle = 'rgba(0, 0, 0, 0.55)';
        ctx.beginPath();
        ctx.ellipse(e.x, e.y + 12, 26, 12, 0, 0, Math.PI * 2);
        ctx.fill();
      }
      return drawSprite('boss', name, e.x, e.y + 28 - (e.jumpHeight || 0), bossScale, e.flipX);
    }
    return false;
  }

  function drawCorpse(c) {
    const f = c.age < 0.25 ? 0 : 1;
    const alpha = Math.min(0.85, c.life / 1.5);
    if (c.type === 'shambler') drawSprite('zombies', `Zombie_Shambler_Death_${f}`, c.x, c.y + 12, 0.28, c.flipX, alpha);
    else if (c.type === 'runner') drawSprite('zombies', `Zombie_Runner_Death_${f}`, c.x, c.y + 12, 0.27, c.flipX, alpha);
    else if (c.type === 'tank') drawSprite('zombies', `Zombie_Tank_Death_${f}`, c.x, c.y + 16, 0.44, c.flipX, alpha);
    else if (c.type === 'acid_spitter') drawSprite('mutants', 'Zombie_AcidSpitter_Death_0', c.x, c.y + 12, 0.30, c.flipX, alpha);
    else if (c.type === 'juggernaut') drawSprite('mutants', 'Zombie_ArmoredJuggernaut_Death_0', c.x, c.y + 16, 0.46, c.flipX, alpha);
    else if (c.type === 'soldier') drawSprite('soldier', `Soldier_Death_${f}`, c.x, c.y + 12, 0.45, c.flipX, alpha);
    else if (c.type === 'boss') drawSprite('boss', 'Boss_Death', c.x, c.y + 26, 0.68, c.flipX, alpha);
  }

  // ==========================================
  // 12. RENDER LOOP (PIXEL-PERFECT CANVAS 2D)
  // ==========================================
  function render() {
    const stageInfo = CAMPAIGN_STAGES[gameState.stageIndex] || CAMPAIGN_STAGES[0];
    ctx.save();

    const shakeX = gameState.screenShake > 0 ? (Math.random() - 0.5) * gameState.screenShake : 0;
    const shakeY = gameState.screenShake > 0 ? (Math.random() - 0.5) * gameState.screenShake : 0;
    ctx.translate(-Math.floor(camera.x + shakeX), -Math.floor(camera.y + shakeY));

    // 1. Tilemap Floor & Walls
    ctx.fillStyle = '#121520';
    ctx.fillRect(0, 0, WORLD_W, WORLD_H);

    const tileSheet = sheets.tiles;
    const tileImg = tileSheet?.img;
    const hasTileImg = tileImg && tileImg.naturalWidth > 0 && tileImg.naturalHeight > 0;
    for (let tx = 0; tx < WORLD_W; tx += TILE_SIZE) {
      for (let ty = 0; ty < WORLD_H; ty += TILE_SIZE) {
        if (tx + TILE_SIZE < camera.x || tx > camera.x + V_WIDTH || ty + TILE_SIZE < camera.y || ty > camera.y + V_HEIGHT) continue;
        const isBorder = tx === 0 || ty === 0 || tx >= WORLD_W - TILE_SIZE || ty >= WORLD_H - TILE_SIZE;
        let tName = 'Tile_Floor_Concrete_Clean';
        if (isBorder) {
          tName = (tx === 0 || tx >= WORLD_W - TILE_SIZE) && (ty === 0 || ty >= WORLD_H - TILE_SIZE)
            ? 'Tile_Wall_Corner'
            : (ty === 0 ? 'Tile_Wall_Concrete_Top' : 'Tile_Wall_Reinforced');
        } else {
          const gx = tx / TILE_SIZE, gy = ty / TILE_SIZE;
          if (gx === 14 || gx === 15) tName = (gy === 4 || gy === 15) ? 'Tile_Floor_Hazard_Stripe' : 'Tile_Floor_Metal_Grate';
          else if (gy === 9 || gy === 10) tName = 'Tile_Floor_Asphalt';
          else if (((gx * 7 + gy * 13) & 7) === 0) tName = 'Tile_Floor_Cracked';
          else if (((gx * 11 + gy * 5) & 15) === 0) tName = 'Tile_Floor_Bloodstained';
        }
        if (hasTileImg) {
          const s = tileSheet.sprites[tName] || tileSheet.sprites['Tile_Floor_Concrete_Clean'];
          if (s) {
            const sy = tileImg.naturalHeight - s.y - s.h;
            ctx.drawImage(tileImg, s.x, sy, s.w, s.h, tx, ty, TILE_SIZE, TILE_SIZE);
            continue;
          }
        }
        // Procedural tactile floor fallback
        ctx.fillStyle = isBorder ? '#1e2436' : (((Math.floor(tx / TILE_SIZE) + Math.floor(ty / TILE_SIZE)) % 2 === 0) ? '#151924' : '#191e2b');
        ctx.fillRect(tx, ty, TILE_SIZE, TILE_SIZE);
        ctx.strokeStyle = '#232b3d';
        ctx.strokeRect(tx, ty, TILE_SIZE, TILE_SIZE);
      }
    }

    // 2. Outpost Workbench & Extraction Gate
    drawSprite('outpost', 'Outpost_Workbench', workbench.x, workbench.y + 16, 0.45);
    ctx.font = 'bold 7px monospace';
    ctx.fillStyle = '#38bdf8';
    ctx.textAlign = 'center';
    ctx.fillText(`WORKBENCH [E] (T${player.weaponTier})`, workbench.x, workbench.y - 22);

    const gateSprite = gameState.hasEscapeKey ? 'Extraction_Gate_Unlocked' : 'Extraction_Gate_Locked';
    drawSprite('gate', gateSprite, extractionGate.x, extractionGate.y + 18, 0.55);
    ctx.fillStyle = gameState.hasEscapeKey ? '#4ade80' : '#f87171';
    ctx.fillText(gameState.hasEscapeKey ? 'EXIT GATE OPEN [E]' : `EXIT GATE (${stageInfo.id})`, extractionGate.x, extractionGate.y - 20);

    // 3. Hazards
    const hFrame = Math.floor(gameState.globalTime * 5) % 2;
    for (const h of hazards) {
      const hSprite = h.type === 'fire' ? `Hazard_Fire_Pool_${hFrame}` : `Hazard_Acid_Pool_${hFrame}`;
      drawSprite('hazards', hSprite, h.x, h.y + 18, 0.55);
    }

    // 4. Mortar Bomb Target Warnings on Ground
    for (const mb of mortarBombs) {
      const progress = 1 - Math.max(0, mb.timer / mb.duration);
      ctx.save();
      ctx.strokeStyle = '#4ade80';
      ctx.fillStyle = 'rgba(74, 222, 128, 0.22)';
      ctx.beginPath();
      ctx.arc(mb.targetX, mb.targetY, mb.radius, 0, Math.PI * 2);
      ctx.fill();
      ctx.stroke();

      ctx.strokeStyle = '#ef4444';
      ctx.beginPath();
      ctx.arc(mb.targetX, mb.targetY, mb.radius * (1 - progress * 0.8), 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }

    // 5. Corpses
    for (const c of corpses) drawCorpse(c);

    // 6. Solid Environment Props
    for (const pr of props) {
      drawSprite('props', pr.sprite, pr.x, pr.y + 16, 0.42);
      if (pr.destructible && pr.hp < pr.maxHp) {
        ctx.fillStyle = '#0f172a';
        ctx.fillRect(pr.x - 12, pr.y - 20, 24, 3);
        ctx.fillStyle = '#f59e0b';
        ctx.fillRect(pr.x - 11, pr.y - 19, 22 * (pr.hp / pr.maxHp), 1.5);
      }
    }

    // 7. Pickups (Scrap, Gunpowder, Ammo, Medkit, Keycard)
    for (const p of pickups) {
      const bob = Math.sin(gameState.globalTime * 6) * 2;
      if (p.type === 'scrap') drawSprite('outpost', 'Outpost_Scrap_Metal', p.x, p.y + 10 + bob, 0.28);
      else if (p.type === 'gunpowder') drawSprite('outpost', 'Outpost_Gunpowder', p.x, p.y + 10 + bob, 0.28);
      else if (p.type === 'ammo') drawSprite('outpost', 'Outpost_Ammo_Crate', p.x, p.y + 10 + bob, 0.28);
      else if (p.type === 'medkit') drawSprite('outpost', 'Outpost_Medkit_Small', p.x, p.y + 10 + bob, 0.28);
      else if (p.type === 'key') drawSprite('gate', 'Keycard_Zone_Escape', p.x, p.y + 12 + bob, 0.36);
    }

    // 8. Boss Multi-Moveset Telegraph Indicators
    for (const e of enemies) {
      if (e.type !== 'boss') continue;
      const pulse = 0.65 + Math.sin(gameState.globalTime * 18) * 0.22;

      if (e.moveState === 'telegraph' || (e.moveState === 'executing' && e.currentAttack === 'leap')) {
        if (e.currentAttack === 'leap') {
          // Draw Leap Landing Zone at targetX, targetY!
          drawSprite('bossHud', 'Telegraph_Circle_GroundSlam', e.targetX, e.targetY, 1.75, false, pulse, 0, true);
          ctx.save();
          ctx.strokeStyle = '#fef08a';
          ctx.lineWidth = 1.5;
          const shrink = e.moveState === 'telegraph' ? (e.telegraphTimer / e.telegraphDuration) : 0.15;
          ctx.beginPath();
          ctx.arc(e.targetX, e.targetY, Math.max(8, e.telegraphRadius * shrink), 0, Math.PI * 2);
          ctx.stroke();
          ctx.restore();
        } else if (e.currentAttack === 'charge') {
          // Draw Bulldozer Charge Red Corridor!
          ctx.save();
          ctx.translate(e.x, e.y);
          ctx.rotate(e.telegraphAngle);
          ctx.fillStyle = `rgba(239, 68, 68, ${pulse * 0.45})`;
          ctx.fillRect(0, -24, 230, 48);
          ctx.strokeStyle = '#fb7185';
          ctx.lineWidth = 1.5;
          ctx.strokeRect(0, -24, 230, 48);
          ctx.restore();
        } else if (e.currentAttack === 'sweep') {
          drawSprite('bossHud', 'Telegraph_Cone_ArmSweep', e.x, e.y, 1.5, false, pulse, e.telegraphAngle, true);
        } else if (e.currentAttack === 'radial_slam') {
          drawSprite('bossHud', 'Telegraph_Circle_GroundSlam', e.x, e.y, 1.85, false, pulse, 0, true);
        }
      }
    }

    // 9. Dodge Afterimages
    for (const ai of player.afterimages) {
      drawSprite('player', ai.sprite, ai.x, ai.y + 10, 0.30, ai.flipX, ai.life * 2.2);
    }

    // 10. Depth-sorted Actors
    const renderList = enemies.map((e) => ({ kind: 'enemy', y: e.y, ref: e }));
    if (player.hp > 0) renderList.push({ kind: 'player', y: player.y, ref: player });
    renderList.sort((a, b) => a.y - b.y);

    for (const item of renderList) {
      if (item.kind === 'player') {
        const visible = player.invulnerableTimer <= 0 || Math.floor(player.invulnerableTimer * 18) % 2 === 0;
        if (visible) {
          drawSprite('player', getPlayerSpriteName(), player.x, player.y + 10, 0.30, player.flipX);
        }
        // Diegetic micro HP & Stamina bars under player's feet during active combat
        if (gameState.status === 'playing' && (player.hp < player.maxHp || player.stamina < player.maxStamina - 1 || player.isReloading)) {
          const bx = Math.floor(player.x - 11);
          const by = Math.floor(player.y + 13);
          ctx.fillStyle = 'rgba(5, 8, 15, 0.72)';
          ctx.fillRect(bx - 1, by - 1, 24, 6);
          ctx.fillStyle = player.hp > 35 ? '#e11d48' : '#ef4444';
          ctx.fillRect(bx, by, 22 * Math.max(0, player.hp / player.maxHp), 2);
          ctx.fillStyle = player.isReloading ? '#38bdf8' : (player.stamina >= 35 ? '#f59e0b' : '#64748b');
          const subRatio = player.isReloading
            ? Math.max(0, 1 - (player.reloadTimer / (WEAPONS[player.activeSlot].reloadTime * playerMods.reloadMult)))
            : Math.max(0, player.stamina / player.maxStamina);
          ctx.fillRect(bx, by + 2.5, 22 * subRatio, 1.5);
        }
      } else {
        const e = item.ref;
        drawEnemyWithAnimation(e);
        if (e.type === 'boss' && e.weakPointTimer > 0) {
          drawSprite('bossHud', 'Telegraph_WeakPoint_Marker', e.x, e.y - 26, 0.40, false, 0.95, 0, true);
        }
        if (e.hp < e.maxHp && e.type !== 'boss') {
          ctx.fillStyle = '#090d16';
          ctx.fillRect(e.x - 14, e.y - e.radius - 14, 28, 4);
          ctx.fillStyle = e.type === 'juggernaut' ? '#38bdf8' : '#ef4444';
          ctx.fillRect(e.x - 13, e.y - e.radius - 13, 26 * Math.max(0, e.hp / e.maxHp), 2);
        }
      }
    }

    // 11. Bullets, Acid Projectiles & Airborne Mortar Bombs
    for (const b of bullets) {
      ctx.fillStyle = b.isPlayer ? '#fef08a' : '#fb7185';
      ctx.fillRect(Math.floor(b.x) - 1.5, Math.floor(b.y) - 1.5, 3, 3);
    }
    for (const ap of acidProjectiles) {
      drawSprite('hazards', 'Hazard_Projectile_Acid', ap.x, ap.y, 0.32, false, 1, 0, true);
    }
    for (const mb of mortarBombs) {
      const t = 1 - Math.max(0, mb.timer / mb.duration);
      const bx = mb.startX + (mb.targetX - mb.startX) * t;
      const by = mb.startY + (mb.targetY - mb.startY) * t - Math.sin(t * Math.PI) * 75;
      drawSprite('hazards', 'Hazard_Projectile_Acid', bx, by, 0.48, false, 1, t * 8, true);
    }

    // 12. VFX Sprites
    for (const v of vfxSprites) {
      drawSprite(v.sheetKey, v.spriteName, v.x, v.y, v.scale, false, v.life / v.maxLife, v.rotation, true);
    }

    // 13. Floating Texts
    for (const ft of floatingTexts) {
      ctx.font = 'bold 8px monospace';
      ctx.fillStyle = ft.color;
      ctx.textAlign = 'center';
      ctx.fillText(ft.text, ft.x, ft.y);
    }

    ctx.restore();

    // ==========================================
    // 13. COMPACT TRANSLUCENT HUD WITH SMART PROXIMITY AUTO-FADE
    // ==========================================
    const pScreenX = player.x - camera.x;
    const pScreenY = player.y - camera.y;

    function hudAlphaForRect(rx, ry, rw, rh) {
      if (gameState.status !== 'playing') return 0.90;
      const pad = 18;
      const playerNear = pScreenX >= rx - pad && pScreenX <= rx + rw + pad && pScreenY >= ry - pad && pScreenY <= ry + rh + pad;
      const mouseNear = mouse.x >= rx - 8 && mouse.x <= rx + rw + 8 && mouse.y >= ry - 8 && mouse.y <= ry + rh + 8;
      return (playerNear || mouseNear) ? 0.30 : 0.90;
    }

    function drawHudText(text, x, y, color, align = 'left') {
      ctx.textAlign = align;
      ctx.fillStyle = 'rgba(0, 0, 0, 0.85)';
      ctx.fillText(text, x + 0.8, y + 0.8);
      ctx.fillStyle = color;
      ctx.fillText(text, x, y);
    }

    // --- TOP-LEFT: Compact HP + Stamina + Single-Row Resources (126 x 37) ---
    ctx.save();
    ctx.globalAlpha = hudAlphaForRect(5, 5, 126, 37);
    ctx.fillStyle = 'rgba(8, 12, 22, 0.56)';
    ctx.fillRect(5, 5, 126, 37);
    ctx.strokeStyle = player.hp <= 35 ? 'rgba(239, 68, 68, 0.85)' : 'rgba(71, 85, 105, 0.65)';
    ctx.strokeRect(5, 5, 126, 37);

    // HP Bar (sleek)
    drawUiSprite('hud', 'HUD_Icon_Health', 7, 7, 11, 11);
    ctx.fillStyle = 'rgba(15, 23, 42, 0.78)';
    ctx.fillRect(20, 8, 107, 9);
    ctx.fillStyle = player.hp > 35 ? '#e11d48' : '#ef4444';
    ctx.fillRect(21, 9, 105 * Math.max(0, player.hp / player.maxHp), 7);
    ctx.font = 'bold 7px monospace';
    drawHudText(`${Math.ceil(player.hp)}/${player.maxHp}`, 73, 15, '#ffffff', 'center');

    // Stamina Bar (ultra-slim)
    drawUiSprite('hud', 'HUD_Icon_Dodge', 8, 19, 9, 9);
    ctx.fillStyle = 'rgba(15, 23, 42, 0.78)';
    ctx.fillRect(20, 20, 107, 6);
    ctx.fillStyle = player.stamina >= 35 ? '#f59e0b' : '#64748b';
    ctx.fillRect(21, 21, 105 * Math.max(0, player.stamina / player.maxStamina), 4);

    // Compact 1-Line Resource Strip (Scrap | Gunpowder | Medkit | Craft)
    ctx.font = 'bold 6.5px monospace';
    drawUiSprite('outpost', 'Outpost_Scrap_Metal', 7, 29, 10, 10);
    drawHudText(`${player.scrap}`, 18, 37, '#38bdf8', 'left');

    drawUiSprite('outpost', 'Outpost_Gunpowder', 34, 29, 10, 10);
    drawHudText(`${player.gunpowder}`, 45, 37, '#fb923c', 'left');

    drawUiSprite('outpost', 'Outpost_Medkit_Small', 58, 29, 10, 10);
    drawHudText(`${player.medkits}[H]`, 69, 37, '#4ade80', 'left');

    drawHudText(`C:${gameState.craftsLeftThisStage}/${gameState.maxCraftsThisStage}`, 127, 37, gameState.craftsLeftThisStage > 0 ? '#facc15' : '#ef4444', 'right');
    ctx.restore();

    // --- BOTTOM-LEFT: Compact Weapon & Ammo Pill (118 x 24) ---
    const w = WEAPONS[player.activeSlot];
    ctx.save();
    ctx.globalAlpha = hudAlphaForRect(5, V_HEIGHT - 29, 118, 24);
    ctx.fillStyle = 'rgba(8, 12, 22, 0.56)';
    ctx.fillRect(5, V_HEIGHT - 29, 118, 24);
    ctx.strokeStyle = 'rgba(71, 85, 105, 0.65)';
    ctx.strokeRect(5, V_HEIGHT - 29, 118, 24);
    drawUiSprite('weapons', w.sprite, 7, V_HEIGHT - 28, 22, 22);
    ctx.font = 'bold 6.5px monospace';
    drawHudText(`${w.name} T${player.weaponTier}`, 31, V_HEIGHT - 20, '#f59e0b', 'left');
    ctx.font = 'bold 8.5px monospace';
    const lowAmmo = player.ammo[w.ammoType] <= w.magSize;
    const ammoColor = player.isReloading ? '#fb7185' : (lowAmmo ? '#facc15' : '#ffffff');
    drawHudText(player.isReloading ? 'RELOAD...' : `${player.currentMag[player.activeSlot]} / ${player.ammo[w.ammoType]}`, 31, V_HEIGHT - 9, ammoColor, 'left');
    ctx.restore();

    // --- BOTTOM-CENTER: Compact QuickSlots (21 x 21) ---
    ctx.save();
    ctx.globalAlpha = hudAlphaForRect(V_WIDTH / 2 - 36, V_HEIGHT - 26, 72, 22);
    for (let sIdx = 1; sIdx <= 3; sIdx++) {
      const sx = V_WIDTH / 2 - 35 + (sIdx - 1) * 25;
      const sy = V_HEIGHT - 26;
      ctx.fillStyle = player.activeSlot === sIdx ? 'rgba(225, 29, 72, 0.35)' : 'rgba(8, 12, 22, 0.55)';
      ctx.fillRect(sx, sy, 21, 21);
      ctx.strokeStyle = player.activeSlot === sIdx ? '#fb7185' : 'rgba(71, 85, 105, 0.65)';
      ctx.strokeRect(sx, sy, 21, 21);
      drawUiSprite('weapons', WEAPONS[sIdx].sprite, sx + 1, sy + 2, 18, 18);
      ctx.font = 'bold 6px monospace';
      drawHudText(`${sIdx}`, sx + 2, sy + 7, '#e2e8f0', 'left');
    }
    ctx.restore();

    // --- TOP-CENTER: Sleek Boss Health Bar ---
    const boss = enemies.find((e) => e.type === 'boss');
    if (boss) {
      ctx.save();
      ctx.globalAlpha = hudAlphaForRect(V_WIDTH / 2 - 86, 5, 172, 17);
      ctx.fillStyle = 'rgba(10, 12, 22, 0.68)';
      ctx.fillRect(V_WIDTH / 2 - 86, 5, 172, 17);
      ctx.strokeStyle = boss.isEnraged ? '#fb7185' : '#ef4444';
      ctx.strokeRect(V_WIDTH / 2 - 86, 5, 172, 17);
      ctx.fillStyle = boss.isEnraged ? '#e11d48' : '#b91c1c';
      ctx.fillRect(V_WIDTH / 2 - 84, 7, 168 * Math.max(0, boss.hp / boss.maxHp), 13);
      ctx.font = 'bold 7px monospace';
      const moveLabel = boss.currentAttack ? ` [${boss.currentAttack.toUpperCase()}]` : '';
      const bossName = boss.isMiniBoss ? 'MINI-BOSS' : 'BIO-TITAN';
      drawHudText(`${bossName}${moveLabel}: ${Math.ceil(boss.hp)}/${boss.maxHp}`, V_WIDTH / 2, 16, '#ffffff', 'center');
      ctx.restore();
    }

    // --- TOP-RIGHT: Compact Stage & Enemy Counter Pill (106 x 23) ---
    ctx.save();
    ctx.globalAlpha = hudAlphaForRect(V_WIDTH - 111, 5, 106, 23);
    ctx.fillStyle = 'rgba(8, 12, 22, 0.56)';
    ctx.fillRect(V_WIDTH - 111, 5, 106, 23);
    ctx.strokeStyle = 'rgba(71, 85, 105, 0.65)';
    ctx.strokeRect(V_WIDTH - 111, 5, 106, 23);
    ctx.font = 'bold 7.5px monospace';
    drawHudText(`MÀN ${stageInfo.id} • ${enemies.length} QUÁI`, V_WIDTH - 9, 14, '#facc15', 'right');
    ctx.font = 'bold 6.5px monospace';
    drawHudText(`T${stageInfo.floor}/3 | x${(stageInfo.mutator.enemyHpMult * (1 + playerMods.enemyHpBonus)).toFixed(1)} | Thẻ:${gameState.chosenCards.length}`, V_WIDTH - 9, 24, '#fb7185', 'right');
    ctx.restore();

    // Stage Banner (Tự mờ dần và biến mất trong 1.0 giây để không cản trở tầm nhìn)
    if (gameState.bannerTimer > 0 && gameState.status === 'playing') {
      const alpha = Math.min(1.0, gameState.bannerTimer / 0.3);
      ctx.save();
      ctx.globalAlpha = Math.max(0, alpha);
      ctx.fillStyle = 'rgba(7, 10, 18, 0.72)';
      ctx.fillRect(0, 52, V_WIDTH, 34);
      ctx.fillStyle = '#facc15';
      ctx.font = 'bold 11px monospace';
      ctx.textAlign = 'center';
      ctx.fillText(stageInfo.name, V_WIDTH / 2, 66);
      ctx.fillStyle = '#fb7185';
      ctx.font = 'bold 7.5px monospace';
      ctx.fillText(stageInfo.mutatorDesc, V_WIDTH / 2, 79);
      ctx.restore();
    }

    // BUFF / DEBUFF TACTICAL DRAFT MODAL
    if (gameState.status === 'buff_draft') {
      ctx.fillStyle = 'rgba(6, 8, 15, 0.92)';
      ctx.fillRect(0, 0, V_WIDTH, V_HEIGHT);

      ctx.fillStyle = '#facc15';
      ctx.font = 'bold 12px monospace';
      ctx.textAlign = 'center';
      ctx.fillText(`CHỌN ĐỘT BIẾN CHIẾN THUẬT — ${stageInfo.name}`, V_WIDTH / 2, 26);
      ctx.fillStyle = '#fb7185';
      ctx.font = '8px monospace';
      ctx.fillText(stageInfo.mutatorDesc, V_WIDTH / 2, 42);

      for (let i = 0; i < gameState.draftCards.length; i++) {
        const c = gameState.draftCards[i];
        const cx = 24 + i * 148;
        const cy = 58;
        const hover = mouse.x >= cx && mouse.x <= cx + 136 && mouse.y >= cy && mouse.y <= cy + 172;

        ctx.fillStyle = hover ? '#1e263d' : '#121726';
        ctx.fillRect(cx, cy, 136, 172);
        ctx.strokeStyle = hover ? '#fb7185' : '#334155';
        ctx.lineWidth = hover ? 2 : 1;
        ctx.strokeRect(cx, cy, 136, 172);
        ctx.lineWidth = 1;

        ctx.fillStyle = '#38bdf8';
        ctx.font = 'bold 8px monospace';
        ctx.textAlign = 'center';
        ctx.fillText(`PHÍM [${i + 1}]`, cx + 68, cy + 18);

        ctx.fillStyle = '#f8fafc';
        ctx.font = 'bold 7.5px monospace';
        ctx.fillText(c.title, cx + 68, cy + 36);

        ctx.fillStyle = 'rgba(34, 197, 94, 0.14)';
        ctx.fillRect(cx + 6, cy + 48, 124, 46);
        ctx.fillStyle = '#4ade80';
        ctx.font = 'bold 7.5px monospace';
        ctx.fillText('▲ BUFF:', cx + 68, cy + 62);
        wrapText(c.buffText, cx + 68, cy + 75, 116, 10);

        ctx.fillStyle = 'rgba(239, 68, 68, 0.14)';
        ctx.fillRect(cx + 6, cy + 100, 124, 46);
        ctx.fillStyle = '#fb7185';
        ctx.font = 'bold 7.5px monospace';
        ctx.fillText('▼ DEBUFF:', cx + 68, cy + 114);
        wrapText(c.debuffText, cx + 68, cy + 127, 116, 10);

        ctx.fillStyle = hover ? '#e11d48' : '#26304a';
        ctx.fillRect(cx + 14, cy + 150, 108, 16);
        ctx.fillStyle = '#ffffff';
        ctx.font = 'bold 7.5px monospace';
        ctx.fillText(`CHỌN THẺ [${i + 1}]`, cx + 68, cy + 161);
      }

      ctx.fillStyle = '#94a3b8';
      ctx.font = '8px monospace';
      ctx.fillText('Bấm phím [1], [2], [3] hoặc Click chuột vào thẻ để bắt đầu màn chơi', V_WIDTH / 2, 248);
    } else if (gameState.status === 'start_menu') {
      ctx.fillStyle = 'rgba(6, 8, 15, 0.90)';
      ctx.fillRect(0, 0, V_WIDTH, V_HEIGHT);
      drawUiSprite('player', 'Player_Idle_ThreeQuarter', V_WIDTH / 2 - 84, 30, 48, 48);
      drawUiSprite('boss', 'Boss_Idle_0', V_WIDTH / 2 + 18, 16, 72, 72);

      ctx.fillStyle = '#fb7185';
      ctx.font = 'bold 14.5px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('DARK ANIME SURVIVAL: GIANT BOSS & CRAFTING EDITION', V_WIDTH / 2, 102);
      ctx.fillStyle = '#facc15';
      ctx.font = '8px monospace';
      ctx.fillText('Boss Khổng Lồ 5 Chiêu (Nhảy Vồ, Húc, Pháo Axit, Dậm Đạn Tỏa, Quét Tay)', V_WIDTH / 2, 120);
      ctx.fillStyle = '#cbd5e1';
      ctx.fillText('Đạn Khan Hiếm • Nhặt Scrap & Thuốc Súng Bấm [C] Chế Đạn (Tối đa 3 lần/màn)', V_WIDTH / 2, 138);
      ctx.fillText('WASD: Di chuyển | Space: Lăn né (35 Stamina) | Chuột Trái: Bắn | 1/2/3: Đổi súng', V_WIDTH / 2, 156);

      const percent = Math.min(100, Math.floor((loadedAssetsCount / totalAssets) * 100));
      if (!allAssetsReady) {
        ctx.fillStyle = '#0f172a';
        ctx.fillRect(V_WIDTH / 2 - 120, 180, 240, 38);
        ctx.strokeStyle = '#475569';
        ctx.strokeRect(V_WIDTH / 2 - 120, 180, 240, 38);
        ctx.fillStyle = '#1e293b';
        ctx.fillRect(V_WIDTH / 2 - 116, 208, 232, 6);
        ctx.fillStyle = '#38bdf8';
        ctx.fillRect(V_WIDTH / 2 - 116, 208, (232 * percent) / 100, 6);

        ctx.fillStyle = '#f8fafc';
        ctx.font = 'bold 9.5px monospace';
        ctx.fillText(`ĐANG TẢI DỮ LIỆU GAME (${percent}%)`, V_WIDTH / 2, 198);
        ctx.font = '7.5px monospace';
        ctx.fillStyle = '#94a3b8';
        ctx.fillText(`${loadedAssetsCount}/${totalAssets} tài nguyên • ${lastLoadedLabel}`, V_WIDTH / 2, 228);
      } else {
        ctx.fillStyle = '#e11d48';
        ctx.fillRect(V_WIDTH / 2 - 110, 182, 220, 36);
        ctx.strokeStyle = '#fda4af';
        ctx.lineWidth = 1.5;
        ctx.strokeRect(V_WIDTH / 2 - 110, 182, 220, 36);
        ctx.lineWidth = 1;
        ctx.fillStyle = '#ffffff';
        ctx.font = 'bold 11px monospace';
        ctx.fillText('BẮT ĐẦU CHIẾN DỊCH [ENTER]', V_WIDTH / 2, 204);
      }
    } else if (gameState.status === 'ready_gate') {
      ctx.fillStyle = 'rgba(6, 8, 15, 0.78)';
      ctx.fillRect(0, 0, V_WIDTH, V_HEIGHT);

      ctx.fillStyle = '#facc15';
      ctx.font = 'bold 15px monospace';
      ctx.textAlign = 'center';
      ctx.fillText(`MÀN ${stageInfo.id}: SẴN SÀNG CHIẾN ĐẤU`, V_WIDTH / 2, 88);

      ctx.fillStyle = '#38bdf8';
      ctx.font = 'bold 10px monospace';
      ctx.fillText(`Đã nạp Đột biến: ${gameState.chosenCards.length > 0 ? gameState.chosenCards[gameState.chosenCards.length - 1].title : 'Cơ bản'}`, V_WIDTH / 2, 112);

      ctx.fillStyle = '#f87171';
      ctx.font = 'bold 8.5px monospace';
      ctx.fillText('Cơ chế phòng thủ: Bị quái dí sát bấm [Q] để đẩy văng và gây choáng!', V_WIDTH / 2, 134);

      ctx.fillStyle = '#e11d48';
      ctx.fillRect(V_WIDTH / 2 - 120, 162, 240, 36);
      ctx.strokeStyle = '#fda4af';
      ctx.lineWidth = 1.5;
      ctx.strokeRect(V_WIDTH / 2 - 120, 162, 240, 36);
      ctx.lineWidth = 1;
      ctx.fillStyle = '#ffffff';
      ctx.font = 'bold 10px monospace';
      ctx.fillText('CLICK CHUỘT HOẶC NHẤN PHÍM BẤT KỲ ĐỂ BẮT ĐẦU', V_WIDTH / 2, 184);

      ctx.fillStyle = '#94a3b8';
      ctx.font = '8px monospace';
      ctx.fillText('(Quái vật và nhân vật đều đang đóng băng chờ bạn sẵn sàng)', V_WIDTH / 2, 214);
    } else if (gameState.status === 'stage_clear') {
      ctx.fillStyle = 'rgba(6, 8, 15, 0.84)';
      ctx.fillRect(0, 0, V_WIDTH, V_HEIGHT);
      drawUiSprite('gate', 'Badge_Victory_Extraction', V_WIDTH / 2 - 22, 46, 44, 44);
      ctx.fillStyle = '#4ade80';
      ctx.font = 'bold 15px monospace';
      ctx.textAlign = 'center';
      ctx.fillText(`VƯỢT QUA MÀN ${stageInfo.id}!`, V_WIDTH / 2, 116);
      ctx.fillStyle = '#e2e8f0';
      ctx.font = '9px monospace';
      ctx.fillText('Thưởng qua màn: +20 HP • +6 Scrap • +1 Thuốc Súng • Reset Lượt Craft Đạn', V_WIDTH / 2, 138);
      ctx.fillStyle = '#38bdf8';
      ctx.font = 'bold 10px monospace';
      ctx.fillText('BẤM [ENTER], [SPACE] HOẶC CLICK ĐỂ SANG MÀN TIẾP THEO', V_WIDTH / 2, 168);
    } else if (gameState.status === 'won') {
      ctx.fillStyle = 'rgba(6, 8, 15, 0.88)';
      ctx.fillRect(0, 0, V_WIDTH, V_HEIGHT);
      drawUiSprite('gate', 'Badge_Victory_Extraction', V_WIDTH / 2 - 24, 42, 48, 48);
      ctx.fillStyle = '#4ade80';
      ctx.font = 'bold 15px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('CHIẾN THẮNG CẢ 3 TẦNG — EXTRACTION COMPLETE!', V_WIDTH / 2, 114);
      ctx.fillStyle = '#e2e8f0';
      ctx.font = '9px monospace';
      ctx.fillText(`Quái đã hạ: ${gameState.enemiesKilled}   |   Thẻ Đột Biến: ${gameState.chosenCards.length}`, V_WIDTH / 2, 138);
      ctx.fillStyle = '#38bdf8';
      ctx.font = 'bold 10px monospace';
      ctx.fillText('BẤM [R] ĐỂ CHƠI LẠI CHIẾN DỊCH MỚI', V_WIDTH / 2, 168);
    } else if (gameState.status === 'game_over') {
      ctx.fillStyle = 'rgba(6, 8, 15, 0.88)';
      ctx.fillRect(0, 0, V_WIDTH, V_HEIGHT);
      drawUiSprite('gate', 'Badge_Defeat_Skull', V_WIDTH / 2 - 24, 42, 48, 48);
      ctx.fillStyle = '#ef4444';
      ctx.font = 'bold 17px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('YOU DIED — OUTPOST OVERRUN', V_WIDTH / 2, 114);
      ctx.fillStyle = '#94a3b8';
      ctx.font = '9px monospace';
      ctx.fillText(`Ngã xuống tại Màn ${stageInfo.id}   |   Quái đã hạ: ${gameState.enemiesKilled}`, V_WIDTH / 2, 138);
      ctx.fillStyle = '#38bdf8';
      ctx.font = 'bold 10px monospace';
      ctx.fillText('BẤM [R] ĐỂ THỬ LẠI TỪ TẦNG 1-1', V_WIDTH / 2, 168);
    }

    if (!drawUiSprite('hud', 'HUD_Crosshair_Aim', mouse.x - 10, mouse.y - 10, 20, 20)) {
      ctx.strokeStyle = '#fb7185';
      ctx.strokeRect(mouse.x - 4, mouse.y - 4, 8, 8);
    }
  }

  function wrapText(text, x, y, maxWidth, lineHeight) {
    const words = text.split(' ');
    let line = '';
    let curY = y;
    for (let n = 0; n < words.length; n++) {
      const testLine = line + words[n] + ' ';
      if (ctx.measureText(testLine).width > maxWidth && n > 0) {
        ctx.fillText(line.trim(), x, curY);
        line = words[n] + ' ';
        curY += lineHeight;
      } else {
        line = testLine;
      }
    }
    ctx.fillText(line.trim(), x, curY);
  }

  function gameLoop(now) {
    const dt = Math.min(0.05, (now - lastTime) / 1000);
    lastTime = now;
    update(dt);
    render();
    requestAnimationFrame(gameLoop);
  }

  loadStageByIndex(0, false);
  requestAnimationFrame(gameLoop);
})();
