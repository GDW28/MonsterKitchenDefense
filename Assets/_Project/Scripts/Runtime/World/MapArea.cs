using System.Collections.Generic;
using UnityEngine;

namespace MonsterKitchen.World
{
    public enum MapId : byte
    {
        None,
        Defense,
        Kitchen,
    }

    /// <summary>
    /// 한 씬 안에 놓인 각 맵(방어 맵 / 주방 맵)의 영역. 카메라 구도와 "누가 어느 맵에 있는지" 판단에 쓴다.
    /// </summary>
    public class MapArea : MonoBehaviour
    {
        static readonly List<MapArea> s_All = new();

        [SerializeField] MapId mapId;
        [Tooltip("맵 중심 기준 크기(월드 단위)")]
        [SerializeField] Vector2 size = new(24f, 13.5f);
        [Tooltip("카메라가 이 맵을 비출 때의 화면 높이 절반(Orthographic Size)")]
        [SerializeField] float cameraSize = 7.5f;
        [Tooltip("카메라 중심을 맵 중심에서 얼마나 옮길지(UI에 가려지는 부분 보정)")]
        [SerializeField] Vector2 cameraOffset;

        public MapId Id => mapId;
        public Vector2 Size => size;
        public float CameraSize => cameraSize;
        public Vector3 CameraCenter => transform.position + (Vector3)cameraOffset;
        public Rect WorldRect => new((Vector2)transform.position - size * 0.5f, size);

        public static IReadOnlyList<MapArea> All => s_All;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public bool Contains(Vector2 worldPosition) => WorldRect.Contains(worldPosition);

        public static MapArea Find(MapId id)
        {
            foreach (var area in s_All)
            {
                if (area.mapId == id)
                    return area;
            }
            return null;
        }

        public static MapId At(Vector2 worldPosition)
        {
            foreach (var area in s_All)
            {
                if (area.Contains(worldPosition))
                    return area.mapId;
            }
            return MapId.None;
        }

        public static string DisplayName(MapId id) => id switch
        {
            MapId.Defense => "방어 맵",
            MapId.Kitchen => "주방 맵",
            _ => "이동 중",
        };

        void OnDrawGizmos()
        {
            Gizmos.color = mapId == MapId.Kitchen ? new Color(1f, 0.6f, 0.2f) : new Color(0.3f, 0.8f, 0.4f);
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
