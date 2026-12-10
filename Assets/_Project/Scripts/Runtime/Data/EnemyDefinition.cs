using UnityEngine;

namespace MonsterKitchen.Data
{
    public enum EnemyKind : byte
    {
        Normal,
        Rusher,
        Tank,
        Boss,
    }

    /// <summary>적(먹보몽) 한 종류의 능력치</summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Enemy Definition", fileName = "Enemy")]
    public class EnemyDefinition : ScriptableObject
    {
        public string displayName = "먹보몽";
        public EnemyKind kind;
        [Tooltip("속성 순서: 불, 물, 풀")]
        public Sprite[] spritesByElement = new Sprite[ElementChart.Count];

        [Min(1)] public float baseHp = 45f;
        [Tooltip("이동 속도(유닛/초)")]
        [Min(0.1f)] public float speed = 1.25f;
        [Tooltip("식당에 도착하면 깎는 체력")]
        [Min(1)] public int restaurantDamage = 1;
        [Tooltip("스프라이트 크기 배율")]
        [Min(0.2f)] public float scale = 1f;
        [Tooltip("묶기/감속 효과를 받는 비율(보스는 낮게)")]
        [Range(0f, 1f)] public float crowdControlResist;
        [Tooltip("0보다 크면 이 시간마다 속성이 바뀐다(보스)")]
        [Min(0)] public float elementCycleSeconds;

        public Sprite SpriteFor(Element element)
        {
            int index = (int)element;
            return spritesByElement != null && index < spritesByElement.Length ? spritesByElement[index] : null;
        }
    }
}
