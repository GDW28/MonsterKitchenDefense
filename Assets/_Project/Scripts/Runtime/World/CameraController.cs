using MonsterKitchen.Player;
using UnityEngine;

namespace MonsterKitchen.World
{
    /// <summary>
    /// 각자 자기 캐릭터가 있는 맵을 비춘다. 맵이 한 화면에 들어가므로 맵 전체를 고정 구도로 보여 주고,
    /// 접속 전(타이틀/로비)에도 방어 맵을 같은 구도로 비추며 위아래로만 천천히 흔든다.
    /// 배경 그림은 이 구도의 왼쪽·오른쪽 끝에 걸치는 나무가 없게 그려져 있어서, 옆으로 흔들거나 확대하면 끝의 나무가 잘린다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        [SerializeField] float moveSmoothTime = 0.25f;
        [SerializeField] float idleSwayAmount = 0.3f;

        Camera m_Camera;
        Vector3 m_Velocity;
        float m_SizeVelocity;
        bool m_SnapNextFrame = true;

        public static CameraController Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            m_Camera = GetComponent<Camera>();
        }

        const float DesignAspect = 16f / 9f;

        /// <summary>
        /// 맵 구도는 16:9 기준이다. 화면이 더 좁으면(16:10, 4:3 등) 가로가 잘리지 않도록 조금 멀리서 비춘다.
        /// </summary>
        float FitToAspect(float size)
        {
            float aspect = m_Camera.aspect;
            return aspect < DesignAspect - 0.01f ? size * DesignAspect / aspect : size;
        }

        /// <summary>포털 이동처럼 화면을 즉시 바꿔야 할 때 호출한다.</summary>
        public void SnapNextFrame() => m_SnapNextFrame = true;

        float m_Shake;
        Vector3 m_ShakeOffset;

        /// <summary>화면을 잠깐 흔든다(0~1).</summary>
        public void Shake(float amount) => m_Shake = Mathf.Max(m_Shake, Mathf.Clamp01(amount));

        void LateUpdate()
        {
            // 지난 프레임에 더한 흔들림을 먼저 빼서 기준 위치를 유지한다.
            transform.position -= m_ShakeOffset;
            m_ShakeOffset = Vector3.zero;
            UpdateFollow();
            if (m_Shake > 0f)
            {
                m_Shake = Mathf.MoveTowards(m_Shake, 0f, Time.unscaledDeltaTime * 1.6f);
                float strength = m_Shake * m_Shake * 0.35f;
                m_ShakeOffset = new Vector3(Mathf.Sin(Time.unscaledTime * 53f), Mathf.Sin(Time.unscaledTime * 41f + 1.3f), 0f) * strength;
                transform.position += m_ShakeOffset;
            }
        }

        void UpdateFollow()
        {
            Vector3 targetCenter;
            float targetSize;

            var local = PlayerController.Local;
            var game = Game.GameManager.Instance;
            bool playing = game != null && game.CurrentPhase == Game.GamePhase.Playing;
            MapArea area = null;
            if (local != null && playing)
                area = MapArea.Find(MapArea.At(local.transform.position));

            if (area != null)
            {
                targetCenter = area.CameraCenter;
                targetSize = area.CameraSize;
            }
            else if (local != null && playing)
            {
                targetCenter = local.transform.position;
                targetSize = m_Camera.orthographicSize;
            }
            else
            {
                // 타이틀/로비/결과 화면: 게임 중과 같은 구도로 방어 맵을 비추며 위아래로만 천천히 흔든다.
                var defense = MapArea.Find(MapId.Defense);
                targetCenter = defense != null ? defense.CameraCenter : Vector3.zero;
                targetCenter += new Vector3(0f, Mathf.Sin(Time.unscaledTime * 0.11f) * 0.5f * idleSwayAmount);
                targetSize = defense != null ? defense.CameraSize : m_Camera.orthographicSize;
            }

            targetSize = FitToAspect(targetSize);
            targetCenter.z = transform.position.z;
            if (m_SnapNextFrame)
            {
                transform.position = targetCenter;
                m_Camera.orthographicSize = targetSize;
                m_Velocity = Vector3.zero;
                m_SizeVelocity = 0f;
                m_SnapNextFrame = false;
                return;
            }
            transform.position = Vector3.SmoothDamp(transform.position, targetCenter, ref m_Velocity, moveSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            m_Camera.orthographicSize = Mathf.SmoothDamp(m_Camera.orthographicSize, targetSize, ref m_SizeVelocity, moveSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        }
    }
}
