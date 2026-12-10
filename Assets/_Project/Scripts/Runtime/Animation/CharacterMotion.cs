using MonsterKitchen.Data;
using UnityEngine;

namespace MonsterKitchen.Animation
{
    /// <summary>걸음걸이 종류(보폭, 발 높이, 팔 흔들림, 몸 기울기가 다르다)</summary>
    public enum WalkStyle { Chef, Normal, Rusher, Tank, Boss }

    /// <summary>
    /// 한 순간의 자세. SpriteMotionRig가 이 값으로 그림의 발·팔·몸통을 움직인다.
    /// 이동량은 그림(캔버스) 높이에 대한 비율이라 그림 크기나 1유닛당 픽셀과 상관없다.
    /// </summary>
    public struct CharacterPose
    {
        // 걸음: 왼발/오른발 앞뒤(Step)와 들림(Lift), 팔 흔들림, 몸 흔들림·기울기·숨쉬기·눌림
        public float LeftStep, RightStep, LeftLift, RightLift;
        public float ArmSwing, BodyX, BodyY, Lean, Breath, Squash;
        // 옆모습에서는 화면 가로로, 정면·뒷면에서는 화면 세로로 발과 팔을 내딛는다.
        public Vector2 StepAxis, ArmAxis;
        // 공격: 힘 모으기(Windup) → 내지르기(Strike) → 되돌아오기(Recover). 레벨이 높으면 1보다 조금 크다.
        public float Windup, Strike, Recover;
        /// <summary>공격 방향(단위 벡터)</summary>
        public Vector2 Aim;
        /// <summary>속성마다 팔 동작이 다르다(불: 주먹 내지르기, 물: 팔 벌리기, 풀: 팔 들어 올리기).</summary>
        public Element Element;
    }

    /// <summary>
    /// 걷기·공격 자세 계산. 그림은 건드리지 않고 자세 값만 만든다(단위 테스트: CharacterMotionTests).
    /// </summary>
    public static class CharacterMotion
    {
        /// <summary>걸음 한 주기(왼발 + 오른발)에 나아가는 거리(유닛)</summary>
        public static float StrideLength(WalkStyle style) => style switch
        {
            WalkStyle.Chef => 1.8f,
            WalkStyle.Rusher => 0.86f,
            WalkStyle.Tank => 1.05f,
            WalkStyle.Boss => 1.18f,
            _ => 0.95f,
        };

        /// <summary>걸음 자세. phase는 걸음 주기(0~2π), weight는 걷는 정도(0이면 서서 숨쉬기만 한다).</summary>
        public static CharacterPose Walk(float phase, float weight, WalkStyle style, float time, WalkView view = WalkView.Side)
        {
            weight = Mathf.Clamp01(weight);
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);
            // 보폭, 발 높이, 위아래 출렁임, 팔 흔들림, 몸 기울기(그림이 보는 쪽으로 숙인다: 요리사는 오른쪽 +, 적은 왼쪽 -)
            float stride = 0.027f, lift = 0.031f, bob = 0.012f, arms = 0.025f, lean = -0.014f;
            switch (style)
            {
                case WalkStyle.Chef: stride = 0.041f; lift = 0.054f; bob = 0.017f; arms = 0.043f; lean = 0.021f; break;
                case WalkStyle.Rusher: stride = 0.043f; lift = 0.029f; bob = 0.011f; arms = 0.036f; lean = -0.053f; break;
                case WalkStyle.Tank: stride = 0.020f; lift = 0.020f; bob = 0.010f; arms = 0.013f; lean = -0.010f; break;
                case WalkStyle.Boss: stride = 0.016f; lift = 0.015f; bob = 0.007f; arms = 0.009f; lean = -0.008f; break;
            }
            bool side = view == WalkView.Side;
            Vector2 forward = side ? (style == WalkStyle.Chef ? Vector2.right : Vector2.left)
                : view == WalkView.Back ? Vector2.up * 0.55f : Vector2.down * 0.55f;
            return new CharacterPose
            {
                // 지면에 닿은 발은 몸의 진행 반대로 지나가고, 앞으로 돌아오는 발만 든다.
                LeftStep = c * stride * weight,
                RightStep = -c * stride * weight,
                LeftLift = Mathf.Max(0f, -s) * lift * weight,
                RightLift = Mathf.Max(0f, s) * lift * weight,
                StepAxis = forward,
                ArmAxis = side ? forward : Vector2.up * 0.45f,
                ArmSwing = -c * arms * weight,
                BodyX = s * (side ? 0.004f : 0.002f) * weight,
                // 한 걸음마다 한 번씩 출렁인다(걸음 주기의 두 배 빠르기).
                BodyY = (1f - Mathf.Cos(phase * 2f)) * 0.5f * bob * weight,
                Lean = side ? lean * weight : 0f,
                Breath = Mathf.Sin(time * 2.6f) * 0.008f * (1f - weight),
                Squash = -Mathf.Cos(phase * 2f) * 0.012f * weight,
            };
        }

        /// <summary>
        /// 공격 전에 힘을 모으는 시간(초). 공격이 빠르면(다 같이 힘내! 등) 공격 간격의 24%까지 줄인다.
        /// 호스트는 이 시간 + 투사체 비행 시간 뒤에 피해를 준다(AllyMonster).
        /// </summary>
        public static float WindupSeconds(Element element, float interval)
        {
            float seconds = element == Element.Fire ? 0.095f : element == Element.Water ? 0.135f : 0.115f;
            return Mathf.Min(seconds, Mathf.Max(0.008f, interval * 0.24f));
        }

        /// <summary>공격 동작 전체 길이. 다음 공격 전에 끝나도록 공격 간격의 88%(최대 0.44초)로 한다.</summary>
        public static float AttackDuration(float interval, float windup)
            => Mathf.Max(windup + 0.04f, Mathf.Min(0.44f, interval * 0.88f));

        /// <summary>공격 자세. elapsed는 공격을 시작한 뒤 지난 시간(동작이 끝나면 숨쉬기만 남는다).</summary>
        public static CharacterPose Attack(Element element, int level, float elapsed, float windup, float duration, Vector2 aim, float time)
        {
            var pose = new CharacterPose { Element = element, Aim = aim.normalized, Breath = Mathf.Sin(time * 2.5f) * 0.008f };
            if (elapsed < 0f || elapsed >= duration)
                return pose;
            // 레벨이 높을수록 동작이 조금 더 크다.
            float power = 1f + Mathf.Clamp(level - 1, 0, 4) * 0.055f;
            if (elapsed < windup)
            {
                pose.Windup = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(0.001f, windup)) * power;
                pose.Squash = 0.055f * pose.Windup;
            }
            else
            {
                float t = (elapsed - windup) / Mathf.Max(0.001f, duration - windup);
                pose.Strike = Mathf.Pow(1f - t, 3f) * power;
                pose.Recover = Mathf.Sin(t * Mathf.PI) * (1f - t) * power;
                pose.Squash = -0.045f * pose.Strike + 0.014f * pose.Recover;
            }
            return pose;
        }
    }

    /// <summary>
    /// 움직인 거리만큼 걸음을 진행한다: 빠르면 발걸음이 잦아지고, 멈추면 두 발을 부드럽게 내려놓는다.
    /// </summary>
    public sealed class WalkCycle
    {
        public float Phase { get; private set; }
        /// <summary>걷는 정도(0 = 서 있음, 1 = 걷는 중)</summary>
        public float Weight { get; private set; }

        public void Reset(float phase = 0f)
        {
            Phase = phase;
            Weight = 0f;
        }

        public CharacterPose Advance(float speed, float deltaTime, WalkStyle style, float time, bool rooted = false, WalkView view = WalkView.Side)
        {
            float dt = Mathf.Clamp(deltaTime, 0f, 0.1f);
            // 순간이동(포털, 스폰 직후)은 걸음으로 치지 않는다. 묶이면 바로 멈춘다.
            bool moving = !rooted && speed > 0.055f && speed < 18f;
            Weight = Mathf.MoveTowards(Weight, moving ? 1f : 0f, dt * (rooted ? 18f : 9f));
            if (moving)
                Phase = (Phase + Mathf.Min(speed, 8f) * dt / CharacterMotion.StrideLength(style) * Mathf.PI * 2f) % (Mathf.PI * 2f);
            return CharacterMotion.Walk(Phase, Weight, style, time, view);
        }
    }
}
