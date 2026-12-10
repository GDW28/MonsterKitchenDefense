using MonsterKitchen.Data;
using UnityEditor;
using UnityEngine;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// 밸런스 데이터 에셋(ScriptableObject)을 만든다. 이미 있는 에셋의 수치는 건드리지 않는다(그림 연결만 갱신).
    /// 수치를 기본값으로 되돌리려면 Tools > Monster Kitchen > Reset Balance Data 를 쓴다.
    /// </summary>
    public static class DataBuilder
    {
        const string Folder = BuilderUtil.DataFolder;
        public const string DatabasePath = Folder + "/GameDatabase.asset";

        [MenuItem("Tools/Monster Kitchen/Reset Balance Data")]
        static void ResetFromMenu()
        {
            if (!EditorUtility.DisplayDialog("밸런스 초기화", "몬스터/적/게임 수치를 기본값으로 되돌릴까요?", "되돌리기", "취소"))
                return;
            Build(true);
            AssetDatabase.SaveAssets();
        }

        /// <summary>배치 모드: 모든 수치를 기본값으로 되돌린다.</summary>
        public static void ResetFromCommandLine()
        {
            Build(true);
            AssetDatabase.SaveAssets();
            Debug.Log("[Builder] Balance data reset to defaults.");
            EditorApplication.Exit(0);
        }

        public static GameDatabase Build(bool resetValues = false)
        {
            BuilderUtil.EnsureFolder(Folder);
            var database = BuilderUtil.LoadOrCreateAsset<GameDatabase>(DatabasePath);

            var balance = Load<GameBalance>("GameBalance", out bool newBalance);
            if (newBalance || resetValues)
                ResetBalance(balance);
            database.balance = balance;
            database.items = BuildItemCatalog();

            database.allies.Clear();
            database.allies.Add(Ally("Ally_Fire_Basic", Element.Fire, AllyTier.Basic, resetValues, a =>
                Stats(a, "불꼬몽", "빠른 속도의 단일 공격", AttackStyle.Single, 7f, 0.5f, 2.9f, 13f)));
            database.allies.Add(Ally("Ally_Fire_Evolved", Element.Fire, AllyTier.Evolved, resetValues, a =>
            {
                Stats(a, "화산몽", "주변 적에게 범위 폭발 공격", AttackStyle.Splash, 15f, 0.95f, 3.1f, 9f);
                a.splashRadius = 1.3f;
            }));
            database.allies.Add(Ally("Ally_Water_Basic", Element.Water, AllyTier.Basic, resetValues, a =>
                Stats(a, "물방몽", "기본 단일 공격", AttackStyle.Single, 11f, 0.85f, 3.1f, 11f)));
            database.allies.Add(Ally("Ally_Water_Evolved", Element.Water, AllyTier.Evolved, resetValues, a =>
            {
                Stats(a, "해일몽", "범위 공격 + 적 이동 속도 감소", AttackStyle.Splash, 12f, 1.0f, 3.3f, 9f);
                a.splashRadius = 1.4f;
                a.slowAmount = 0.4f;
                a.slowSeconds = 1.6f;
            }));
            database.allies.Add(Ally("Ally_Grass_Basic", Element.Grass, AllyTier.Basic, resetValues, a =>
                Stats(a, "새싹몽", "사거리가 긴 단일 공격", AttackStyle.Single, 14f, 1.2f, 4.5f, 14f)));
            database.allies.Add(Ally("Ally_Grass_Evolved", Element.Grass, AllyTier.Evolved, resetValues, a =>
            {
                Stats(a, "덩굴몽", "적을 잠시 묶어 둠", AttackStyle.Single, 22f, 1.35f, 4.8f, 14f);
                a.rootSeconds = 1.0f;
                a.rootRadius = 0.8f;
            }));

            database.enemies.Clear();
            database.enemies.Add(Enemy("Enemy_Normal", EnemyKind.Normal, "normal", resetValues, e =>
                EnemyStats(e, "일반형 먹보몽", 55f, 1.25f, 1, 1f, 0f, 0f)));
            database.enemies.Add(Enemy("Enemy_Rusher", EnemyKind.Rusher, "rusher", resetValues, e =>
                EnemyStats(e, "돌격형 먹보몽", 32f, 2.3f, 1, 0.9f, 0f, 0f)));
            database.enemies.Add(Enemy("Enemy_Tank", EnemyKind.Tank, "tank", resetValues, e =>
                EnemyStats(e, "탱커형 먹보몽", 190f, 0.72f, 1, 1f, 0.3f, 0f)));
            database.enemies.Add(Enemy("Enemy_Boss", EnemyKind.Boss, "boss", resetValues, e =>
                // 웨이브 성장 배율(20웨이브 약 ×4)이 곱해져 실제 체력은 약 3,300이 된다.
                EnemyStats(e, "대식가 킹", 820f, 0.45f, 10, 1f, 0.7f, 6f)));

            WaveTableBuilder.Build(resetValues);
            BuildSoundLibrary();
            EditorUtility.SetDirty(database);
            return database;
        }

        public const string SoundLibraryPath = Folder + "/SoundLibrary.asset";

        /// <summary>
        /// 효과음 목록: SoundId 이름을 snake_case로 바꾼 파일(Audio/SFX/ui_click.wav 등)을 연결한다.
        /// 음량/간격은 처음 만들 때만 정하고 이후에는 에셋 값을 유지한다.
        /// </summary>
        public static Audio.SoundLibrary BuildSoundLibrary()
        {
            var library = Load<Audio.SoundLibrary>("SoundLibrary", out bool created);
            var previous = new System.Collections.Generic.Dictionary<Audio.SoundId, Audio.SoundLibrary.Entry>();
            foreach (var entry in library.sounds)
                previous[entry.id] = entry;

            var ids = (Audio.SoundId[])System.Enum.GetValues(typeof(Audio.SoundId));
            library.sounds = new Audio.SoundLibrary.Entry[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                if (!previous.TryGetValue(id, out var entry))
                {
                    entry = new Audio.SoundLibrary.Entry { id = id };
                    if (id == Audio.SoundId.RushAlarm) entry.volume = 0.5f;
                    if (id is Audio.SoundId.Victory or Audio.SoundId.Defeat or Audio.SoundId.BossRoar) entry.pitchJitter = 0f;
                    if (id is Audio.SoundId.Hit or Audio.SoundId.HitStrong or Audio.SoundId.EnemyDie) entry.cooldown = 0.05f;
                    if (id is Audio.SoundId.ShootFire or Audio.SoundId.ShootWater or Audio.SoundId.ShootLeaf) entry.cooldown = 0.07f;
                }
                string file = System.Text.RegularExpressions.Regex.Replace(id.ToString(), "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
                entry.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/Audio/SFX/{file}.wav");
                if (entry.clip == null)
                    Debug.LogWarning($"[Builder] Missing sound: {file}.wav");
                library.sounds[i] = entry;
            }

            library.music = new[]
            {
                Music(library, Audio.MusicId.Menu, "music_menu", 0.55f),
                Music(library, Audio.MusicId.Game, "music_game", 0.5f),
                Music(library, Audio.MusicId.Rush, "music_rush", 0.55f),
            };
            EditorUtility.SetDirty(library);
            return library;
        }

        static Audio.SoundLibrary.MusicEntry Music(Audio.SoundLibrary library, Audio.MusicId id, string file, float volume)
        {
            var existing = library.Find(id);
            return new Audio.SoundLibrary.MusicEntry
            {
                id = id,
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/Audio/Music/{file}.wav"),
                volume = existing != null ? existing.volume : volume,
            };
        }

        static Kitchen.ItemCatalog BuildItemCatalog()
        {
            var catalog = Load<Kitchen.ItemCatalog>("ItemCatalog", out _);
            catalog.worldSprites = new Sprite[Kitchen.ItemInfo.Count];
            catalog.icons = new Sprite[Kitchen.ItemInfo.Count];
            for (int i = 0; i < Kitchen.ItemInfo.Count; i++)
            {
                string key = Kitchen.ItemInfo.SpriteKey((Kitchen.ItemType)i);
                if (key == null)
                    continue;
                catalog.worldSprites[i] = BuilderUtil.Sprite("Items", key);
                catalog.icons[i] = BuilderUtil.Sprite("Icons", "icon_" + key);
            }
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static void ResetBalance(GameBalance balance)
        {
            var defaults = ScriptableObject.CreateInstance<GameBalance>();
            EditorUtility.CopySerialized(defaults, balance);
            Object.DestroyImmediate(defaults);
            balance.name = "GameBalance";
            EditorUtility.SetDirty(balance);
        }

        static T Load<T>(string name, out bool created) where T : ScriptableObject
        {
            string path = $"{Folder}/{name}.asset";
            created = AssetDatabase.LoadAssetAtPath<T>(path) == null;
            return BuilderUtil.LoadOrCreateAsset<T>(path);
        }

        static AllyDefinition Ally(string name, Element element, AllyTier tier, bool reset, System.Action<AllyDefinition> defaults)
        {
            var ally = Load<AllyDefinition>(name, out bool created);
            if (created || reset)
                defaults(ally);
            ally.element = element;
            ally.tier = tier;
            // 레벨별 그림: 기본형 Lv1~2, 진화형 Lv3~5 (ally_<속성>_lv<레벨>)
            int first = tier == AllyTier.Evolved ? GameBalance.EvolveLevel : 1;
            int last = tier == AllyTier.Evolved ? GameBalance.MaxLevel : GameBalance.EvolveLevel - 1;
            ally.levelSprites = new Sprite[last - first + 1];
            for (int level = first; level <= last; level++)
                ally.levelSprites[level - first] = BuilderUtil.Sprite("Monsters", $"ally_{ElementChart.Key(element)}_lv{level}");
            ally.sprite = ally.levelSprites[0];
            EditorUtility.SetDirty(ally);
            return ally;
        }

        static void Stats(AllyDefinition a, string displayName, string description, AttackStyle style, float damage, float interval, float range, float projectileSpeed)
        {
            a.displayName = displayName;
            a.description = description;
            a.style = style;
            a.damage = damage;
            a.attackInterval = interval;
            a.range = range;
            a.projectileSpeed = projectileSpeed;
            a.splashRadius = 0f;
            a.slowAmount = 0f;
            a.slowSeconds = 0f;
            a.rootSeconds = 0f;
            a.rootRadius = 0f;
        }

        static EnemyDefinition Enemy(string name, EnemyKind kind, string key, bool reset, System.Action<EnemyDefinition> defaults)
        {
            var enemy = Load<EnemyDefinition>(name, out bool created);
            if (created || reset)
                defaults(enemy);
            enemy.kind = kind;
            enemy.spritesByElement = new[]
            {
                BuilderUtil.Sprite("Monsters", $"enemy_{key}_fire"),
                BuilderUtil.Sprite("Monsters", $"enemy_{key}_water"),
                BuilderUtil.Sprite("Monsters", $"enemy_{key}_grass"),
            };
            EditorUtility.SetDirty(enemy);
            return enemy;
        }

        static void EnemyStats(EnemyDefinition e, string displayName, float hp, float speed, int damage, float scale, float ccResist, float elementCycle)
        {
            e.displayName = displayName;
            e.baseHp = hp;
            e.speed = speed;
            e.restaurantDamage = damage;
            e.scale = scale;
            e.crowdControlResist = ccResist;
            e.elementCycleSeconds = elementCycle;
        }
    }
}
