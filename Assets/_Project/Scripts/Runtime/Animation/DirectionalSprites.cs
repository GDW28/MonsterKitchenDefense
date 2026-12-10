using System;
using MonsterKitchen.Data;
using UnityEngine;

namespace MonsterKitchen.Animation
{
    public enum FacingDirection { Down, Right, Up, Left }
    public enum WalkView { Side, Front, Back }

    /// <summary>정지·순간이동에서는 방향을 유지하고 대각선 경계에서는 작은 흔들림을 무시한다.</summary>
    public sealed class MovementFacing
    {
        public FacingDirection Direction { get; private set; }
        public WalkView View => Direction == FacingDirection.Up ? WalkView.Back
            : Direction == FacingDirection.Down ? WalkView.Front : WalkView.Side;

        public MovementFacing(FacingDirection initial = FacingDirection.Down) => Direction = initial;

        public FacingDirection Update(Vector2 velocity)
        {
            float speed = velocity.magnitude;
            if (speed < 0.055f || speed > 18f) return Direction;
            float x = Mathf.Abs(velocity.x), y = Mathf.Abs(velocity.y);
            bool horizontal = Direction == FacingDirection.Left || Direction == FacingDirection.Right;
            // 현재 축에서 15% 이상 벗어날 때 축을 바꿔, 대각선·네트워크 보간 경계의 깜박임을 막는다.
            if (horizontal ? y > x * 1.15f : x > y * 1.15f) horizontal = !horizontal;
            Direction = horizontal
                ? (velocity.x >= 0f ? FacingDirection.Right : FacingDirection.Left)
                : (velocity.y >= 0f ? FacingDirection.Up : FacingDirection.Down);
            return Direction;
        }
    }

    [Serializable]
    public sealed class DirectionalSpriteSet
    {
        public string key;
        public Sprite down;
        public Sprite up;
        public Sprite side;
        public bool sideFacesRight;

        public Sprite For(FacingDirection direction, out bool flipX)
        {
            flipX = false;
            if (direction == FacingDirection.Down) return down;
            if (direction == FacingDirection.Up) return up;
            flipX = (direction == FacingDirection.Right) != sideFacesRight;
            return side;
        }

        public void Apply(SpriteRenderer renderer, FacingDirection direction)
        {
            var sprite = For(direction, out bool flip);
            if (sprite != null) renderer.sprite = sprite;
            renderer.flipX = flip;
        }
    }

    /// <summary>요리사 2명과 적 4종×3속성의 방향별 그림. UI의 기존 정면 초상화는 별도로 유지한다.</summary>
    public sealed class DirectionalSprites : ScriptableObject
    {
        public DirectionalSpriteSet[] sets = Array.Empty<DirectionalSpriteSet>();
        static DirectionalSprites s_Current;
        public static DirectionalSprites Current => s_Current != null ? s_Current
            : s_Current = Resources.Load<DirectionalSprites>("DirectionalSprites");

        public DirectionalSpriteSet Find(string key)
        {
            foreach (var set in sets) if (set.key == key) return set;
            return null;
        }

        public DirectionalSpriteSet Chef(int index) => Find(index == 0 ? "chef_blue" : "chef_red");
        public DirectionalSpriteSet Enemy(EnemyKind kind, Element element)
            => Find("enemy_" + kind.ToString().ToLowerInvariant() + "_" + element.ToString().ToLowerInvariant());
    }
}
