using System;
using MonsterKitchen.Data;
using UnityEngine;

namespace MonsterKitchen.Effects
{
    /// <summary>
    /// 캐릭터 움직임에 맞춘 효과: 발자국 먼지, 아군 공격(모으기 → 발사 → 속성 투사체 → 명중).
    /// </summary>
    public partial class FxSystem
    {
        // ---------------------------------------------------------------- 공개 API

        /// <summary>발밑에 납작하게 퍼지는 먼지. 걷는 방향의 반대쪽으로 흩어진다.</summary>
        public static void Footstep(Vector3 feet, Vector2 velocity, float size)
        {
            if (s_Instance == null) return;
            Vector3 drift = -(Vector3)velocity.normalized * 0.25f + Vector3.up * 0.08f;
            var dust = s_Instance.SpawnEffect(s_Instance.poof, feet, new Color(0.85f, 0.81f, 0.69f, 0.32f), size * 0.38f, size, 0.22f, drift, 0f);
            if (dust != null)
            {
                dust.Aspect = new Vector2(1f, 0.46f);
                dust.Renderer.transform.rotation = Quaternion.identity;
            }
        }

        /// <summary>공격 준비 시간(duration) 동안 손끝으로 빛이 모인다.</summary>
        public static void Charge(Element element, Vector3 position, float duration, int level)
        {
            if (s_Instance == null) return;
            Color color = ElementChart.Color(element);
            s_Instance.SpawnEffect(s_Instance.soft, position, color.WithAlpha(0.45f), 0.19f + 0.025f * level, 0.08f, duration, Vector3.zero, 0f);
            for (int i = 0; i < 3; i++)
            {
                float angle = i / 3f * Mathf.PI * 2f + Time.time;
                var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.19f;
                s_Instance.SpawnEffect(s_Instance.spark, position + offset, color, 0.08f, 0.025f, duration, -offset / Mathf.Max(0.02f, duration), 0f);
            }
        }

        /// <summary>발사 순간 aim 방향으로 짧게 터지는 빛</summary>
        public static void Release(Element element, Vector3 position, Vector2 aim, int level)
        {
            if (s_Instance == null) return;
            var flash = s_Instance.SpawnEffect(s_Instance.burst, position, ElementChart.Color(element), 0.1f, 0.23f + 0.025f * level, 0.12f, (Vector3)aim * 0.3f, 0f);
            if (flash != null)
            {
                flash.Aspect = new Vector2(1.45f, 0.65f);
                flash.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
            }
        }

        /// <summary>
        /// 속성 투사체. 레벨이 높을수록 크고, 날아가는 방향을 보며 꼬리를 남긴다.
        /// target이 사라지면 마지막 위치(처음에는 fallback)로 날아가 onArrive(도착 위치)를 부른다.
        /// </summary>
        public static void ShootElement(Sprite sprite, Element element, int level, Vector3 from, Transform target, Vector3 fallback,
            float duration, float arc, Action<Vector3> onArrive)
        {
            if (s_Instance == null)
            {
                onArrive?.Invoke(fallback);
                return;
            }
            var p = s_Instance.GetProjectile();
            p.Renderer.sprite = sprite;
            p.Renderer.color = Color.white;
            p.Renderer.transform.position = from;
            p.Renderer.transform.localScale = Vector3.one * (0.52f + Mathf.Clamp(level, 1, 5) * 0.08f);
            p.From = from;
            p.LastPosition = from;
            p.Target = target;
            p.Fallback = fallback;
            p.Age = 0f;
            p.Duration = Mathf.Max(0.02f, duration);
            p.Arc = arc;
            p.OnArrive = onArrive;
            p.Active = true;
            p.Elemental = true;
            p.Element = element;
            p.Level = level;
            p.TrailTimer = 0f;
            p.Renderer.gameObject.SetActive(true);
        }

        /// <summary>
        /// 명중 효과: 속성 그림(불 폭발, 물 파도, 풀 덩굴)과 튀는 조각.
        /// 범위 공격(splashRadius)이면 퍼지는 원, 묶기(rootRadius)면 덩굴이 한 번 더 감긴다.
        /// </summary>
        public static void ElementImpact(Element element, Vector3 position, int level, float splashRadius, float rootRadius)
        {
            if (s_Instance == null) return;
            s_Instance.Impact(element, position, level, splashRadius, rootRadius);
        }

        // ---------------------------------------------------------------- 내부

        void UpdateElementProjectile(Projectile p, Vector3 position, float dt)
        {
            Vector3 direction = position - p.LastPosition;
            if (direction.sqrMagnitude > 0.000001f)
            {
                // 물방울 그림은 위쪽이 진행 방향이라 90도 돌린다.
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                p.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, angle + (p.Element == Element.Water ? -90f : 0f));
            }
            p.LastPosition = position;

            p.TrailTimer -= dt;
            if (p.TrailTimer > 0f)
                return;
            p.TrailTimer = 0.045f;
            // 불티는 위로 오르고, 물방울은 아래로 떨어지고, 잎(풀)은 돈다.
            Color color = ElementChart.Color(p.Element);
            Vector3 drift = p.Element == Element.Fire ? Vector3.up * 0.18f : Vector3.down * 0.08f;
            var sprite = p.Element == Element.Grass ? spark : soft;
            var trail = SpawnEffect(sprite, position, color.WithAlpha(0.7f), 0.1f + 0.012f * p.Level, 0.025f, 0.16f, drift, p.Element == Element.Grass ? 180f : 0f);
            if (trail != null && p.Element == Element.Water)
                trail.Aspect = new Vector2(1f, 0.72f);
        }

        void Impact(Element element, Vector3 position, int level, float splashRadius, float rootRadius)
        {
            Color color = ElementChart.Color(element);
            float power = 0.42f + 0.045f * Mathf.Clamp(level, 1, 5);
            if (splashRadius > 0f)
                power = Mathf.Max(power, splashRadius * 0.72f);

            Sprite impact = element switch
            {
                Element.Fire => fireImpact,
                Element.Water => waterImpact,
                _ => grassImpact,
            };
            // 속성 그림이 없으면 기본 터짐 그림을 속성 색으로 칠해 쓴다.
            bool tinted = impact == null;
            if (tinted)
                impact = burst;
            var main = SpawnEffect(impact, position, tinted ? color : Color.white, power * 0.35f, power, element == Element.Grass ? 0.38f : 0.25f, Vector3.zero, 0f);
            if (main != null)
                main.Renderer.transform.rotation = Quaternion.identity;

            // 튀는 조각: 물방울은 무겁게 떨어지고, 잎은 천천히 돌며 날린다.
            int count = element == Element.Fire ? 5 : element == Element.Water ? 6 : 4;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + 0.5f) / count * Mathf.PI * 2f;
                var velocity = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f + 0.25f, 0f) * (1.1f + power);
                var piece = SpawnEffect(element == Element.Water ? soft : spark, position, Color.Lerp(color, Color.white, 0.22f),
                    0.14f + level * 0.012f, 0.02f, 0.27f + level * 0.018f, velocity, element == Element.Grass ? 240f : 70f);
                if (piece == null)
                    continue;
                piece.Gravity = element == Element.Water ? 3f : element == Element.Fire ? 1.8f : 0.5f;
                if (element == Element.Water)
                    piece.Aspect = new Vector2(0.7f, 1.25f);
                else if (element == Element.Grass)
                    piece.Aspect = new Vector2(0.65f, 1.4f);
            }

            if (splashRadius > 0f)
            {
                var wave = SpawnEffect(ring, position, color.WithAlpha(0.7f), splashRadius * 0.35f, splashRadius * 2f, 0.34f, Vector3.zero, 0f);
                if (wave != null)
                {
                    wave.Aspect = new Vector2(1f, 0.62f);
                    wave.Renderer.transform.rotation = Quaternion.identity;
                }
            }
            if (rootRadius > 0f)
            {
                var vines = SpawnEffect(impact, position, Color.white, 0.32f, Mathf.Max(0.6f, rootRadius), 0.58f, Vector3.zero, 0f);
                if (vines != null)
                    vines.Renderer.transform.rotation = Quaternion.identity;
            }
        }
    }
}
