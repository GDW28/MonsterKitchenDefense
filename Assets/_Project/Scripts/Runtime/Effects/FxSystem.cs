using System;
using System.Collections.Generic;
using MonsterKitchen.Data;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.Effects
{
    /// <summary>
    /// 화면 효과(투사체, 터짐, 연기, 범위 원, 떠오르는 글자). 각 PC에서 따로 재생되며 네트워크로 보내지 않는다.
    /// 오브젝트를 미리 만들어 두고 다시 쓴다.
    /// </summary>
    public partial class FxSystem : MonoBehaviour
    {
        const int MaxEffects = 384;

        static FxSystem s_Instance;

        [SerializeField] Sprite burst;
        [SerializeField] Sprite poof;
        [SerializeField] Sprite ring;
        [SerializeField] Sprite spark;
        [SerializeField] Sprite soft;
        [Tooltip("속성별 명중 그림(불 폭발, 물 파도, 풀 덩굴)")]
        [SerializeField] Sprite fireImpact;
        [SerializeField] Sprite waterImpact;
        [SerializeField] Sprite grassImpact;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Material popupMaterial;

        class Effect
        {
            public SpriteRenderer Renderer;
            public float Age;
            public float Duration;
            public Vector3 Velocity;
            public float StartScale;
            public float EndScale;
            public float Spin;
            public Color Color;
            public bool Fade;
            public bool Active;
            /// <summary>가로세로 배율(납작한 먼지, 길쭉한 물방울)</summary>
            public Vector2 Aspect = Vector2.one;
            /// <summary>아래로 끌어당기는 힘(튀는 물방울, 불티)</summary>
            public float Gravity;
        }

        class Projectile
        {
            public SpriteRenderer Renderer;
            public Vector3 From;
            public Transform Target;
            public Vector3 Fallback;
            public float Age;
            public float Duration;
            public float Arc;
            public Action<Vector3> OnArrive;
            public bool Active;
            /// <summary>속성 투사체: 날아가는 방향으로 돌고 꼬리 효과를 남긴다(ShootElement).</summary>
            public bool Elemental;
            public Element Element;
            public int Level;
            public float TrailTimer;
            public Vector3 LastPosition;
        }

        class Popup
        {
            public TextMeshPro Text;
            public float Age;
            public float Duration;
            public Vector3 Start;
            public bool Active;
        }

        readonly List<Effect> m_Effects = new();
        readonly List<Projectile> m_Projectiles = new();
        readonly List<Popup> m_Popups = new();

        void Awake()
        {
            s_Instance = this;
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        // ---------------------------------------------------------------- 공개 API

        public static void Burst(Vector3 position, Color color, float scale = 1f)
        {
            if (s_Instance == null) return;
            s_Instance.SpawnEffect(s_Instance.burst, position, color, 0.2f * scale, 1.1f * scale, 0.28f, Vector3.zero, UnityEngine.Random.Range(-180f, 180f));
            for (int i = 0; i < 6; i++)
            {
                float angle = i / 6f * Mathf.PI * 2f + UnityEngine.Random.value;
                var velocity = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * UnityEngine.Random.Range(1.5f, 3f) * scale;
                s_Instance.SpawnEffect(s_Instance.spark, position, color, 0.35f * scale, 0.05f, 0.4f, velocity, 360f);
            }
        }

        public static void Poof(Vector3 position, float scale = 1f)
        {
            if (s_Instance == null) return;
            s_Instance.SpawnEffect(s_Instance.poof, position, Color.white, 0.4f * scale, 1.2f * scale, 0.45f, Vector3.up * 0.6f, 40f);
        }

        /// <summary>반지름 radius까지 퍼지는 원(범위 공격 표시)</summary>
        public static void Ring(Vector3 position, Color color, float radius)
        {
            if (s_Instance == null) return;
            s_Instance.SpawnEffect(s_Instance.ring, position, color, radius * 0.6f, radius * 2f, 0.32f, Vector3.zero, 0f);
            s_Instance.SpawnEffect(s_Instance.soft, position, color.WithAlpha(0.45f), radius * 0.5f, radius * 1.8f, 0.25f, Vector3.zero, 0f);
        }

        public static void Glow(Vector3 position, Color color, float size, float duration = 0.5f)
        {
            if (s_Instance == null) return;
            s_Instance.SpawnEffect(s_Instance.soft, position, color, size * 0.4f, size, duration, Vector3.zero, 0f);
        }

        /// <summary>target을 따라가며 날아가는 투사체. 도착하면 onArrive(도착 위치)를 부른다.</summary>
        public static void Shoot(Sprite sprite, Vector3 from, Transform target, float duration, float arc, Action<Vector3> onArrive)
        {
            if (s_Instance == null)
            {
                onArrive?.Invoke(target != null ? target.position : from);
                return;
            }
            var p = s_Instance.GetProjectile();
            p.Renderer.sprite = sprite;
            p.Renderer.color = Color.white;
            p.Renderer.transform.localScale = Vector3.one;
            p.Renderer.transform.position = from;
            p.From = from;
            p.Target = target;
            p.Fallback = target != null ? target.position : from;
            p.Age = 0f;
            p.Duration = Mathf.Max(0.05f, duration);
            p.Arc = arc;
            p.OnArrive = onArrive;
            p.Active = true;
            p.Elemental = false;
            p.Renderer.gameObject.SetActive(true);
        }

        /// <summary>위로 떠오르며 사라지는 글자("2배!", "+1" 등)</summary>
        public static void Text(Vector3 position, string text, Color color, float size = 3f, float duration = 0.8f)
        {
            if (s_Instance == null) return;
            var popup = s_Instance.GetPopup();
            popup.Text.text = text;
            popup.Text.color = color;
            popup.Text.fontSize = size;
            popup.Start = position;
            popup.Age = 0f;
            popup.Duration = duration;
            popup.Active = true;
            popup.Text.transform.position = position;
            popup.Text.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- 내부

        Effect SpawnEffect(Sprite sprite, Vector3 position, Color color, float startScale, float endScale, float duration, Vector3 velocity, float spin)
        {
            if (sprite == null)
                return null;
            Effect effect = null;
            foreach (var e in m_Effects)
            {
                if (!e.Active)
                {
                    effect = e;
                    break;
                }
            }
            if (effect == null)
            {
                // 러시 때 효과가 몰려도 끝없이 늘지 않게 한다(넘치면 이번 효과는 건너뜀).
                if (m_Effects.Count >= MaxEffects)
                    return null;
                var go = new GameObject("Fx");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = Layers.SortEffects;
                effect = new Effect { Renderer = sr };
                m_Effects.Add(effect);
            }
            effect.Renderer.sprite = sprite;
            effect.Renderer.color = color;
            effect.Renderer.transform.position = position;
            effect.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            effect.Renderer.transform.localScale = Vector3.one * startScale;
            effect.Age = 0f;
            effect.Duration = Mathf.Max(0.02f, duration);
            effect.Velocity = velocity;
            effect.StartScale = startScale;
            effect.EndScale = endScale;
            effect.Spin = spin;
            effect.Color = color;
            effect.Fade = true;
            effect.Active = true;
            effect.Aspect = Vector2.one;
            effect.Gravity = 0f;
            effect.Renderer.gameObject.SetActive(true);
            return effect;
        }

        Projectile GetProjectile()
        {
            foreach (var p in m_Projectiles)
            {
                if (!p.Active)
                    return p;
            }
            var go = new GameObject("Projectile");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = Layers.SortEffects;
            sr.sortingOrder = 5;
            var projectile = new Projectile { Renderer = sr };
            m_Projectiles.Add(projectile);
            return projectile;
        }

        Popup GetPopup()
        {
            foreach (var p in m_Popups)
            {
                if (!p.Active)
                    return p;
            }
            var go = new GameObject("Popup");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = font;
            if (popupMaterial != null)
                tmp.fontSharedMaterial = popupMaterial;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(3f, 1f);
            go.GetComponent<MeshRenderer>().sortingLayerName = Layers.SortWorldUI;
            tmp.sortingOrder = 20;
            var popup = new Popup { Text = tmp };
            m_Popups.Add(popup);
            return popup;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            foreach (var e in m_Effects)
            {
                if (!e.Active)
                    continue;
                e.Age += dt;
                float t = e.Age / e.Duration;
                if (t >= 1f)
                {
                    e.Active = false;
                    e.Renderer.gameObject.SetActive(false);
                    continue;
                }
                float eased = 1f - (1f - t) * (1f - t);
                var tr = e.Renderer.transform;
                e.Velocity.y -= e.Gravity * dt;
                tr.position += e.Velocity * dt;
                tr.Rotate(0f, 0f, e.Spin * dt);
                float effectScale = Mathf.Lerp(e.StartScale, e.EndScale, eased);
                tr.localScale = new Vector3(effectScale * e.Aspect.x, effectScale * e.Aspect.y, 1f);
                if (e.Fade)
                    e.Renderer.color = e.Color.WithAlpha(e.Color.a * (1f - t * t));
            }

            foreach (var p in m_Projectiles)
            {
                if (!p.Active)
                    continue;
                if (p.Target != null && p.Target.gameObject.activeInHierarchy)
                    p.Fallback = p.Target.position + Vector3.up * 0.35f;
                p.Age += dt;
                float t = Mathf.Clamp01(p.Age / p.Duration);
                Vector3 position = Vector3.Lerp(p.From, p.Fallback, t);
                position.y += Mathf.Sin(t * Mathf.PI) * p.Arc;
                var tr = p.Renderer.transform;
                tr.position = position;
                if (p.Elemental)
                    UpdateElementProjectile(p, position, dt);
                else
                    tr.Rotate(0f, 0f, 540f * dt);
                if (t >= 1f)
                {
                    p.Active = false;
                    p.Renderer.gameObject.SetActive(false);
                    var arrive = p.OnArrive;
                    p.OnArrive = null;
                    arrive?.Invoke(p.Fallback);
                }
            }

            foreach (var popup in m_Popups)
            {
                if (!popup.Active)
                    continue;
                popup.Age += dt;
                float t = popup.Age / popup.Duration;
                if (t >= 1f)
                {
                    popup.Active = false;
                    popup.Text.gameObject.SetActive(false);
                    continue;
                }
                float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, (t - 0.15f) / 0.85f);
                popup.Text.transform.position = popup.Start + Vector3.up * (0.7f * (1f - (1f - t) * (1f - t)));
                popup.Text.transform.localScale = Vector3.one * pop;
                popup.Text.alpha = t > 0.6f ? 1f - (t - 0.6f) / 0.4f : 1f;
            }
        }
    }
}
