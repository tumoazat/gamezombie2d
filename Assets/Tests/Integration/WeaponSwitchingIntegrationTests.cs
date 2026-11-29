using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Presentation;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class WeaponSwitchingIntegrationTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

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
        public void PlayerPresenter_SwitchesBetweenPistolShotgunAndSmg_PreservingSeparateAmmoPoolsAndCancellingReload()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);
            player.InitializeCombatLoadout(bootstrap);

            // 1. Verify Slot 1 defaults to Service Pistol (12 / 060 handgun ammo)
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(1));
            Assert.That(player.EquippedWeapon, Is.Not.Null);
            Assert.That(player.EquippedWeapon.Id, Is.EqualTo(WeaponArsenal.ServicePistolId));
            Assert.That(bootstrap.CombatService.GetMagazineAmmo(player.EntityId, WeaponArsenal.ServicePistolId), Is.EqualTo(12));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, WeaponArsenal.ServicePistolId), Is.EqualTo(60));

            // Fire once -> Pistol magazine becomes 11 / 060
            FireResult fireResult = player.TryFireWeapon();
            Assert.That(fireResult.Success, Is.True);
            Assert.That(bootstrap.CombatService.GetMagazineAmmo(player.EntityId, WeaponArsenal.ServicePistolId), Is.EqualTo(11));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, WeaponArsenal.ServicePistolId), Is.EqualTo(60));

            // 2. Switch to Slot 2 (Tactical Shotgun) -> verify 6 / 024 shells
            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(2));
            Assert.That(player.EquippedWeapon.Id.Value, Is.EqualTo("weapon.shotgun.tactical"));
            Assert.That(bootstrap.CombatService.GetMagazineAmmo(player.EntityId, WeaponArsenal.TacticalShotgunId), Is.EqualTo(6));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, WeaponArsenal.TacticalShotgunId), Is.EqualTo(24));

            // 3. Switch to Slot 3 (Compact SMG) -> verify 30 / 120 SMG ammo
            Assert.That(player.SwitchWeaponSlot(3), Is.True);
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(3));
            Assert.That(player.EquippedWeapon.Id.Value, Is.EqualTo("weapon.smg.compact"));
            Assert.That(bootstrap.CombatService.GetMagazineAmmo(player.EntityId, WeaponArsenal.CompactSmgId), Is.EqualTo(30));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, WeaponArsenal.CompactSmgId), Is.EqualTo(120));

            // 4. Switch back to Slot 1 -> verify Pistol preserved 11 / 060 ammo pool
            Assert.That(player.SwitchWeaponSlot(1), Is.True);
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(1));
            Assert.That(player.EquippedWeapon.Id.Value, Is.EqualTo("weapon.pistol.service"));
            Assert.That(bootstrap.CombatService.GetMagazineAmmo(player.EntityId, WeaponArsenal.ServicePistolId), Is.EqualTo(11));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, WeaponArsenal.ServicePistolId), Is.EqualTo(60));

            // 5. Start Pistol reload, verify IsReloading == true, then switch to Slot 2 and verify reload is cancelled
            ReloadResult reloadResult = bootstrap.CombatService.TryReload(new ReloadCommand(player.EntityId, player.EquippedWeapon));
            Assert.That(reloadResult.Success, Is.True);
            Assert.That(bootstrap.CombatService.IsReloading(player.EntityId, WeaponArsenal.ServicePistolId), Is.True);

            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            Assert.That(player.EquippedWeapon.Id.Value, Is.EqualTo("weapon.shotgun.tactical"));
            Assert.That(bootstrap.CombatService.IsReloading(player.EntityId, WeaponArsenal.ServicePistolId), Is.False,
                "Switching weapon slot must cancel an in-progress reload on the previous weapon.");
        }

        [Test]
        public void TacticalShotgun_Fires5PelletSpread_HitsMultipleTargetsAndIgnoresTriggerColliders()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);
            player.InitializeCombatLoadout(bootstrap);

            // Place a trigger collider (simulating Prop_Ammo_Canister) directly in front of the muzzle ray origin (0, 0.4)
            GameObject triggerCanisterGo = CreateGameObject("Prop_Ammo_Canister");
            triggerCanisterGo.transform.position = new Vector3(1.5f, 0.4f, 0f);
            BoxCollider2D triggerCollider = triggerCanisterGo.AddComponent<BoxCollider2D>();
            triggerCollider.size = new Vector2(1.2f, 1.2f);
            triggerCollider.isTrigger = true;

            // Place 2 destructible prop targets inside the 14-degree 5-pellet fan cone at x = 4.0m
            DestructibleProp lowerTarget = CreateDestructibleTarget(
                "Target_Crate_Lower",
                new Vector3(4f, 0.2f, 0f),
                new Vector2(0.4f, 0.4f),
                maxHealth: 100,
                bootstrap);

            DestructibleProp upperTarget = CreateDestructibleTarget(
                "Target_Crate_Upper",
                new Vector3(4f, 0.7f, 0f),
                new Vector2(0.4f, 0.4f),
                maxHealth: 100,
                bootstrap);

            Physics2D.SyncTransforms();

            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            Assert.That(player.EquippedWeapon.Id, Is.EqualTo(WeaponArsenal.TacticalShotgunId));
            Assert.That(player.EquippedWeapon.FireMode, Is.EqualTo(FireMode.PelletSpread));
            Assert.That(player.EquippedWeapon.PelletsPerShot, Is.EqualTo(5));

            FireResult result = player.TryFireWeapon();

            Assert.That(result.Success, Is.True);
            Assert.That(result.RemainingMagazineAmmo, Is.EqualTo(5));
            Assert.That(bootstrap.CombatService.GetMagazineAmmo(player.EntityId, WeaponArsenal.TacticalShotgunId), Is.EqualTo(5));
            Assert.That(result.HitResolutions.Count, Is.GreaterThanOrEqualTo(2),
                "Shotgun 5-pellet spread should resolve hits across multiple rays.");

            int lowerHealth = bootstrap.HealthService.Read(lowerTarget.EntityId).CurrentHealth;
            int upperHealth = bootstrap.HealthService.Read(upperTarget.EntityId).CurrentHealth;

            Assert.That(lowerHealth, Is.LessThan(100),
                "Lower target inside shotgun spread cone must take pellet damage through trigger collider.");
            Assert.That(upperHealth, Is.LessThan(100),
                "Upper target inside shotgun spread cone must take pellet damage through trigger collider.");
        }

        [Test]
        public void HudPresenter_UpdatesWeaponIconAmmoTextAndQuickSlotHighlight_OnWeaponSwitch()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);
            player.InitializeCombatLoadout(bootstrap);

            GameObject hudGo = CreateGameObject("HUD_TestCanvas");
            HudPresenter hud = hudGo.AddComponent<HudPresenter>();
            hud.SetPlayerPresenter(player);

            Image healthFill = CreateUiImage("Health_Bar_Fill", hudGo.transform);
            Text healthText = CreateUiText("Health_Text", hudGo.transform);
            Text ammoText = CreateUiText("Ammo_Text", hudGo.transform);
            Image weaponIcon = CreateUiImage("Weapon_Icon", hudGo.transform);
            Image reloadIcon = CreateUiImage("Reload_Icon", hudGo.transform);
            Image dodgeIcon = CreateUiImage("Dodge_Icon", hudGo.transform);
            Image crosshair = CreateUiImage("HUD_Crosshair", hudGo.transform);

            Image quickSlot1 = CreateUiImage("QuickSlot_1", hudGo.transform);
            Image quickSlot2 = CreateUiImage("QuickSlot_2", hudGo.transform);
            Image quickSlot3 = CreateUiImage("QuickSlot_3", hudGo.transform);

            Sprite pistolSprite = CreateDummySprite("Sprite_Pistol");
            Sprite shotgunSprite = CreateDummySprite("Sprite_Shotgun");
            Sprite smgSprite = CreateDummySprite("Sprite_Smg");
            Sprite crosshairDefault = CreateDummySprite("Sprite_Crosshair_Default");

            hud.ConfigureBindings(
                healthFill,
                healthText,
                ammoText,
                weaponIcon,
                reloadIcon,
                dodgeIcon,
                crosshair,
                crosshairDefault,
                crosshairDefault,
                crosshairDefault);

            hud.ConfigureQuickSlots(
                quickSlot1,
                quickSlot2,
                quickSlot3,
                pistolSprite,
                shotgunSprite,
                smgSprite);

            // Slot 1: Service Pistol (12 / 060)
            hud.RefreshNow();
            Assert.That(weaponIcon.sprite, Is.EqualTo(pistolSprite));
            Assert.That(ammoText.text, Is.EqualTo("12 / 060"));
            Assert.That(quickSlot1.rectTransform.localScale.x, Is.GreaterThan(1.05f));
            Assert.That(quickSlot2.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.01f));
            Assert.That(quickSlot3.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.01f));

            // Slot 2: Tactical Shotgun (06 / 024)
            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            hud.RefreshNow();
            Assert.That(weaponIcon.sprite, Is.EqualTo(shotgunSprite));
            Assert.That(ammoText.text, Is.EqualTo("06 / 024"));
            Assert.That(quickSlot1.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.01f));
            Assert.That(quickSlot2.rectTransform.localScale.x, Is.GreaterThan(1.05f));
            Assert.That(quickSlot3.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.01f));

            // Slot 3: Compact SMG (30 / 120)
            Assert.That(player.SwitchWeaponSlot(3), Is.True);
            hud.RefreshNow();
            Assert.That(weaponIcon.sprite, Is.EqualTo(smgSprite));
            Assert.That(ammoText.text, Is.EqualTo("30 / 120"));
            Assert.That(quickSlot1.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.01f));
            Assert.That(quickSlot2.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.01f));
            Assert.That(quickSlot3.rectTransform.localScale.x, Is.GreaterThan(1.05f));
        }

        [Test]
        public void CombatPrototypeScene_HudCanvasHasQuickSlotsAndWeaponSpritesConfigured()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/CombatPrototype.unity", OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, "CombatPrototype scene must be valid.");

            GameObject hudCanvasObj = GameObject.Find("HUD_Canvas");
            Assert.That(hudCanvasObj, Is.Not.Null, "HUD_Canvas must exist in CombatPrototype scene.");

            HudPresenter hudPresenter = hudCanvasObj.GetComponent<HudPresenter>();
            Assert.That(hudPresenter, Is.Not.Null, "HudPresenter must be attached to HUD_Canvas.");

            Transform[] descendants = hudCanvasObj.GetComponentsInChildren<Transform>(true);
            string[] quickSlotNames = { "QuickSlot_1", "QuickSlot_2", "QuickSlot_3" };

            foreach (string slotName in quickSlotNames)
            {
                Transform slotTransform = descendants.FirstOrDefault(t => t.name == slotName);
                Assert.That(slotTransform, Is.Not.Null, $"HUD_Canvas must contain '{slotName}'.");

                Image slotFrameImage = slotTransform.GetComponent<Image>();
                Assert.That(slotFrameImage, Is.Not.Null, $"'{slotName}' must have an Image component.");
                Assert.That(slotFrameImage.sprite, Is.Not.Null, $"'{slotName}' frame Image must have a sprite assigned.");

                Image[] childImages = slotTransform.GetComponentsInChildren<Image>(true)
                    .Where(img => img.transform != slotTransform)
                    .ToArray();
                Assert.That(childImages.Length, Is.GreaterThanOrEqualTo(1),
                    $"'{slotName}' must contain a child weapon icon Image.");
                Assert.That(childImages[0].sprite, Is.Not.Null,
                    $"'{slotName}' child weapon icon Image must have a weapon sprite assigned.");
            }
        }

        private GameBootstrap CreateInitializedBootstrap()
        {
            GameObject bootstrapGo = CreateGameObject("TestGameBootstrap");
            GameBootstrap bootstrap = bootstrapGo.AddComponent<GameBootstrap>();

            SetBootstrapInstance(bootstrap);
            InvokePrivateMethod(bootstrap, "InitializeServices");
            return bootstrap;
        }

        private PlayerPresenter CreatePlayerPresenter(Vector3 position)
        {
            GameObject playerGo = CreateGameObject("TestPlayer");
            playerGo.transform.position = position;
            BoxCollider2D collider = playerGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.8f, 0.8f);
            collider.isTrigger = false;

            PlayerPresenter player = playerGo.AddComponent<PlayerPresenter>();
            InvokePrivateMethod(player, "Awake");
            return player;
        }

        private DestructibleProp CreateDestructibleTarget(
            string name,
            Vector3 position,
            Vector2 colliderSize,
            int maxHealth,
            GameBootstrap bootstrap)
        {
            GameObject targetGo = CreateGameObject(name);
            targetGo.transform.position = position;
            BoxCollider2D collider = targetGo.AddComponent<BoxCollider2D>();
            collider.size = colliderSize;
            collider.isTrigger = false;

            DestructibleProp prop = targetGo.AddComponent<DestructibleProp>();
            prop.Configure(maxHealth: maxHealth, isExplosive: false);
            prop.SetDestructionPresentation(null, destroyOnDeath: false);
            prop.Bind(bootstrap.HealthService, bootstrap.EventBus);
            return prop;
        }

        private GameObject CreateGameObject(string name)
        {
            GameObject go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private Image CreateUiImage(string name, Transform parent)
        {
            GameObject go = CreateGameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Image>();
        }

        private Text CreateUiText(string name, Transform parent)
        {
            GameObject go = CreateGameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Text>();
        }

        private Sprite CreateDummySprite(string name)
        {
            Texture2D tex = new Texture2D(16, 16);
            tex.name = name + "_Tex";
            _createdObjects.Add(tex);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            sprite.name = name;
            _createdObjects.Add(sprite);
            return sprite;
        }

        private static void ClearSingletonBootstrap()
        {
            if (GameBootstrap.Instance != null)
            {
                GameBootstrap.Instance.EventBus?.Clear();
                SetBootstrapInstance(null);
            }
        }

        private static void SetBootstrapInstance(GameBootstrap instance)
        {
            PropertyInfo prop = typeof(GameBootstrap).GetProperty(
                "Instance",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setter = prop?.GetSetMethod(true);
            setter?.Invoke(null, new object[] { instance });
        }

        private static void InvokePrivateMethod(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, $"Expected method '{methodName}' on '{target.GetType().Name}'.");
            method.Invoke(target, args);
        }
    }
}
