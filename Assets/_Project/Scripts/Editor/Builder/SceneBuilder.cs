using MonsterKitchen.Game;
using MonsterKitchen.Network;
using MonsterKitchen.World;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// 게임 씬(Game.unity)과 네트워크 프리팹을 코드로 만든다.
    /// 메뉴: Tools > Monster Kitchen > Rebuild Game Scene
    /// 주의: 씬을 처음부터 다시 만들기 때문에 에디터에서 직접 고친 내용은 사라진다.
    /// </summary>
    public static class SceneBuilder
    {
        const string PrefabListPath = BuilderUtil.DataFolder + "/NetworkPrefabs.asset";
        const string Renderer2DPath = "Assets/Settings/Renderer2D.asset";

        [MenuItem("Tools/Monster Kitchen/Rebuild Game Scene")]
        public static void RebuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("게임 씬 다시 만들기",
                    "Game.unity를 처음부터 다시 만듭니다. 씬에서 직접 수정한 내용은 사라집니다. 계속할까요?", "다시 만들기", "취소"))
                return;
            Build();
        }

        public static void BuildFromCommandLine()
        {
            Build();
            EditorApplication.Exit(0);
        }

        public static void Build()
        {
            AssetDatabase.Refresh();
            ConfigureProject();

            DataBuilder.Build();
            AssetDatabase.SaveAssets();
            var playerPrefab = PrefabFactory.BuildPlayer();
            var enemyPrefab = PrefabFactory.BuildEnemy();
            var allyPrefab = PrefabFactory.BuildAlly();
            var prefabList = BuildPrefabList(playerPrefab, enemyPrefab, allyPrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = BuilderUtil.Create("Global Light 2D");
            var light2D = light.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.intensity = 1f;

            var world = BuilderUtil.Create("World");
            var maps = MapBuilder.Build(world.transform);

            // NetworkManager는 반드시 씬 최상위에 있어야 한다(다른 오브젝트의 자식이면 시작하지 않는다).
            var networkManager = BuildNetworkManager(null, playerPrefab, prefabList, maps);
            // 에셋을 만들고 저장하는 동안 다시 임포트되면 처음 받은 참조가 무효가 되므로 경로로 다시 불러온다.
            var database = AssetDatabase.LoadAssetAtPath<MonsterKitchen.Data.GameDatabase>(DataBuilder.DatabasePath);
            var systems = BuilderUtil.Create("Systems");
            BuildGameManager(systems.transform, maps, database);
            BuildDefenseSystems(systems.transform, maps, enemyPrefab, allyPrefab);
            BuildCamera(maps);

            var ui = BuilderUtil.Create("UI");
            UIBuilder.Build(ui.transform);

            EditorSceneManager.SaveScene(scene, BuilderUtil.GameScenePath);
            int networkObjects = BuilderUtil.RefreshNetworkObjectIds(Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Builder] In-scene NetworkObjects: {networkObjects}");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BuilderUtil.GameScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[Builder] Game scene built: {BuilderUtil.GameScenePath} (NetworkManager={networkManager.name})");
        }

        static void ConfigureProject()
        {
            BuilderUtil.EnsureSortingLayers(Layers.SortBackground, Layers.SortGround, Layers.SortDefault, Layers.SortEffects, Layers.SortWorldUI);
            BuilderUtil.EnsureLayer(Layers.PlayerIndex, Layers.Player);
            BuilderUtil.EnsureLayer(Layers.StationIndex, Layers.Station);
            BuilderUtil.EnsureLayer(Layers.WallIndex, Layers.Wall);
            BuilderUtil.EnsureLayer(Layers.EnemyIndex, Layers.Enemy);
            BuilderUtil.EnsureLayer(Layers.SlotIndex, Layers.Slot);

            // 플레이어끼리는 서로 통과한다(네트워크 지연 때문에 부딪히면 덜컥거린다). 적과 배치 칸은 물리 충돌 없이 판정만 한다.
            Physics2D.IgnoreLayerCollision(Layers.PlayerIndex, Layers.PlayerIndex, true);
            Physics2D.IgnoreLayerCollision(Layers.PlayerIndex, Layers.EnemyIndex, true);
            Physics2D.IgnoreLayerCollision(Layers.PlayerIndex, Layers.SlotIndex, true);
            Physics2D.IgnoreLayerCollision(Layers.EnemyIndex, Layers.EnemyIndex, true);
            Physics2D.gravity = Vector2.zero;

            // 화면 아래쪽(앞)에 있는 물체가 위에 그려지도록 Y축 기준으로 정렬한다.
            var renderer = AssetDatabase.LoadMainAssetAtPath(Renderer2DPath);
            if (renderer != null)
            {
                var so = new SerializedObject(renderer);
                so.FindProperty("m_TransparencySortMode").enumValueIndex = (int)TransparencySortMode.CustomAxis;
                so.FindProperty("m_TransparencySortAxis").vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static NetworkPrefabsList BuildPrefabList(params GameObject[] prefabs)
        {
            var list = BuilderUtil.LoadOrCreateAsset<NetworkPrefabsList>(PrefabListPath);
            foreach (var existing in new System.Collections.Generic.List<NetworkPrefab>(list.PrefabList))
                list.Remove(existing);
            foreach (var prefab in prefabs)
                list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            return list;
        }

        static NetworkManager BuildNetworkManager(Transform parent, GameObject playerPrefab, NetworkPrefabsList prefabList, MapBuilder.Result maps)
        {
            var go = BuilderUtil.Create("NetworkManager", parent);
            var transport = go.AddComponent<UnityTransport>();
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = playerPrefab;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.TickRate = 30;
            // 씬 동기화를 켜 두어야 씬에 직접 놓인 네트워크 오브젝트(GameManager, 조리대 등)가 클라이언트에서 그대로 연결된다.
            // 클라이언트도 같은 씬이 이미 열려 있으므로 다시 로드하지 않는다.
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);

            var connection = go.AddComponent<ConnectionManager>();
            BuilderUtil.Set(connection, "networkManager", manager);
            BuilderUtil.SetArray(connection, "spawnPositions", maps.LobbySpawnA, maps.LobbySpawnB);
            return manager;
        }

        static void BuildGameManager(Transform parent, MapBuilder.Result maps, MonsterKitchen.Data.GameDatabase database)
        {
            var go = BuilderUtil.Create("GameManager", parent);
            go.AddComponent<NetworkObject>();
            go.AddComponent<TeamResources>();
            go.AddComponent<MatchStats>();
            var game = go.AddComponent<GameManager>();
            BuilderUtil.Set(game, "database", database);
            go.AddComponent<MonsterKitchen.Chat.ChatManager>();
            var waves = go.AddComponent<WaveManager>();
            BuilderUtil.Set(waves, "table", AssetDatabase.LoadAssetAtPath<MonsterKitchen.Data.WaveTable>(WaveTableBuilder.Path));
            BuilderUtil.SetArray(game, "startPoints", maps.StartPointA, maps.StartPointB);
        }

        static void BuildDefenseSystems(Transform parent, MapBuilder.Result maps, GameObject enemyPrefab, GameObject allyPrefab)
        {
            var go = BuilderUtil.Create("Defense", parent);
            var director = go.AddComponent<MonsterKitchen.Defense.DefenseDirector>();
            BuilderUtil.Set(director, "route", maps.Route);
            BuilderUtil.Set(director, "enemyPrefab", enemyPrefab.GetComponent<MonsterKitchen.Defense.Enemy>());
            BuilderUtil.Set(director, "allyPrefab", allyPrefab.GetComponent<MonsterKitchen.Defense.AllyMonster>());
            go.AddComponent<MonsterKitchen.Defense.CombatSystem>();
            go.AddComponent<MonsterKitchen.Defense.DefenseController>();
            go.AddComponent<MonsterKitchen.Defense.DebugSpawner>();

            BuilderUtil.Create("Kitchen", parent).AddComponent<MonsterKitchen.Kitchen.KitchenDirector>();
            BuilderUtil.Create("VoiceChat", parent).AddComponent<MonsterKitchen.Chat.VoiceChat>();
            var audioGo = BuilderUtil.Create("Audio", parent);
            var audio = audioGo.AddComponent<MonsterKitchen.Audio.AudioManager>();
            BuilderUtil.Set(audio, "library", AssetDatabase.LoadAssetAtPath<MonsterKitchen.Audio.SoundLibrary>(DataBuilder.SoundLibraryPath));
            audioGo.AddComponent<MonsterKitchen.Audio.GameAudio>();

            var fxGo = BuilderUtil.Create("Fx", parent);
            var fx = fxGo.AddComponent<MonsterKitchen.Effects.FxSystem>();
            BuilderUtil.Set(fx, "burst", BuilderUtil.Sprite("FX", "fx_burst"));
            BuilderUtil.Set(fx, "poof", BuilderUtil.Sprite("FX", "fx_poof"));
            BuilderUtil.Set(fx, "ring", BuilderUtil.Sprite("FX", "fx_ring"));
            BuilderUtil.Set(fx, "spark", BuilderUtil.Sprite("FX", "fx_spark"));
            BuilderUtil.Set(fx, "soft", BuilderUtil.Sprite("FX", "fx_soft"));
            BuilderUtil.Set(fx, "fireImpact", BuilderUtil.Sprite("FX", "fx_fire_impact"));
            BuilderUtil.Set(fx, "waterImpact", BuilderUtil.Sprite("FX", "fx_water_impact"));
            BuilderUtil.Set(fx, "grassImpact", BuilderUtil.Sprite("FX", "fx_grass_impact"));
            BuilderUtil.Set(fx, "font", UIFactory.BoldFont);
            BuilderUtil.Set(fx, "popupMaterial", UIBuilder.OutlineMaterial);
        }

        static void BuildCamera(MapBuilder.Result maps)
        {
            var go = BuilderUtil.Create("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = maps.Defense.CameraSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Hex("2A2230");
            cam.nearClipPlane = -50f;
            cam.farClipPlane = 50f;
            go.transform.position = maps.Defense.CameraCenter + new Vector3(0f, 0f, -10f);
            go.AddComponent<UniversalAdditionalCameraData>();
            go.AddComponent<AudioListener>();
            go.AddComponent<CameraController>();
        }
    }
}
