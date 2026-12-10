using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MonsterKitchen.EditorTools
{
    /// <summary>Assets/_Project/Data/MapLayout.json 내용(아트 생성기와 같은 파일을 읽는다)</summary>
    [Serializable]
    public class MapLayoutData
    {
        public const string Path = "Assets/_Project/Data/MapLayout.json";

        public DefenseLayout defense;
        public KitchenLayout kitchen;

        [Serializable]
        public class DefenseLayout
        {
            public Vector2 center;
            public Vector2 size;
            public float cameraSize;
            public Vector2 cameraOffset;
            public float pathWidth;
            public List<Vector2> path;
            public List<Vector2> slots;
            public Vector2 portal;
            public Vector2 portalExit;
            public Vector2 restaurant;
            public Vector2 startA;
            public Vector2 lobbyA;
            public Vector2 lobbyB;
        }

        [Serializable]
        public class KitchenLayout
        {
            public Vector2 center;
            public Vector2 size;
            public float cameraSize;
            public Vector2 cameraOffset;
            public Vector2 floorMin;
            public Vector2 floorMax;
            public Vector2 portal;
            public Vector2 portalExit;
            public Vector2 startB;
            public List<StationEntry> stations;
        }

        [Serializable]
        public class StationEntry
        {
            public string type;
            public float x;
            public float y;
            public Vector2 Position => new(x, y);
        }

        public static MapLayoutData Load()
        {
            return JsonUtility.FromJson<MapLayoutData>(File.ReadAllText(Path));
        }
    }
}
