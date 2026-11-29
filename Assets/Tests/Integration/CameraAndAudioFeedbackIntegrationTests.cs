using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;
using GameZombie.Presentation;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class CameraAndAudioFeedbackIntegrationTests
    {
        private const string CombatPrototypeScenePath = "Assets/Scenes/CombatPrototype.unity";
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        private sealed class FixedStepAiClock : IAiClock
        {
            public FixedStepAiClock(float deltaTime)
            {
                DeltaTime = deltaTime;
            }

            public float Now { get; set; }
            public float DeltaTime { get; }
        }

        [SetUp]
        public void SetUp()
        {
            ClearSingletonBootstrap();
            Physics2D.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
            ClearSingletonBootstrap();
            Physics2D.SyncTransforms();
        }

        [Test]
        public void ProceduralAudioPresenter_SynthesizesAllTenClips_AndPlaysMatchingCuesOnCombatEvents()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();

            GameObject audioObj = CreateGameObject("Test_Audio");
            AudioSource audioSource = audioObj.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            ProceduralAudioPresenter audioPresenter = audioObj.AddComponent<ProceduralAudioPresenter>();
            audioPresenter.Initialize(bootstrap);

            // 1. All 10 clips synthesized in memory
            Assert.That(audioPresenter.SynthesizedClipCount, Is.EqualTo(10));
            Array cues = Enum.GetValues(typeof(CombatSoundCue));
            foreach (CombatSoundCue cue in cues)
            {
                AudioClip clip = audioPresenter.GetClip(cue);
                Assert.That(clip, Is.Not.Null, $"Clip for {cue} should be non-null.");
                Assert.That(clip.samples, Is.GreaterThan(1000), $"Clip for {cue} should contain valid PCM samples.");
                Assert.That(clip.frequency, Is.EqualTo(22050), $"Clip for {cue} should match sample rate 22050.");
            }

            // 2. WeaponFiredEvent (Shotgun) triggers ShotgunBlast cue
            bootstrap.EventBus.Publish(new WeaponFiredEvent(
                new EntityId("entity.player"),
                new WeaponId("weapon.shotgun_12g"),
                AmmoType.ShotgunShell,
                FireMode.PelletSpread,
                remainingMagazineAmmo: 4,
                remainingReserveAmmo: 20));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.ShotgunBlast));

            // 3. PropExplodedEvent triggers Explosion cue
            bootstrap.EventBus.Publish(new PropExplodedEvent(
                new EntityId("prop.barrel.01"),
                Vector2D.Zero,
                3.5f,
                damage: 50,
                affectedTargetCount: 1));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.Explosion));

            // 4. MedkitUsedEvent triggers MedkitHeal cue
            bootstrap.EventBus.Publish(new MedkitUsedEvent(new EntityId("entity.player"), 35, 100, 1));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.MedkitHeal));

            // 5. WeaponAttachmentInstalledEvent triggers CraftAndUpgrade cue
            bootstrap.EventBus.Publish(new WeaponAttachmentInstalledEvent(
                new EntityId("entity.player"),
                new WeaponId("weapon.pistol.service"),
                WeaponAttachmentType.Suppressor,
                newTier: 1,
                upgradedWeapon: null));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.CraftAndUpgrade));

            // 6. GameSessionEndedEvent with Victory triggers ExtractionVictory
            bootstrap.EventBus.Publish(new GameSessionEndedEvent(GameSessionOutcome.Victory, "VICTORY", "EXTRACTION COMPLETE"));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.ExtractionVictory));

            // 7. GameSessionEndedEvent with Defeat triggers PlayerDefeat
            bootstrap.EventBus.Publish(new GameSessionEndedEvent(GameSessionOutcome.Defeat, "YOU DIED", "OUTPOST OVERRUN"));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.PlayerDefeat));
        }

        [Test]
        public void CameraFeedbackPresenter_SmoothlyFollowsPlayerOutsideDeadzone_AndSnapsTo16PpuGrid()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();

            PlayerPresenter playerPresenter = CreatePlayerPresenter(Vector3.zero);

            GameObject camObj = CreateGameObject("Test_Camera");
            camObj.transform.position = new Vector3(0f, 0f, -10f);
            CameraFeedbackPresenter camPresenter = camObj.AddComponent<CameraFeedbackPresenter>();
            camPresenter.Initialize(bootstrap, playerPresenter);

            // Move player within deadzone (0.15f, -0.10f) -> camera anchor does not move
            playerPresenter.transform.position = new Vector3(0.15f, -0.10f, 0f);
            Vector3 camPos = camPresenter.StepCamera(0.05f, aimLookaheadFactor: 0f);
            Assert.That(camPos.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(camPos.y, Is.EqualTo(0f).Within(0.0001f));

            // Move player far outside deadzone (4.33f, -2.77f) -> camera follows smoothly
            playerPresenter.transform.position = new Vector3(4.33f, -2.77f, 0f);
            for (int i = 0; i < 5; i++)
            {
                camPos = camPresenter.StepCamera(0.05f, aimLookaheadFactor: 0f);
            }

            Assert.That(camPos.x, Is.GreaterThan(0.5f));
            Assert.That(camPos.y, Is.LessThan(-0.3f));

            // Verify 16 PPU pixel grid snapping (multiples of 1/16 = 0.0625f)
            float stepUnit = 1f / 16f;
            float remX = MathF.Abs(camPos.x % stepUnit);
            float distToGridX = MathF.Min(remX, stepUnit - remX);
            Assert.That(distToGridX, Is.EqualTo(0f).Within(0.0001f), $"Camera X ({camPos.x}) was not snapped to 16 PPU grid.");

            float remY = MathF.Abs(camPos.y % stepUnit);
            float distToGridY = MathF.Min(remY, stepUnit - remY);
            Assert.That(distToGridY, Is.EqualTo(0f).Within(0.0001f), $"Camera Y ({camPos.y}) was not snapped to 16 PPU grid.");
        }

        [Test]
        public void CameraFeedbackPresenter_TriggersGddScreenShakeOnShotgunExplosionAndBossGroundSlam_AndRespectsDisableToggle()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();

            PlayerPresenter playerPresenter = CreatePlayerPresenter(Vector3.zero);
            playerPresenter.InitializeCombatLoadout(bootstrap);

            GameObject audioObj = CreateGameObject("Test_Audio");
            audioObj.AddComponent<AudioSource>();
            ProceduralAudioPresenter audioPresenter = audioObj.AddComponent<ProceduralAudioPresenter>();
            audioPresenter.Initialize(bootstrap);

            GameObject camObj = CreateGameObject("Test_Camera");
            camObj.transform.position = new Vector3(0f, 0f, -10f);
            CameraFeedbackPresenter camPresenter = camObj.AddComponent<CameraFeedbackPresenter>();
            camPresenter.Initialize(bootstrap, playerPresenter);

            GameObject bossObj = CreateGameObject("Test_Boss");
            bossObj.transform.position = new Vector3(2f, 0f, 0f);
            bossObj.AddComponent<Rigidbody2D>();
            BossPresenter bossPresenter = bossObj.AddComponent<BossPresenter>();
            InvokePrivateMethodIfExists(bossPresenter, "Awake");
            bossPresenter.Initialize(bootstrap);
            bossPresenter.SetFeedbackPresenters(camPresenter, audioPresenter);

            // 1. Equip and fire Shotgun -> 0.15f intensity
            Assert.That(playerPresenter.SwitchWeaponSlot(2), Is.True, "Player must switch to Slot 2 (Shotgun).");
            FireResult shotgunFire = playerPresenter.TryFireWeapon();
            Assert.That(shotgunFire.Success, Is.True, "Shotgun fire should succeed.");
            Assert.That(camPresenter.RigLogic.ActiveShakeIntensity, Is.EqualTo(0.15f).Within(0.001f));

            // 2. Prop explosion -> escalates to 0.50f intensity
            bootstrap.EventBus.Publish(new PropExplodedEvent(
                new EntityId("prop.barrel.01"),
                Vector2D.Zero,
                3.5f,
                damage: 50,
                affectedTargetCount: 1));
            Assert.That(camPresenter.RigLogic.ActiveShakeIntensity, Is.EqualTo(0.50f).Within(0.001f));

            // 3. Clear shake, then drive BossPresenter through a GroundSlam execution
            camPresenter.RigLogic.ClearShake();
            Assert.That(camPresenter.RigLogic.ActiveShakeIntensity, Is.EqualTo(0f));

            FixedStepAiClock fixedClock = new FixedStepAiClock(0.25f);
            SetPrivateField(bossPresenter.Brain, "_clock", fixedClock);
            bossPresenter.ForceStartTelegraph(BossAttackType.GroundSlam);
            Assert.That(bossPresenter.IsTelegraphing, Is.True);

            Vector2 playerPos2D = new Vector2(playerPresenter.transform.position.x, playerPresenter.transform.position.y);
            for (int i = 0; i < 10 && bossPresenter.IsTelegraphing; i++)
            {
                fixedClock.Now += fixedClock.DeltaTime;
                bossPresenter.TickBrain(playerPos2D);
            }

            Assert.That(bossPresenter.IsTelegraphing, Is.False, "Boss GroundSlam telegraph should complete.");
            Assert.That(camPresenter.RigLogic.ActiveShakeIntensity, Is.EqualTo(0.50f).Within(0.001f));
            Assert.That(audioPresenter.LastPlayedCue, Is.EqualTo(CombatSoundCue.BossGroundSlam));

            // 4. Disable shake toggle -> suppresses shake completely
            camPresenter.RigLogic.ClearShake();
            camPresenter.IsShakeEnabled = false;
            bootstrap.EventBus.Publish(new PropExplodedEvent(
                new EntityId("prop.barrel.02"),
                Vector2D.Zero,
                3.5f,
                damage: 50,
                affectedTargetCount: 1));
            Assert.That(camPresenter.RigLogic.ActiveShakeIntensity, Is.EqualTo(0f));
        }

        [Test]
        public void CombatPrototypeScene_ContainsCameraFeedbackAndProceduralAudioPresenters()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            GameObject mainCamObj = GameObject.Find("Main Camera") ?? GameObject.FindWithTag("MainCamera");
            Assert.That(mainCamObj, Is.Not.Null, "Main Camera must exist in CombatPrototype scene.");
            CameraFeedbackPresenter camPresenter = mainCamObj.GetComponent<CameraFeedbackPresenter>();
            Assert.That(camPresenter, Is.Not.Null, "Main Camera in CombatPrototype scene must have CameraFeedbackPresenter attached.");

            GameBootstrap bootstrap = UnityEngine.Object.FindAnyObjectByType<GameBootstrap>();
            Assert.That(bootstrap, Is.Not.Null, "GameBootstrap must exist in CombatPrototype scene.");
            ProceduralAudioPresenter audioPresenter = bootstrap.GetComponent<ProceduralAudioPresenter>();
            Assert.That(audioPresenter, Is.Not.Null, "GameBootstrap in CombatPrototype scene must have ProceduralAudioPresenter attached.");

            AudioSource audioSource = bootstrap.GetComponent<AudioSource>();
            Assert.That(audioSource, Is.Not.Null, "GameBootstrap in CombatPrototype scene must have AudioSource attached.");
        }

        private GameObject CreateGameObject(string name)
        {
            GameObject go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private PlayerPresenter CreatePlayerPresenter(Vector3 position)
        {
            GameObject playerObj = CreateGameObject("Test_Player");
            playerObj.transform.position = position;
            BoxCollider2D collider = playerObj.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.8f, 0.8f);
            collider.isTrigger = false;

            PlayerPresenter player = playerObj.AddComponent<PlayerPresenter>();
            InvokePrivateMethodIfExists(player, "Awake");
            return player;
        }

        private GameBootstrap CreateInitializedBootstrap()
        {
            GameObject bootstrapObj = CreateGameObject("Test_Bootstrap");
            GameBootstrap bootstrap = bootstrapObj.AddComponent<GameBootstrap>();
            SetSingletonBootstrap(bootstrap);
            InvokePrivateMethod(bootstrap, "InitializeServices");
            return bootstrap;
        }

        private static void ClearSingletonBootstrap()
        {
            if (GameBootstrap.Instance != null)
            {
                GameBootstrap.Instance.EventBus?.Clear();
                SetSingletonBootstrap(null);
            }
        }

        private static void SetSingletonBootstrap(GameBootstrap instance)
        {
            PropertyInfo prop = typeof(GameBootstrap).GetProperty(
                "Instance",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setter = prop?.GetSetMethod(true);
            setter?.Invoke(null, new object[] { instance });
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(field, Is.Not.Null, $"Expected field '{fieldName}' on '{target.GetType().Name}'.");
            field.SetValue(target, value);
        }

        private static void InvokePrivateMethod(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, $"Expected method '{methodName}' on '{target.GetType().Name}'.");
            method.Invoke(target, args);
        }

        private static void InvokePrivateMethodIfExists(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            method?.Invoke(target, args);
        }
    }
}
