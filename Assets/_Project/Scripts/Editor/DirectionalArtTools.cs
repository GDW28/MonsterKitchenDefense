using System;
using System.Collections.Generic;
using System.IO;
using MonsterKitchen.Animation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MonsterKitchen.EditorTools
{
    public static class DirectionalArtTools
    {
        public const string SpriteRoot = "Assets/_Project/Art/Sprites/GameplayV3/";
        const string ResourcePath = "Assets/_Project/Resources/DirectionalSprites.asset";
        const string Output = "ArtDeliveries/MonsterKitchenDirectional_v3/Production/MotionFrames";
        static readonly string[] Bases = { "chef_blue", "chef_red", "enemy_normal_fire", "enemy_rusher_fire", "enemy_tank_fire", "enemy_boss_fire" };

        [MenuItem("Tools/Monster Kitchen/Install Four Direction Characters")]
        public static void Install()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuilderUtil.EnsureFolder("Assets/_Project/Resources");
            var library = AssetDatabase.LoadAssetAtPath<DirectionalSprites>(ResourcePath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<DirectionalSprites>();
                AssetDatabase.CreateAsset(library, ResourcePath);
            }
            var sets = new List<DirectionalSpriteSet>();
            foreach (string key in Bases)
            {
                sets.Add(LoadSet(key));
                if (key.StartsWith("enemy_"))
                {
                    sets.Add(LoadSet(key.Replace("_fire", "_water")));
                    sets.Add(LoadSet(key.Replace("_fire", "_grass")));
                }
            }
            library.sets = sets.ToArray();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[DirectionalArt] Installed 14 character/palette sets, 42 sprites. Existing textures and UI portraits preserved.");
        }

        static DirectionalSpriteSet LoadSet(string key)
        {
            string category = key.StartsWith("chef_") ? "Characters/" : "Monsters/";
            Sprite Load(string direction) => AssetDatabase.LoadAssetAtPath<Sprite>(SpriteRoot + category + key + "_" + direction + ".png")
                ?? throw new InvalidOperationException("Missing directional sprite: " + key + "_" + direction);
            return new DirectionalSpriteSet { key = key, down = Load("down"), up = Load("up"), side = Load("side"), sideFacesRight = key.StartsWith("chef_") };
        }

        public static void Capture()
        {
            Directory.CreateDirectory(Output);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Direction preview camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.transform.position = new Vector3(0, 0, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.94f, .95f, .90f, 1);
            var target = new RenderTexture(1800, 1200, 24, RenderTextureFormat.ARGB32);
            target.Create();
            camera.targetTexture = target;
            var readback = new Texture2D(1800, 1200, TextureFormat.RGB24, false);
            var library = AssetDatabase.LoadAssetAtPath<DirectionalSprites>(ResourcePath);
            if (library == null) throw new InvalidOperationException("Install directional artwork first.");
            var renderers = new SpriteRenderer[6];
            var rigs = new SpriteMotionRig[6];
            var cycles = new WalkCycle[6];
            var facing = new MovementFacing[6];
            var sets = new DirectionalSpriteSet[6];
            var anchors = new Vector3[6];
            var shadows = new SpriteRenderer[2];
            WalkStyle[] styles = { WalkStyle.Chef, WalkStyle.Chef, WalkStyle.Normal, WalkStyle.Rusher, WalkStyle.Tank, WalkStyle.Boss };
            for (int i = 0; i < 6; i++)
            {
                sets[i] = library.Find(Bases[i]);
                renderers[i] = new GameObject(Bases[i]).AddComponent<SpriteRenderer>();
                renderers[i].sortingLayerName = Layers.SortDefault;
                rigs[i] = SpriteMotionRig.Attach(renderers[i]);
                cycles[i] = new WalkCycle();
                facing[i] = new MovementFacing();
                anchors[i] = new Vector3(-6 + (i % 3) * 6, i < 3 ? .6f : -4.4f, 0);
                if (i < 2)
                {
                    shadows[i] = new GameObject("Ground shadow").AddComponent<SpriteRenderer>();
                    shadows[i].sprite = BuilderUtil.Sprite("Characters", "shadow");
                    shadows[i].sortingLayerName = Layers.SortGround;
                    shadows[i].transform.localScale = Vector3.one * .8f;
                }
            }
            const float dt = 1f / 24;
            Vector2[] corners = { new(-.9f, 0), new(-.9f, 1.4f), new(.9f, 1.4f), new(.9f, 0) };
            try
            {
                for (int frame = 0; frame < 192; frame++)
                {
                    float time = frame * dt;
                    int leg = frame / 48;
                    float t = (frame % 48) / 48f;
                    Vector2 from = corners[leg], to = corners[(leg + 1) % 4];
                    Vector2 velocity = (to - from) / 2f;
                    Vector2 position = Vector2.Lerp(from, to, t);
                    for (int i = 0; i < 6; i++)
                    {
                        renderers[i].transform.position = anchors[i] + (Vector3)position;
                        if (i < 2) shadows[i].transform.position = renderers[i].transform.position;
                        facing[i].Update(velocity);
                        sets[i].Apply(renderers[i], facing[i].Direction);
                        rigs[i].RenderPose(cycles[i].Advance(velocity.magnitude, dt, styles[i], time, view: facing[i].View));
                    }
                    camera.Render();
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, 1800, 1200), 0, 0);
                    readback.Apply();
                    File.WriteAllBytes($"{Output}/{frame:D3}.png", readback.EncodeToPNG());
                }
                Debug.Log("[DirectionalArt] Captured 192 frames: all six character types walk up, right, down and left.");
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(readback);
                target.Release();
                Object.DestroyImmediate(target);
                if (setup.Length > 0 && Array.TrueForAll(setup, s => !string.IsNullOrEmpty(s.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        public static void BuildAndCapture()
        {
            Install();
            Capture();
            const string path = "Builds/GameplayV3/MonsterKitchenDefense.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { BuilderUtil.GameScenePath }, locationPathName = path,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development,
            });
            Debug.Log($"[DirectionalArt] Build {result.summary.result}: {result.summary.totalErrors} errors.");
            EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
