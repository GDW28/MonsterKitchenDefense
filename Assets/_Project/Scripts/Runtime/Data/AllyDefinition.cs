using UnityEngine;

namespace MonsterKitchen.Data
{
    public enum AllyTier : byte
    {
        None,
        Basic,
        Evolved,
    }

    public enum AttackStyle : byte
    {
        /// <summary>한 마리를 공격</summary>
        Single,
        /// <summary>맞은 곳 주변 적 모두에게 피해</summary>
        Splash,
    }

    /// <summary>아군 몬스터 한 종류의 능력치. 밸런스는 이 에셋 값을 고친다.</summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Ally Definition", fileName = "Ally")]
    public class AllyDefinition : ScriptableObject
    {
        public string displayName = "불꼬몽";
        [TextArea] public string description = "빠른 속도의 단일 공격";
        public Element element;
        public AllyTier tier = AllyTier.Basic;
        public Sprite sprite;
        [Tooltip("이 모습의 레벨별 그림(기본형: Lv1~2, 진화형: Lv3~5). 비어 있으면 sprite를 쓴다.")]
        public Sprite[] levelSprites;

        [Header("공격")]
        public AttackStyle style = AttackStyle.Single;
        [Min(0)] public float damage = 7f;
        [Tooltip("공격 사이 시간(초)")]
        [Min(0.05f)] public float attackInterval = 0.5f;
        [Tooltip("사거리(유닛)")]
        [Min(0.5f)] public float range = 2.9f;
        [Tooltip("투사체 속도(유닛/초). 맞기까지 걸리는 시간에 영향을 준다.")]
        [Min(1f)] public float projectileSpeed = 12f;
        [Tooltip("범위 공격 반경")]
        [Min(0)] public float splashRadius;

        [Header("상태 이상")]
        [Range(0f, 0.9f)] public float slowAmount;
        [Min(0)] public float slowSeconds;
        [Min(0)] public float rootSeconds;
        [Tooltip("묶기 범위(0이면 맞은 적만)")]
        [Min(0)] public float rootRadius;

        public float DamagePerSecond => damage / attackInterval;

        /// <summary>이 모습의 첫 레벨(기본형 1, 진화형 3)</summary>
        public int FirstLevel => tier == AllyTier.Evolved ? GameBalance.EvolveLevel : 1;

        /// <summary>강화 레벨에 맞는 그림(레벨마다 모습이 조금씩 달라진다)</summary>
        public Sprite SpriteAt(int level)
        {
            int index = level - FirstLevel;
            return levelSprites != null && index >= 0 && index < levelSprites.Length && levelSprites[index] != null ? levelSprites[index] : sprite;
        }
    }
}
