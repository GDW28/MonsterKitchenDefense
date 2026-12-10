using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 적이 따라 걷는 길. 시작점(동굴)에서 식당 앞까지 꺾은선으로 이어진다.
    /// </summary>
    public class PathRoute : MonoBehaviour
    {
        public static PathRoute Main { get; private set; }

        [Tooltip("맵 중심 기준 꺾이는 점들(시작 → 식당)")]
        [SerializeField] Vector3[] points = new Vector3[0];

        float[] m_Cumulative;

        public float Length { get; private set; }
        public int PointCount => points.Length;
        public Vector3 Start => WorldPoint(0);
        public Vector3 End => WorldPoint(points.Length - 1);

        void Awake()
        {
            Main = this;
            Rebuild();
        }

        void OnValidate() => Rebuild();

        void Rebuild()
        {
            if (points == null || points.Length < 2)
            {
                Length = 0f;
                m_Cumulative = new float[0];
                return;
            }
            m_Cumulative = new float[points.Length];
            float total = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                total += Vector2.Distance(points[i - 1], points[i]);
                m_Cumulative[i] = total;
            }
            Length = total;
        }

        public Vector3 WorldPoint(int index) => transform.TransformPoint(points[index]);

        /// <summary>시작점에서 distance만큼 간 위치</summary>
        public Vector3 PositionAt(float distance)
        {
            if (m_Cumulative == null || m_Cumulative.Length != points.Length)
                Rebuild();
            if (points.Length == 0)
                return transform.position;
            if (distance <= 0f)
                return WorldPoint(0);
            for (int i = 1; i < points.Length; i++)
            {
                if (distance <= m_Cumulative[i])
                {
                    float segment = m_Cumulative[i] - m_Cumulative[i - 1];
                    float t = segment > 0f ? (distance - m_Cumulative[i - 1]) / segment : 0f;
                    return Vector3.Lerp(WorldPoint(i - 1), WorldPoint(i), t);
                }
            }
            return WorldPoint(points.Length - 1);
        }

        /// <summary>적이 길 가운데에서 옆으로 비켜 걸을 수 있는 최대 거리(길 폭 1.3 안쪽).</summary>
        public const float MaxLane = 0.24f;
        /// <summary>꺾이는 곳 앞뒤로 이 거리 안에서 옆 방향을 천천히 돌린다(꺾일 때 옆으로 튀지 않게).</summary>
        const float CornerBlend = 0.6f;
        /// <summary>동굴 입구와 식당 문 앞 이 거리 안에서는 길 가운데로 모인다.</summary>
        const float GatherDistance = 1f;

        /// <summary>
        /// 시작점에서 distance만큼 간 곳에서, 진행 방향 왼쪽으로 lane만큼 비켜선 위치.
        /// 적마다 줄을 달리 주면 한 줄로 겹쳐 걷지 않는다. 거리(누가 앞섰는지, 도착 시간)는 lane과 상관없다.
        /// </summary>
        public Vector3 PositionAt(float distance, float lane)
        {
            var center = PositionAt(distance);
            if (lane == 0f || points.Length < 2 || Length <= 0f)
                return center;
            float gather = Smooth(Mathf.Clamp01(Mathf.Min(distance, Length - distance) / GatherDistance));
            return center + (Vector3)(SideAt(distance) * (lane * gather));
        }

        /// <summary>진행 방향의 왼쪽. 꺾이는 곳에서는 두 구간의 방향을 반씩 섞어 끊김 없이 돌린다.</summary>
        Vector2 SideAt(float distance)
        {
            int i = SegmentAt(distance);
            Vector2 side = SegmentSide(i);
            float length = m_Cumulative[i] - m_Cumulative[i - 1];
            float blend = Mathf.Min(CornerBlend, length * 0.5f);
            if (blend <= 0f)
                return side;
            float fromStart = distance - m_Cumulative[i - 1];
            float toEnd = m_Cumulative[i] - distance;
            if (i > 1 && fromStart < blend)
                return Vector2.Lerp(SegmentSide(i - 1), side, Smooth(0.5f + 0.5f * Mathf.Max(0f, fromStart) / blend));
            if (i < points.Length - 1 && toEnd < blend)
                return Vector2.Lerp(SegmentSide(i + 1), side, Smooth(0.5f + 0.5f * Mathf.Max(0f, toEnd) / blend));
            return side;
        }

        /// <summary>distance가 들어 있는 구간 번호 i(points[i-1] → points[i])</summary>
        int SegmentAt(float distance)
        {
            for (int i = 1; i < points.Length; i++)
            {
                if (distance <= m_Cumulative[i])
                    return i;
            }
            return points.Length - 1;
        }

        Vector2 SegmentSide(int i)
        {
            Vector2 direction = ((Vector2)(WorldPoint(i) - WorldPoint(i - 1))).normalized;
            return new Vector2(-direction.y, direction.x);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>남은 거리 비율(0=시작, 1=식당)</summary>
        public float Progress(float distance) => Length > 0f ? Mathf.Clamp01(distance / Length) : 0f;

        void OnDrawGizmos()
        {
            if (points == null || points.Length < 2)
                return;
            Gizmos.color = new Color(1f, 0.5f, 0.2f);
            for (int i = 1; i < points.Length; i++)
                Gizmos.DrawLine(WorldPoint(i - 1), WorldPoint(i));
        }
    }
}
