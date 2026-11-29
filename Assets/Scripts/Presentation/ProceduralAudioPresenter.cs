using System;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Inventory;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component providing zero-external-asset retro audio for combat and gameplay.
    /// Synthesizes pure PCM waveforms into memory-backed Unity <see cref="AudioClip"/> instances.
    /// Listens to domain events on <see cref="IEventBus"/> to trigger multi-layered sound cues.
    /// Follows design/gdd/audio-music-direction.md and ADR-0002.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralAudioPresenter : MonoBehaviour
    {
        [Header("Audio Configuration")]
        [SerializeField] private float _masterVolume = 0.85f;

        private AudioSource _audioSource;
        private readonly Dictionary<CombatSoundCue, AudioClip> _clips = new Dictionary<CombatSoundCue, AudioClip>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private bool _isInitialized;

        public AudioSource AudioSource => _audioSource != null ? _audioSource : (_audioSource = GetComponent<AudioSource>());
        public int SynthesizedClipCount => _clips.Count;
        public int PlayCount { get; private set; }
        public CombatSoundCue? LastPlayedCue { get; private set; }

        private void Awake()
        {
            EnsureAudioSource();
            SynthesizeAllClips();
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                Initialize(GameBootstrap.Instance);
            }
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
            foreach (var kvp in _clips)
            {
                if (kvp.Value != null)
                {
                    Destroy(kvp.Value);
                }
            }
            _clips.Clear();
        }

        public void Initialize(GameBootstrap bootstrap)
        {
            EnsureAudioSource();
            SynthesizeAllClips();
            UnsubscribeAll();

            IEventBus eventBus = bootstrap != null ? bootstrap.EventBus : GameBootstrap.Instance?.EventBus;
            if (eventBus != null)
            {
                _subscriptions.Add(eventBus.Subscribe<WeaponFiredEvent>(HandleWeaponFired));
                _subscriptions.Add(eventBus.Subscribe<PropExplodedEvent>(HandlePropExploded));
                _subscriptions.Add(eventBus.Subscribe<MedkitUsedEvent>(HandleMedkitUsed));
                _subscriptions.Add(eventBus.Subscribe<ItemCraftedEvent>(HandleItemCrafted));
                _subscriptions.Add(eventBus.Subscribe<WeaponAttachmentInstalledEvent>(HandleWeaponAttachmentInstalled));
                _subscriptions.Add(eventBus.Subscribe<ExtractionGateUnlockedEvent>(HandleExtractionGateUnlocked));
                _subscriptions.Add(eventBus.Subscribe<GameSessionEndedEvent>(HandleGameSessionEnded));
            }

            _isInitialized = true;
        }

        public AudioClip GetClip(CombatSoundCue cue)
        {
            if (!_clips.TryGetValue(cue, out AudioClip clip) || clip == null)
            {
                clip = SynthesizeClip(cue);
                _clips[cue] = clip;
            }
            return clip;
        }

        public bool PlayCue(CombatSoundCue cue, float volumeScale = 0.85f)
        {
            EnsureAudioSource();
            AudioClip clip = GetClip(cue);
            if (clip == null)
            {
                return false;
            }

            LastPlayedCue = cue;
            PlayCount++;

            if (_audioSource != null && _audioSource.enabled && _audioSource.gameObject.activeInHierarchy)
            {
                float finalVol = Mathf.Clamp01(volumeScale * _masterVolume);
                _audioSource.PlayOneShot(clip, finalVol);
            }
            return true;
        }

        private void HandleWeaponFired(WeaponFiredEvent evt)
        {
            CombatSoundCue cue = ProceduralSfxSynthesizer.ResolveWeaponFireCue(evt.AmmoType, evt.FireMode);
            PlayCue(cue);
        }

        private void HandlePropExploded(PropExplodedEvent evt)
        {
            PlayCue(CombatSoundCue.Explosion);
        }

        private void HandleMedkitUsed(MedkitUsedEvent evt)
        {
            PlayCue(CombatSoundCue.MedkitHeal);
        }

        private void HandleItemCrafted(ItemCraftedEvent evt)
        {
            PlayCue(CombatSoundCue.CraftAndUpgrade);
        }

        private void HandleWeaponAttachmentInstalled(WeaponAttachmentInstalledEvent evt)
        {
            PlayCue(CombatSoundCue.CraftAndUpgrade);
        }

        private void HandleExtractionGateUnlocked(ExtractionGateUnlockedEvent evt)
        {
            PlayCue(CombatSoundCue.CraftAndUpgrade);
        }

        private void HandleGameSessionEnded(GameSessionEndedEvent evt)
        {
            CombatSoundCue cue = evt.Outcome == GameSessionOutcome.Victory
                ? CombatSoundCue.ExtractionVictory
                : CombatSoundCue.PlayerDefeat;
            PlayCue(cue);
        }

        private void EnsureAudioSource()
        {
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
                if (_audioSource == null)
                {
                    _audioSource = gameObject.AddComponent<AudioSource>();
                }
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f; // 2D arcade combat audio
            }
        }

        private void SynthesizeAllClips()
        {
            Array cues = Enum.GetValues(typeof(CombatSoundCue));
            foreach (CombatSoundCue cue in cues)
            {
                if (!_clips.ContainsKey(cue) || _clips[cue] == null)
                {
                    _clips[cue] = SynthesizeClip(cue);
                }
            }
        }

        private AudioClip SynthesizeClip(CombatSoundCue cue)
        {
            float[] samples = ProceduralSfxSynthesizer.SynthesizePcmSamples(cue, ProceduralSfxSynthesizer.DefaultSampleRate);
            AudioClip clip = AudioClip.Create($"Procedural_{cue}", samples.Length, 1, ProceduralSfxSynthesizer.DefaultSampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void UnsubscribeAll()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i]?.Dispose();
            }
            _subscriptions.Clear();
        }
    }
}
