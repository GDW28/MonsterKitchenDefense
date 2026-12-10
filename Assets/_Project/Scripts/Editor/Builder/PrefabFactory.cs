using MonsterKitchen.Player;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MonsterKitchen.EditorTools
{
    /// <summary>네트워크로 생성되는 프리팹(플레이어 등)을 만든다.</summary>
    public static class PrefabFactory
    {
        public const string PlayerPrefabPath = BuilderUtil.PrefabFolder + "/Player.prefab";

        public static GameObject BuildPlayer()
        {
            var root = new GameObject("Player");
            root.layer = LayerMask.NameToLayer(Layers.Player);

            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var collider = root.AddComponent<CircleCollider2D>();
            collider.radius = 0.26f;
            collider.offset = new Vector2(0f, 0.18f);

            root.AddComponent<NetworkObject>();
            var transformSync = root.AddComponent<NetworkTransform>();
            transformSync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            transformSync.SyncPositionZ = false;
            transformSync.SyncRotAngleX = false;
            transformSync.SyncRotAngleY = false;
            transformSync.SyncRotAngleZ = false;
            transformSync.SyncScaleX = transformSync.SyncScaleY = transformSync.SyncScaleZ = false;
            transformSync.UseHalfFloatPrecision = false;
            transformSync.Interpolate = true;
            root.AddComponent<NetworkRigidbody2D>();

            root.AddComponent<PlayerInputReader>();
            var controller = root.AddComponent<PlayerController>();
            var travel = root.AddComponent<PlayerTravel>();
            root.AddComponent<MonsterKitchen.Defense.PlayerSkills>();
            root.AddComponent<MonsterKitchen.Debugging.TestSyncState>();

            root.AddComponent<SortingGroup>();
            var visualRoot = BuilderUtil.Create("Visual", root.transform);
            BuilderUtil.SpriteChild(visualRoot.transform, "Shadow", BuilderUtil.Sprite("Characters", "shadow"),
                new Vector3(0f, 0.02f, 0f), "Default", -10).transform.localScale = new Vector3(0.75f, 0.75f, 1f);

            var bodyRoot = BuilderUtil.Create("BodyRoot", visualRoot.transform);
            var bodySprite = BuilderUtil.SpriteChild(bodyRoot.transform, "Body", BuilderUtil.Sprite("Characters", "chef_blue"), Vector3.zero);

            var label = new GameObject("NameLabel");
            label.transform.SetParent(visualRoot.transform, false);
            label.transform.localPosition = new Vector3(0f, 1.42f, 0f);
            var tmp = label.AddComponent<TextMeshPro>();
            tmp.font = UIFactory.BoldFont;
            tmp.text = "요리사";
            tmp.fontSize = 3.2f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(255, 255, 255, 230);
            tmp.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
            tmp.sortingOrder = 50;

            // 손에 든 물건(몸 앞, 몸과 함께 흔들림)
            var carry = root.AddComponent<MonsterKitchen.Kitchen.PlayerCarry>();
            var heldSprite = BuilderUtil.SpriteChild(visualRoot.transform, "HeldItem", null, new Vector3(0f, 0.5f, 0f), "Default", 5);
            var held = root.AddComponent<MonsterKitchen.Kitchen.HeldItemVisual>();
            BuilderUtil.Set(held, "carry", carry);
            BuilderUtil.Set(held, "item", heldSprite);
            BuilderUtil.Set(held, "follow", bodyRoot.transform);

            // 말하는 중 표시(머리 위 마이크)
            var mic = BuilderUtil.SpriteChild(visualRoot.transform, "SpeakingIcon", BuilderUtil.Sprite("UI", "ui_mic"), new Vector3(0f, 1.82f, 0f), "Default", 60);
            mic.color = Palette.Good;
            mic.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            mic.enabled = false;
            var speaking = root.AddComponent<MonsterKitchen.Chat.SpeakingIndicator>();
            BuilderUtil.Set(speaking, "player", controller);
            BuilderUtil.Set(speaking, "icon", mic);

            var visual = root.AddComponent<PlayerVisual>();
            BuilderUtil.Set(visual, "player", controller);
            BuilderUtil.Set(visual, "travel", travel);
            BuilderUtil.Set(visual, "visualRoot", visualRoot.transform);
            BuilderUtil.Set(visual, "bodyRoot", bodyRoot.transform);
            BuilderUtil.Set(visual, "body", bodySprite);
            BuilderUtil.SetArray(visual, "bodySprites",
                BuilderUtil.Sprite("Characters", "chef_blue"), BuilderUtil.Sprite("Characters", "chef_red"));
            BuilderUtil.Set(visual, "nameLabel", tmp);

            return SavePrefab(root, PlayerPrefabPath);
        }

        public const string EnemyPrefabPath = BuilderUtil.PrefabFolder + "/Enemy.prefab";
        public const string AllyPrefabPath = BuilderUtil.PrefabFolder + "/Ally.prefab";

        public static GameObject BuildEnemy()
        {
            var root = new GameObject("Enemy");
            root.layer = Layers.EnemyIndex;
            root.AddComponent<NetworkObject>();
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            sync.SyncPositionZ = false;
            sync.SyncRotAngleX = sync.SyncRotAngleY = sync.SyncRotAngleZ = false;
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            sync.UseHalfFloatPrecision = true;
            sync.Interpolate = true;
            var enemy = root.AddComponent<MonsterKitchen.Defense.Enemy>();
            root.AddComponent<SortingGroup>();

            var bodyRoot = BuilderUtil.Create("BodyRoot", root.transform);
            var body = BuilderUtil.SpriteChild(bodyRoot.transform, "Body", BuilderUtil.Sprite("Monsters", "enemy_normal_fire"), Vector3.zero);

            var vines = BuilderUtil.SpriteChild(root.transform, "Vines", BuilderUtil.Sprite("FX", "fx_vines"), new Vector3(0f, 0.12f, 0f), "Default", 5);
            vines.enabled = false;

            var hpBar = BuilderUtil.Create("HpBar", root.transform, new Vector3(0f, 1.05f, 0f));
            var bg = BuilderUtil.SpriteChild(hpBar.transform, "Bg", UIFactory.RoundedSmall, Vector3.zero, "Default", 20);
            bg.drawMode = SpriteDrawMode.Sliced;
            bg.size = new Vector2(0.88f, 0.15f);
            bg.color = new Color(0.15f, 0.1f, 0.12f, 0.85f);
            var fill = BuilderUtil.SpriteChild(hpBar.transform, "Fill", UIFactory.RoundedSmall, Vector3.zero, "Default", 21);
            fill.drawMode = SpriteDrawMode.Sliced;
            fill.size = new Vector2(0.8f, 0.09f);
            fill.color = Palette.Good;
            var badge = BuilderUtil.SpriteChild(hpBar.transform, "Element", BuilderUtil.Sprite("Icons", "element_fire"), new Vector3(-0.58f, 0f, 0f), "Default", 22);
            badge.transform.localScale = new Vector3(0.24f, 0.24f, 1f);

            var visual = root.AddComponent<MonsterKitchen.Defense.EnemyVisual>();
            BuilderUtil.Set(visual, "enemy", enemy);
            BuilderUtil.Set(visual, "bodyRoot", bodyRoot.transform);
            BuilderUtil.Set(visual, "body", body);
            BuilderUtil.Set(visual, "hpBarRoot", hpBar.transform);
            BuilderUtil.Set(visual, "hpFill", fill);
            BuilderUtil.Set(visual, "elementBadge", badge);
            BuilderUtil.SetArray(visual, "elementIcons", ElementIcons());
            BuilderUtil.Set(visual, "vines", vines);
            return SavePrefab(root, EnemyPrefabPath);
        }

        public static GameObject BuildAlly()
        {
            var root = new GameObject("Ally");
            root.AddComponent<NetworkObject>();
            var ally = root.AddComponent<MonsterKitchen.Defense.AllyMonster>();
            root.AddComponent<SortingGroup>();
            var bodyRoot = BuilderUtil.Create("BodyRoot", root.transform);
            var body = BuilderUtil.SpriteChild(bodyRoot.transform, "Body", BuilderUtil.Sprite("Monsters", "ally_fire_lv1"), Vector3.zero);
            var aura = BuilderUtil.SpriteChild(root.transform, "FocusAura", BuilderUtil.Sprite("FX", "fx_soft"), new Vector3(0f, 0.15f, 0f), "Default", -5);
            aura.enabled = false;
            var ring = BuilderUtil.SpriteChild(root.transform, "RallyRing", BuilderUtil.Sprite("FX", "fx_ring"), new Vector3(0f, 0.15f, 0f), "Default", -4);
            ring.transform.localScale = new Vector3(1.05f, 0.65f, 1f);
            ring.color = Palette.Hex("FFD166");
            ring.enabled = false;

            var visual = root.AddComponent<MonsterKitchen.Defense.AllyVisual>();
            BuilderUtil.Set(visual, "focusAura", aura);
            BuilderUtil.Set(visual, "rallyRing", ring);
            BuilderUtil.Set(visual, "ally", ally);
            BuilderUtil.Set(visual, "bodyRoot", bodyRoot.transform);
            BuilderUtil.Set(visual, "body", body);
            BuilderUtil.SetArray(visual, "projectiles",
                BuilderUtil.Sprite("FX", "fx_fireball"), BuilderUtil.Sprite("FX", "fx_waterdrop"), BuilderUtil.Sprite("FX", "fx_leaf"));
            return SavePrefab(root, AllyPrefabPath);
        }

        public static Object[] ElementIcons() => new Object[]
        {
            BuilderUtil.Sprite("Icons", "element_fire"), BuilderUtil.Sprite("Icons", "element_water"), BuilderUtil.Sprite("Icons", "element_grass"),
        };

        public static GameObject SavePrefab(GameObject root, string path)
        {
            BuilderUtil.EnsureFolder(System.IO.Path.GetDirectoryName(path)!.Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (BuilderUtil.RefreshNetworkObjectIds(prefab.GetComponentsInChildren<NetworkObject>(true)) > 0)
                AssetDatabase.SaveAssets();
            return prefab;
        }
    }
}
