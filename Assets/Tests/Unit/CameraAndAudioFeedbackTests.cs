using System;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Input;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class CameraAndAudioFeedbackTests
    {
        [Test]
        public void CameraRigLogic_DeadzoneAndSmoothFollow_HoldsInsideDeadzoneAndMovesSmoothlyOutside()
        {
            // Initial camera at (0, 0), deadzone = 0.25 (0.5 x 0.5 unit box)
            CameraRigLogic rig = new CameraRigLogic(Vector2D.Zero, pixelsPerUnit: 16f, deadzoneHalfExtent: 0.25f, followDampingSeconds: 0.10f);

            // 1. Move player within deadzone [ -0.25, +0.25 ]
            Vector2D insideDeadzone = new Vector2D(0.18f, -0.20f);
            Vector2D posAfterStep = rig.Step(insideDeadzone, aimDirection: Vector2D.Zero, aimLookaheadFactor: 0f, deltaTime: 0.05f);

            // Anchor remains at (0, 0)
            Assert.That(rig.CurrentAnchorPosition.X, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(rig.CurrentAnchorPosition.Y, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(posAfterStep.X, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(posAfterStep.Y, Is.EqualTo(0f).Within(0.0001f));

            // 2. Move player far outside deadzone (e.g. 5.0, 3.0)
            Vector2D outsideDeadzone = new Vector2D(5.0f, 3.0f);
            rig.Step(outsideDeadzone, aimDirection: Vector2D.Zero, aimLookaheadFactor: 0f, deltaTime: 0.05f);

            // Anchor moves smoothly toward target
            Assert.That(rig.CurrentAnchorPosition.X, Is.GreaterThan(0.5f));
            Assert.That(rig.CurrentAnchorPosition.Y, Is.GreaterThan(0.3f));
        }

        [Test]
        public void CameraRigLogic_AimLookaheadAndPixelSnapping_AppliesLookaheadAndSnapsTo16PpuGrid()
        {
            CameraRigLogic rig = new CameraRigLogic(Vector2D.Zero, pixelsPerUnit: 16f, deadzoneHalfExtent: 0.25f, followDampingSeconds: 0.10f, maxAimLookahead: 2.5f);

            // Step with full aim lookahead along (1, 0)
            Vector2D aimRight = new Vector2D(1f, 0f);
            Vector2D snapped = rig.Step(Vector2D.Zero, aimRight, aimLookaheadFactor: 1.0f, deltaTime: 0.02f);

            // Coordinates must be exact multiples of 1/16 = 0.0625f
            float stepUnit = 1f / 16f;
            float remainderX = MathF.Abs(snapped.X % stepUnit);
            float snappedCheckX = MathF.Min(remainderX, stepUnit - remainderX);
            Assert.That(snappedCheckX, Is.EqualTo(0f).Within(0.0005f));

            // Lookahead applied: snapped.X should be positive
            Assert.That(snapped.X, Is.GreaterThan(0f));
        }

        [Test]
        public void CameraRigLogic_WeaponAndHeavyImpactShake_MatchesGddTimersAndIntensities()
        {
            CameraRigLogic rig = new CameraRigLogic(Vector2D.Zero);

            // Pistol shake
            rig.TriggerWeaponFireShake(AmmoType.Handgun, FireMode.Semi);
            Assert.That(rig.ActiveShakeDurationOrTimer(), Is.EqualTo(CameraRigLogic.PistolShakeDuration).Within(0.001f));
            Assert.That(rig.ActiveShakeIntensity, Is.EqualTo(CameraRigLogic.PistolShakeIntensity).Within(0.001f));

            // Shotgun shake overrides smaller shake
            rig.TriggerWeaponFireShake(AmmoType.ShotgunShell, FireMode.PelletSpread);
            Assert.That(rig.ActiveShakeTimer, Is.EqualTo(CameraRigLogic.ShotgunShakeDuration).Within(0.001f));
            Assert.That(rig.ActiveShakeIntensity, Is.EqualTo(CameraRigLogic.ShotgunShakeIntensity).Within(0.001f));

            // Heavy impact shake (Ground slam or explosion) escalates intensity to 0.50f
            rig.TriggerHeavyImpactShake();
            Assert.That(rig.ActiveShakeTimer, Is.EqualTo(CameraRigLogic.HeavyImpactShakeDuration).Within(0.001f));
            Assert.That(rig.ActiveShakeIntensity, Is.EqualTo(CameraRigLogic.HeavyImpactShakeIntensity).Within(0.001f));

            // Stepping decays timer
            rig.Step(Vector2D.Zero, Vector2D.Zero, 0f, 0.10f);
            Assert.That(rig.ActiveShakeTimer, Is.LessThan(CameraRigLogic.HeavyImpactShakeDuration));

            // Clear shake zeroes everything
            rig.ClearShake();
            Assert.That(rig.ActiveShakeTimer, Is.EqualTo(0f));
            Assert.That(rig.ActiveShakeIntensity, Is.EqualTo(0f));
            Assert.That(rig.CurrentShakeOffset.X, Is.EqualTo(0f));
            Assert.That(rig.CurrentShakeOffset.Y, Is.EqualTo(0f));
        }

        [Test]
        public void CameraRigLogic_DisableShakeOrMultiplier_SuppressesOrScalesShakeIntensity()
        {
            CameraRigLogic rig = new CameraRigLogic(Vector2D.Zero);

            // Scale shake with multiplier = 1.5
            rig.ShakeIntensityMultiplier = 1.5f;
            rig.TriggerWeaponFireShake(AmmoType.ShotgunShell, FireMode.PelletSpread);
            Assert.That(rig.ActiveShakeIntensity, Is.EqualTo(CameraRigLogic.ShotgunShakeIntensity * 1.5f).Within(0.001f));

            // Disable shake completely
            rig.ClearShake();
            rig.IsShakeEnabled = false;
            rig.TriggerHeavyImpactShake();
            Assert.That(rig.ActiveShakeIntensity, Is.EqualTo(0f));
            Assert.That(rig.ActiveShakeTimer, Is.EqualTo(0f));
        }

        [Test]
        public void ProceduralSfxSynthesizer_SynthesizesValidNormalizedWaveforms_ForAllFourteenCombatCues()
        {
            Array cues = Enum.GetValues(typeof(CombatSoundCue));
            Assert.That(cues.Length, Is.EqualTo(14));

            foreach (CombatSoundCue cue in cues)
            {
                float[] buffer = ProceduralSfxSynthesizer.SynthesizePcmSamples(cue, 22050);
                Assert.That(buffer, Is.Not.Null, $"Buffer for {cue} should not be null.");
                Assert.That(buffer.Length, Is.GreaterThan(1000), $"Buffer for {cue} should have audio data.");

                float maxPeak = 0f;
                for (int i = 0; i < buffer.Length; i++)
                {
                    float sample = buffer[i];
                    Assert.That(sample, Is.InRange(-1.0f, 1.0f), $"Sample at index {i} for {cue} was out of [-1, 1] range: {sample}");
                    float abs = MathF.Abs(sample);
                    if (abs > maxPeak) maxPeak = abs;
                }

                Assert.That(maxPeak, Is.GreaterThanOrEqualTo(0.25f), $"Peak amplitude for {cue} was too low: {maxPeak}");
            }
        }

        [Test]
        public void ProceduralSfxSynthesizer_ResolveWeaponFireCue_MapsPistolShotgunAndSmgCorrectly()
        {
            Assert.That(ProceduralSfxSynthesizer.ResolveWeaponFireCue(AmmoType.Handgun, FireMode.Semi), Is.EqualTo(CombatSoundCue.PistolShot));
            Assert.That(ProceduralSfxSynthesizer.ResolveWeaponFireCue(AmmoType.ShotgunShell, FireMode.PelletSpread), Is.EqualTo(CombatSoundCue.ShotgunBlast));
            Assert.That(ProceduralSfxSynthesizer.ResolveWeaponFireCue(AmmoType.SmgRound, FireMode.Auto), Is.EqualTo(CombatSoundCue.SmgShot));
        }
    }

    internal static class CameraRigTestExtensions
    {
        public static float ActiveShakeDurationOrTimer(this CameraRigLogic rig) => rig.ActiveShakeTimer;
    }
}
