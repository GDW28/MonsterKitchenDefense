using System.Collections.Generic;
using MonsterKitchen.Player;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.World
{
    /// <summary>
    /// 두 맵을 잇는 포털. 위에 서서 F를 누르면 짝이 되는 포털 앞으로 이동한다(이동 처리는 <see cref="PlayerTravel"/>).
    /// </summary>
    public class Portal : MonoBehaviour
    {
        static readonly List<Portal> s_All = new();

        [SerializeField] MapId map;
        [SerializeField] Portal destination;
        [Tooltip("이 포털로 들어왔을 때 서게 되는 위치")]
        [SerializeField] Transform exitPoint;
        [SerializeField] float useRadius = 1.15f;

        [Header("연출")]
        [SerializeField] Transform ring;
        [SerializeField] float spinSpeed = -120f;
        [SerializeField] GameObject prompt;
        [SerializeField] TMP_Text promptLabel;

        Vector3 m_RingScale;
        Vector3 m_PromptScale;
        float m_PromptVisible;

        public MapId Map => map;
        public Portal Destination => destination;
        public Vector3 ExitPosition => exitPoint != null ? exitPoint.position : transform.position;

        void Awake()
        {
            if (ring != null)
                m_RingScale = ring.localScale;
            if (prompt != null)
            {
                m_PromptScale = prompt.transform.localScale;
                prompt.transform.localScale = Vector3.zero;
            }
            if (promptLabel != null && destination != null)
                promptLabel.text = $"<b>F</b>  {MapArea.DisplayName(destination.map)}으로";
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public bool InRange(Vector3 position)
        {
            Vector2 delta = position - transform.position;
            return delta.sqrMagnitude <= useRadius * useRadius;
        }

        public static Portal FindInRange(Vector3 position)
        {
            foreach (var portal in s_All)
            {
                if (portal.destination != null && portal.InRange(position))
                    return portal;
            }
            return null;
        }

        void Update()
        {
            if (ring != null)
            {
                ring.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
                float pulse = 1f + Mathf.Sin(Time.time * 3f) * 0.04f;
                ring.localScale = m_RingScale * pulse;
            }

            if (prompt == null)
                return;
            var local = PlayerController.Local;
            bool show = local != null && InRange(local.transform.position) && !local.IsMoveLocked;
            m_PromptVisible = Mathf.MoveTowards(m_PromptVisible, show ? 1f : 0f, Time.deltaTime * 6f);
            float eased = m_PromptVisible * m_PromptVisible * (3f - 2f * m_PromptVisible);
            prompt.transform.localScale = m_PromptScale * eased;
            float bob = Mathf.Sin(Time.time * 4f) * 0.04f;
            prompt.transform.localPosition = new Vector3(prompt.transform.localPosition.x, 2.0f + bob, 0f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 0.4f, 1f);
            Gizmos.DrawWireSphere(transform.position, useRadius);
            if (destination != null)
                Gizmos.DrawLine(transform.position, destination.transform.position);
        }
    }
}
