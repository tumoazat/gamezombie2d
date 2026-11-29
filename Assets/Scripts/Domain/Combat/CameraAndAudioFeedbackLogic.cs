using System;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.Combat
{
    public enum CombatSoundCue
    {
        PistolShot = 0,
        ShotgunBlast = 1,
        SmgShot = 2,
        WeaponReload = 3,
        Explosion = 4,
        BossGroundSlam = 5,
        MedkitHeal = 6,
        CraftAndUpgrade = 7,
        ExtractionVictory = 8,
        PlayerDefeat = 9,
        MeleePush = 10,
        ZombieGrowl = 11,
        ItemPickup = 12,
        DodgeRoll = 13
    }

    /// <summary>
    /// Pure domain camera rig logic supporting 16 PPU pixel snapping, bounding deadzone,
    /// smooth damping follow, aim lookahead, and configurable combat screen shake.
    /// Follows design/gdd/camera-view-framing.md and design/gdd/combat-feedback-readability.md.
    /// ADR-0001: Pure C# domain logic without engine references.
    /// </summary>
    public sealed class CameraRigLogic
    {
        public const float DefaultPixelsPerUnit = 16f;
        public const float DefaultDeadzoneHalfExtent = 0.25f; // 0.5 x 0.5 unit box
        public const float DefaultFollowDampingSeconds = 0.10f;
        public const float DefaultMaxAimLookahead = 2.5f;

        public const float PistolShakeDuration = 0.06f;
        public const float PistolShakeIntensity = 0.04f;

        public const float ShotgunShakeDuration = 0.15f;
        public const float ShotgunShakeIntensity = 0.15f;

        public const float SmgShakeDuration = 0.05f;
        public const float SmgShakeIntensity = 0.05f;

        public const float HeavyImpactShakeDuration = 0.35f;
        public const float HeavyImpactShakeIntensity = 0.50f;

        private float _shakePhase;

        public float PixelsPerUnit { get; }
        public float DeadzoneHalfExtent { get; }
        public float FollowDampingSeconds { get; }
        public float MaxAimLookahead { get; }

        public bool IsShakeEnabled { get; set; } = true;
        public float ShakeIntensityMultiplier { get; set; } = 1.0f;

        public Vector2D CurrentAnchorPosition { get; private set; }
        public Vector2D CurrentSnappedPosition { get; private set; }
        public Vector2D CurrentShakeOffset { get; private set; }
        public float ActiveShakeTimer { get; private set; }
        public float ActiveShakeIntensity { get; private set; }

        public CameraRigLogic(
            Vector2D initialPosition = default,
            float pixelsPerUnit = DefaultPixelsPerUnit,
            float deadzoneHalfExtent = DefaultDeadzoneHalfExtent,
            float followDampingSeconds = DefaultFollowDampingSeconds,
            float maxAimLookahead = DefaultMaxAimLookahead)
        {
            PixelsPerUnit = pixelsPerUnit > 0f ? pixelsPerUnit : DefaultPixelsPerUnit;
            DeadzoneHalfExtent = MathF.Max(0f, deadzoneHalfExtent);
            FollowDampingSeconds = MathF.Max(0.001f, followDampingSeconds);
            MaxAimLookahead = MathF.Max(0f, maxAimLookahead);

            CurrentAnchorPosition = initialPosition;
            CurrentSnappedPosition = SnapVectorToPpu(initialPosition);
            CurrentShakeOffset = Vector2D.Zero;
            ActiveShakeTimer = 0f;
            ActiveShakeIntensity = 0f;
        }

        public void SnapImmediate(Vector2D position)
        {
            CurrentAnchorPosition = position;
            CurrentShakeOffset = Vector2D.Zero;
            ActiveShakeTimer = 0f;
            ActiveShakeIntensity = 0f;
            CurrentSnappedPosition = SnapVectorToPpu(position);
        }

        public float SnapToPpu(float value)
        {
            return MathF.Round(value * PixelsPerUnit) / PixelsPerUnit;
        }

        public Vector2D SnapVectorToPpu(Vector2D pos)
        {
            return new Vector2D(SnapToPpu(pos.X), SnapToPpu(pos.Y));
        }

        public void TriggerShake(float durationSeconds, float intensityUnits)
        {
            if (!IsShakeEnabled || durationSeconds <= 0f || intensityUnits <= 0f)
            {
                return;
            }

            float effectiveIntensity = intensityUnits * MathF.Max(0f, ShakeIntensityMultiplier);
            if (effectiveIntensity <= 0f)
            {
                return;
            }

            ActiveShakeTimer = MathF.Max(ActiveShakeTimer, durationSeconds);
            ActiveShakeIntensity = MathF.Max(ActiveShakeIntensity, effectiveIntensity);
        }

        public void TriggerWeaponFireShake(AmmoType ammoType, FireMode fireMode)
        {
            if (ammoType == AmmoType.ShotgunShell || fireMode == FireMode.PelletSpread)
            {
                TriggerShake(ShotgunShakeDuration, ShotgunShakeIntensity);
            }
            else if (ammoType == AmmoType.SmgRound || fireMode == FireMode.Auto)
            {
                TriggerShake(SmgShakeDuration, SmgShakeIntensity);
            }
            else
            {
                TriggerShake(PistolShakeDuration, PistolShakeIntensity);
            }
        }

        public void TriggerHeavyImpactShake()
        {
            TriggerShake(HeavyImpactShakeDuration, HeavyImpactShakeIntensity);
        }

        public void ClearShake()
        {
            ActiveShakeTimer = 0f;
            ActiveShakeIntensity = 0f;
            CurrentShakeOffset = Vector2D.Zero;
        }

        public Vector2D Step(Vector2D playerPosition, Vector2D aimDirection, float aimLookaheadFactor, float deltaTime)
        {
            float dt = MathF.Max(0f, deltaTime);
            float clampedLookahead = Math.Clamp(aimLookaheadFactor, 0f, 1f);

            float deltaX = playerPosition.X - CurrentAnchorPosition.X;
            float deltaY = playerPosition.Y - CurrentAnchorPosition.Y;

            float desiredAnchorX = CurrentAnchorPosition.X;
            float desiredAnchorY = CurrentAnchorPosition.Y;

            if (MathF.Abs(deltaX) > DeadzoneHalfExtent)
            {
                desiredAnchorX = playerPosition.X - MathF.Sign(deltaX) * DeadzoneHalfExtent;
            }
            if (MathF.Abs(deltaY) > DeadzoneHalfExtent)
            {
                desiredAnchorY = playerPosition.Y - MathF.Sign(deltaY) * DeadzoneHalfExtent;
            }

            // Smooth damping
            float blend = dt <= 0f ? 1f : (FollowDampingSeconds <= 0.0001f ? 1f : 1f - MathF.Exp(-dt / FollowDampingSeconds));
            float newAnchorX = CurrentAnchorPosition.X + (desiredAnchorX - CurrentAnchorPosition.X) * blend;
            float newAnchorY = CurrentAnchorPosition.Y + (desiredAnchorY - CurrentAnchorPosition.Y) * blend;
            CurrentAnchorPosition = new Vector2D(newAnchorX, newAnchorY);

            // Aim lookahead offset
            Vector2D normAim = aimDirection.Normalized;
            float lookaheadDist = clampedLookahead * MaxAimLookahead;
            Vector2D lookaheadOffset = normAim.Magnitude > 0.0001f
                ? new Vector2D(normAim.X * lookaheadDist, normAim.Y * lookaheadDist)
                : Vector2D.Zero;

            // Screen shake update
            if (IsShakeEnabled && ActiveShakeTimer > 0f && ActiveShakeIntensity > 0f)
            {
                _shakePhase += dt * 47.5f + 1.35f;
                float ox = MathF.Cos(_shakePhase * 1.7f) * ActiveShakeIntensity;
                float oy = MathF.Sin(_shakePhase * 2.3f) * ActiveShakeIntensity;
                CurrentShakeOffset = new Vector2D(ox, oy);

                ActiveShakeTimer = MathF.Max(0f, ActiveShakeTimer - dt);
                if (ActiveShakeTimer <= 0f)
                {
                    ActiveShakeIntensity = 0f;
                    CurrentShakeOffset = Vector2D.Zero;
                }
            }
            else
            {
                ClearShake();
            }

            Vector2D rawPos = new Vector2D(
                CurrentAnchorPosition.X + lookaheadOffset.X + CurrentShakeOffset.X,
                CurrentAnchorPosition.Y + lookaheadOffset.Y + CurrentShakeOffset.Y);

            CurrentSnappedPosition = SnapVectorToPpu(rawPos);
            return CurrentSnappedPosition;
        }
    }

    /// <summary>
    /// Pure domain procedural PCM waveform synthesizer for retro combat audio.
    /// Generates normalized [-1f, 1f] PCM audio buffers entirely in memory without external audio assets.
    /// Follows design/gdd/audio-music-direction.md.
    /// </summary>
    public static class ProceduralSfxSynthesizer
    {
        public const int DefaultSampleRate = 22050;

        public static CombatSoundCue ResolveWeaponFireCue(AmmoType ammoType, FireMode fireMode)
        {
            if (ammoType == AmmoType.ShotgunShell || fireMode == FireMode.PelletSpread)
            {
                return CombatSoundCue.ShotgunBlast;
            }
            if (ammoType == AmmoType.SmgRound || fireMode == FireMode.Auto)
            {
                return CombatSoundCue.SmgShot;
            }
            return CombatSoundCue.PistolShot;
        }

        public static float[] SynthesizePcmSamples(CombatSoundCue cue, int sampleRate = DefaultSampleRate)
        {
            int rate = Math.Max(8000, sampleRate);
            return cue switch
            {
                CombatSoundCue.PistolShot => SynthesizePistolShot(rate),
                CombatSoundCue.ShotgunBlast => SynthesizeShotgunBlast(rate),
                CombatSoundCue.SmgShot => SynthesizeSmgShot(rate),
                CombatSoundCue.WeaponReload => SynthesizeWeaponReload(rate),
                CombatSoundCue.Explosion => SynthesizeExplosion(rate),
                CombatSoundCue.BossGroundSlam => SynthesizeBossGroundSlam(rate),
                CombatSoundCue.MedkitHeal => SynthesizeMedkitHeal(rate),
                CombatSoundCue.CraftAndUpgrade => SynthesizeCraftAndUpgrade(rate),
                CombatSoundCue.ExtractionVictory => SynthesizeExtractionVictory(rate),
                CombatSoundCue.PlayerDefeat => SynthesizePlayerDefeat(rate),
                CombatSoundCue.MeleePush => SynthesizeMeleePush(rate),
                CombatSoundCue.ZombieGrowl => SynthesizeZombieGrowl(rate),
                CombatSoundCue.ItemPickup => SynthesizeItemPickup(rate),
                CombatSoundCue.DodgeRoll => SynthesizeDodgeRoll(rate),
                _ => SynthesizePistolShot(rate)
            };
        }

        private static float[] SynthesizePistolShot(int sampleRate)
        {
            float duration = 0.14f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 1013904223u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Punchy pitch sweep (240 Hz -> 75 Hz)
                float freq = 240f - (165f * MathF.Pow(progress, 0.45f));
                float tone = MathF.Sin(2f * MathF.PI * freq * t);

                // Crisp noise burst in initial 0.04s
                float noise = NextPseudoNoise(ref seed) * MathF.Exp(-progress * 28f);

                // Mechanical click transient at 0.025s
                float click = MathF.Abs(t - 0.025f) < 0.005f ? MathF.Sin(2f * MathF.PI * 1800f * t) * 0.4f : 0f;

                float envelope = MathF.Exp(-progress * 16f);
                float sample = (tone * 0.65f + noise * 0.35f + click) * envelope;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float[] SynthesizeShotgunBlast(int sampleRate)
        {
            float duration = 0.32f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 2147483647u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Heavy low-end boom (140 Hz -> 42 Hz)
                float freq = 140f - (98f * MathF.Pow(progress, 0.35f));
                float subBass = MathF.Sin(2f * MathF.PI * freq * t);

                // Crunchy noise blast with wide debris decay
                float noise = NextPseudoNoise(ref seed) * MathF.Exp(-progress * 9f);

                // Pump action mechanical clack around 0.18s
                float pump = MathF.Abs(t - 0.18f) < 0.012f ? MathF.Sin(2f * MathF.PI * 1200f * t) * 0.45f : 0f;

                float envelope = MathF.Exp(-progress * 7.5f);
                float sample = (subBass * 0.55f + noise * 0.45f + pump) * envelope;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.7f);
            return buffer;
        }

        private static float[] SynthesizeSmgShot(int sampleRate)
        {
            float duration = 0.09f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 3405691582u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // High punch sweep (320 Hz -> 110 Hz)
                float freq = 320f - (210f * MathF.Pow(progress, 0.5f));
                float tone = MathF.Sin(2f * MathF.PI * freq * t);

                // Snappy noise transient
                float noise = NextPseudoNoise(ref seed) * MathF.Exp(-progress * 35f);

                // Metallic bolt click
                float bolt = t < 0.015f ? MathF.Sin(2f * MathF.PI * 2400f * t) * 0.3f : 0f;

                float envelope = MathF.Exp(-progress * 22f);
                float sample = (tone * 0.6f + noise * 0.4f + bolt) * envelope;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float[] SynthesizeWeaponReload(int sampleRate)
        {
            float duration = 0.28f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 543216789u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;

                // Mag latch transient at 0.03s
                float magDist = MathF.Abs(t - 0.03f);
                float magLatch = magDist < 0.02f
                    ? (MathF.Sin(2f * MathF.PI * 850f * t) + NextPseudoNoise(ref seed) * 0.5f) * (1f - (magDist / 0.02f))
                    : 0f;

                // Slide rack click-clack at 0.16s
                float rackDist = MathF.Abs(t - 0.16f);
                float slideRack = rackDist < 0.035f
                    ? (MathF.Sin(2f * MathF.PI * 1400f * t) + NextPseudoNoise(ref seed) * 0.6f) * (1f - (rackDist / 0.035f))
                    : 0f;

                float sample = (magLatch * 0.5f) + (slideRack * 0.6f);
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.45f);
            return buffer;
        }

        private static float[] SynthesizeExplosion(int sampleRate)
        {
            float duration = 0.55f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 987654321u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Deep sub-bass sweep (95 Hz -> 28 Hz)
                float freq = 95f - (67f * MathF.Pow(progress, 0.35f));
                float subBass = MathF.Sin(2f * MathF.PI * freq * t);

                // Heavy saturated noise tail
                float noise = NextPseudoNoise(ref seed);
                float noiseEnv = MathF.Exp(-progress * 4.5f);

                float sample = (subBass * 0.5f + noise * 0.5f) * noiseEnv;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.75f);
            return buffer;
        }

        private static float[] SynthesizeBossGroundSlam(int sampleRate)
        {
            float duration = 0.48f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 135792468u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Seismic impact sub-sweep (110 Hz -> 25 Hz)
                float freq = 110f - (85f * MathF.Pow(progress, 0.3f));
                float seismic = MathF.Sin(2f * MathF.PI * freq * t);
                float harmonic = MathF.Sin(4f * MathF.PI * freq * t) * 0.3f;

                // Shockwave gritty noise
                float noise = NextPseudoNoise(ref seed) * MathF.Exp(-progress * 6.5f) * 0.4f;

                float envelope = MathF.Exp(-progress * 4.0f);
                float sample = (seismic + harmonic + noise) * envelope;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.75f);
            return buffer;
        }

        private static float[] SynthesizeMedkitHeal(int sampleRate)
        {
            float duration = 0.30f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                // Ascending chime: C5 (523.25 Hz) for first half -> E5 (659.25 Hz) for second half
                float freq = t < 0.15f ? 523.25f : 659.25f;
                float noteProgress = t < 0.15f ? (t / 0.15f) : ((t - 0.15f) / 0.15f);

                float fundamental = MathF.Sin(2f * MathF.PI * freq * t);
                float overtone = MathF.Sin(4f * MathF.PI * freq * t) * 0.3f;
                float envelope = MathF.Exp(-noteProgress * 4.5f);

                float sample = (fundamental + overtone) * envelope * 0.6f;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.45f);
            return buffer;
        }

        private static float[] SynthesizeCraftAndUpgrade(int sampleRate)
        {
            float duration = 0.34f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 246813579u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;

                // Metallic anvil/wrench strike in first 0.05s
                float strike = t < 0.05f
                    ? (MathF.Sin(2f * MathF.PI * 1850f * t) * 0.5f + NextPseudoNoise(ref seed) * 0.5f) * (1f - (t / 0.05f))
                    : 0f;

                // Ascending bright triad: A4 (440) -> C#5 (554.37) -> E5 (659.25)
                float freq;
                float stepT;
                if (t < 0.12f)
                {
                    freq = 440f;
                    stepT = t / 0.12f;
                }
                else if (t < 0.22f)
                {
                    freq = 554.37f;
                    stepT = (t - 0.12f) / 0.10f;
                }
                else
                {
                    freq = 659.25f;
                    stepT = (t - 0.22f) / 0.12f;
                }

                float chime = MathF.Sin(2f * MathF.PI * freq * t) * MathF.Exp(-stepT * 3.5f) * 0.55f;
                float sample = strike + chime;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float[] SynthesizeExtractionVictory(int sampleRate)
        {
            float duration = 0.60f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;

                // Heroic 3-note ascending fanfare: C5 (523.25) -> E5 (659.25) -> G5 (783.99)
                float freq;
                float noteT;
                if (t < 0.18f)
                {
                    freq = 523.25f;
                    noteT = t / 0.18f;
                }
                else if (t < 0.36f)
                {
                    freq = 659.25f;
                    noteT = (t - 0.18f) / 0.18f;
                }
                else
                {
                    freq = 783.99f;
                    noteT = (t - 0.36f) / 0.24f;
                }

                float wave = MathF.Sin(2f * MathF.PI * freq * t) + MathF.Sin(4f * MathF.PI * freq * t) * 0.25f;
                float envelope = MathF.Exp(-noteT * 3.0f);

                float sample = wave * envelope * 0.6f;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float[] SynthesizePlayerDefeat(int sampleRate)
        {
            float duration = 0.55f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Dark descending minor/dissonant synth tone (220 Hz -> 98 Hz)
                float freq = 220f - (122f * MathF.Pow(progress, 0.45f));
                float dissonantFreq = freq * 1.4142f; // Tritone dissonance

                float wave1 = MathF.Sin(2f * MathF.PI * freq * t);
                float wave2 = MathF.Sin(2f * MathF.PI * dissonantFreq * t) * 0.35f;
                float envelope = MathF.Exp(-progress * 3.8f);

                float sample = (wave1 + wave2) * envelope * 0.65f;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float[] SynthesizeMeleePush(int sampleRate)
        {
            float duration = 0.22f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 314159265u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Heavy blunt impact sweep (140 Hz -> 45 Hz)
                float freq = 140f - (95f * MathF.Pow(progress, 0.4f));
                float impact = MathF.Sin(2f * MathF.PI * freq * t);

                // Punchy whoosh transient in first 0.08s
                float noise = NextPseudoNoise(ref seed) * MathF.Exp(-progress * 14f) * 0.45f;
                float envelope = MathF.Exp(-progress * 8.5f);

                float sample = (impact * 0.65f + noise) * envelope;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.6f);
            return buffer;
        }

        private static float[] SynthesizeZombieGrowl(int sampleRate)
        {
            float duration = 0.42f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 271828182u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Guttural low-pitch modulation (85 Hz -> 55 Hz with 12 Hz tremor)
                float tremor = 1f + (0.25f * MathF.Sin(2f * MathF.PI * 12f * t));
                float freq = (85f - (30f * progress)) * tremor;
                float sub = MathF.Sin(2f * MathF.PI * freq * t);
                float sub2 = MathF.Sin(2f * MathF.PI * (freq * 0.5f) * t) * 0.5f;

                // Raspy throat noise
                float noise = NextPseudoNoise(ref seed) * 0.4f;
                float envelope = MathF.Sin(MathF.PI * MathF.Pow(progress, 0.5f)) * MathF.Exp(-progress * 2.2f);

                float sample = (sub + sub2 + noise) * envelope * 0.7f;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float[] SynthesizeItemPickup(int sampleRate)
        {
            float duration = 0.18f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                // Bright two-tone chime: A5 (880 Hz) for first 0.08s -> E6 (1318.5 Hz)
                float freq = t < 0.08f ? 880f : 1318.5f;
                float stepT = t < 0.08f ? (t / 0.08f) : ((t - 0.08f) / 0.10f);

                float tone = MathF.Sin(2f * MathF.PI * freq * t);
                float harmonic = MathF.Sin(4f * MathF.PI * freq * t) * 0.25f;
                float envelope = MathF.Exp(-stepT * 6.5f);

                float sample = (tone + harmonic) * envelope * 0.6f;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.45f);
            return buffer;
        }

        private static float[] SynthesizeDodgeRoll(int sampleRate)
        {
            float duration = 0.26f;
            int totalSamples = (int)(duration * sampleRate);
            float[] buffer = new float[totalSamples];
            uint seed = 161803398u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;

                // Air swoosh (320 Hz -> 90 Hz pitch drop)
                float freq = 320f - (230f * MathF.Pow(progress, 0.5f));
                float swoosh = MathF.Sin(2f * MathF.PI * freq * t) * 0.4f;

                // Concrete friction noise sweep
                float noise = NextPseudoNoise(ref seed) * 0.55f;
                float envelope = MathF.Sin(MathF.PI * progress) * MathF.Exp(-progress * 2.5f);

                float sample = (swoosh + noise) * envelope * 0.7f;
                buffer[i] = Math.Clamp(sample, -1f, 1f);
            }

            EnsurePeakAmplitude(buffer, 0.5f);
            return buffer;
        }

        private static float NextPseudoNoise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 16) / 32768.0f) - 1.0f;
        }

        private static void EnsurePeakAmplitude(float[] buffer, float minPeak)
        {
            if (buffer == null || buffer.Length == 0) return;
            float max = 0.0001f;
            for (int i = 0; i < buffer.Length; i++)
            {
                float abs = MathF.Abs(buffer[i]);
                if (abs > max) max = abs;
            }

            if (max < minPeak)
            {
                float scale = minPeak / max;
                for (int i = 0; i < buffer.Length; i++)
                {
                    buffer[i] = Math.Clamp(buffer[i] * scale, -1f, 1f);
                }
            }
        }
    }
}
