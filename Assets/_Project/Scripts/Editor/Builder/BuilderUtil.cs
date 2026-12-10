using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MonsterKitchen.EditorTools
{
    /// <summary>씬/프리팹 자동 생성에 쓰는 공용 함수 모음</summary>
    public static class BuilderUtil
    {
        public const string ProjectRoot = "Assets/_Project";
        public const string PrefabFolder = ProjectRoot + "/Prefabs";
        public const string DataFolder = ProjectRoot + "/Data";
        public const string SceneFolder = ProjectRoot + "/Scenes";
        public const string GameScenePath = SceneFolder + "/Game.unity";

        public static Sprite Sprite(string category, string name)
        {
            string path = $"{SpriteImportRules.SpriteRoot}{category}/{name}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogWarning($"[Builder] Missing sprite: {path}");
            return sprite;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static GameObject Create(string name, Transform parent = null, Vector3? localPosition = null)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition ?? Vector3.zero;
            return go;
        }

        public static T Add<T>(GameObject go) where T : Component
        {
            return go.GetComponent<T>() ?? go.AddComponent<T>();
        }

        public static SpriteRenderer SpriteChild(Transform parent, string name, Sprite sprite, Vector3 localPosition,
            string sortingLayer = "Default", int order = 0)
        {
            var go = Create(name, parent, localPosition);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            return sr;
        }

        // ---- 직렬화 필드 연결 ----

        public static void Set(Object target, string field, Object value)
        {
            Modify(target, field, p => p.objectReferenceValue = value);
        }

        public static void Set(Object target, string field, float value) => Modify(target, field, p => p.floatValue = value);
        public static void Set(Object target, string field, int value) => Modify(target, field, p => p.intValue = value);
        public static void Set(Object target, string field, bool value) => Modify(target, field, p => p.boolValue = value);
        public static void Set(Object target, string field, string value) => Modify(target, field, p => p.stringValue = value);
        public static void Set(Object target, string field, Color value) => Modify(target, field, p => p.colorValue = value);
        public static void Set(Object target, string field, Vector2 value) => Modify(target, field, p => p.vector2Value = value);
        public static void Set(Object target, string field, Vector3 value) => Modify(target, field, p => p.vector3Value = value);

        public static void SetEnum(Object target, string field, int value) => Modify(target, field, p => p.enumValueIndex = value);

        public static void SetArray(Object target, string field, params Object[] values)
        {
            Modify(target, field, p =>
            {
                p.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            });
        }

        public static void SetArray(Object target, string field, params Vector3[] values)
        {
            Modify(target, field, p =>
            {
                p.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    p.GetArrayElementAtIndex(i).vector3Value = values[i];
            });
        }

        public static void SetArray(Object target, string field, params Color[] values)
        {
            Modify(target, field, p =>
            {
                p.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    p.GetArrayElementAtIndex(i).colorValue = values[i];
            });
        }

        static void Modify(Object target, string field, Action<SerializedProperty> apply)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null)
                throw new ArgumentException($"[Builder] {target.GetType().Name} has no serialized field '{field}'");
            apply(property);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- 프로젝트 설정 ----

        public static void EnsureSortingLayers(params string[] orderedLayers)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("m_SortingLayers");

            foreach (var name in orderedLayers)
            {
                if (FindSortingLayer(layers, name) >= 0)
                    continue;
                int index = layers.arraySize;
                layers.InsertArrayElementAtIndex(index);
                var element = layers.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("name").stringValue = name;
                element.FindPropertyRelative("uniqueID").uintValue = (uint)Mathf.Abs(name.GetHashCode());
                element.FindPropertyRelative("locked").boolValue = false;
            }

            // 지정한 순서대로 정렬한다(뒤에 있을수록 위에 그려진다).
            for (int target = 0; target < orderedLayers.Length; target++)
            {
                int current = FindSortingLayer(layers, orderedLayers[target]);
                if (current != target)
                    layers.MoveArrayElement(current, target);
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static int FindSortingLayer(SerializedProperty layers, string name)
        {
            for (int i = 0; i < layers.arraySize; i++)
            {
                if (layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name)
                    return i;
            }
            return -1;
        }

        public static void EnsureLayer(int index, string name)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            layers.GetArrayElementAtIndex(index).stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// NetworkObject의 GlobalObjectIdHash는 저장된 에셋/씬 기준으로 OnValidate에서 만들어진다.
        /// 코드로 만든 오브젝트는 저장 후 이 함수로 다시 계산해야 네트워크에서 같은 오브젝트로 인식된다.
        /// </summary>
        public static int RefreshNetworkObjectIds(System.Collections.Generic.IEnumerable<Unity.Netcode.NetworkObject> objects)
        {
            var onValidate = typeof(Unity.Netcode.NetworkObject).GetMethod("OnValidate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int count = 0;
            foreach (var networkObject in objects)
            {
                onValidate!.Invoke(networkObject, null);
                EditorUtility.SetDirty(networkObject);
                if (new SerializedObject(networkObject).FindProperty("GlobalObjectIdHash").uintValue == 0)
                    Debug.LogError($"[Builder] GlobalObjectIdHash is still 0 for {networkObject.name}");
                count++;
            }
            return count;
        }

        public static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
