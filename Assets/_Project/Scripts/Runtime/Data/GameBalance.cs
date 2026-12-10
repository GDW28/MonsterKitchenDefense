using UnityEngine;

namespace MonsterKitchen.Data
{
    /// <summary>게임 전체 수치. 테스트하면서 이 에셋 값만 바꾸면 된다(기획서 9.3 밸런스 대응).</summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Game Balance", fileName = "GameBalance")]
    public class GameBalance : ScriptableObject
    {
        [Header("식당 / 자원")]
        [Min(1)] public int restaurantMaxHp = 20;
        [Tooltip("게임 시작 때 주는 음식(불, 물, 풀). 첫 정비 시간에 바로 몬스터를 놓아 볼 수 있게 한다.")]
        public Vector3Int startingFood = new(1, 1, 1);

        [Header("소환 / 강화 (레벨 1~5, 레벨 3에서 진화형으로 바뀐다)")]
        [Tooltip("그 레벨이 되는 데 드는 같은 속성 음식 수. [0]=소환, [2]=진화(기획서: 소환 1, 진화 2)")]
        public int[] levelCosts = { 1, 1, 2, 4, 6 };
        [Tooltip("레벨별 공격력 배율(그 모습의 기본 능력치 기준). 레벨 3은 진화형 기본값")]
        public float[] levelDamage = { 1f, 1.4f, 1f, 1.35f, 1.75f };
        [Tooltip("레벨별 사거리 배율")]
        public float[] levelRange = { 1f, 1.06f, 1f, 1.05f, 1.12f };

        [Header("플레이어 스킬 (방어 맵에 있을 때만)")]
        [Tooltip("Q 응원하기: 선택한 몬스터 공격력 배율")]
        [Min(1)] public float focusDamageMultiplier = 2f;
        [Min(0.5f)] public float focusSeconds = 6f;
        [Min(1)] public float focusCooldown = 15f;
        [Tooltip("E 다 같이 힘내!: 내 주변 반경")]
        [Min(0.5f)] public float rallyRadius = 3.5f;
        [Tooltip("E 다 같이 힘내!: 공격 속도 증가 비율(0.5 = 50% 빨라짐)")]
        [Min(0)] public float rallyAttackSpeedBonus = 0.5f;
        [Min(0.5f)] public float rallySeconds = 8f;
        [Min(1)] public float rallyCooldown = 25f;

        [Header("웨이브")]
        [Tooltip("웨이브 사이 정비 시간(초)")]
        [Min(1)] public float prepSeconds = 20f;
        [Tooltip("첫 웨이브 전 정비 시간(초)")]
        [Min(1)] public float firstPrepSeconds = 25f;
        [Tooltip("웨이브가 오를 때마다 적 체력이 늘어나는 비율")]
        [Min(0)] public float hpGrowthPerWave = 0.34f;
        [Tooltip("웨이브 표의 적 수에 곱하는 배율(보스 제외). 웨이브 표를 고치지 않고 전체 난이도를 조절한다.")]
        [Min(0.25f)] public float enemyCountScale = 1.35f;
        [Tooltip("러시 웨이브 동안 납품 보상 배율")]
        [Min(1)] public int rushRewardMultiplier = 2;

        [Header("이동")]
        [Min(0.5f)] public float playerMoveSpeed = 5f;

        [Header("주방 (기획서 6.1 ~ 6.4)")]
        [Tooltip("도마 손질 시간(초): 고기")]
        [Min(0.1f)] public float chopMeatSeconds = 2f;
        [Tooltip("도마 손질 시간(초): 생선")]
        [Min(0.1f)] public float chopFishSeconds = 2f;
        [Tooltip("도마 손질 시간(초): 채소")]
        [Min(0.1f)] public float chopVegSeconds = 1.5f;
        [Tooltip("화로에서 매운 꼬치 굽는 시간(초)")]
        [Min(0.1f)] public float grillSeconds = 4f;
        [Tooltip("냄비에서 해물 수프 끓이는 시간(초)")]
        [Min(0.1f)] public float potSeconds = 5f;
        [Tooltip("다 된 요리를 꺼내지 않으면 타기까지 걸리는 시간(초)")]
        [Min(0.5f)] public float burnSeconds = 5f;
        [Tooltip("새싹 샐러드 한 접시에 필요한 손질한 채소 수")]
        [Min(1)] public int saladVegCount = 2;
        [Tooltip("요리 하나를 납품하면 얻는 속성 음식 수")]
        [Min(1)] public int deliveryReward = 1;

        public float ChopSeconds(Kitchen.ItemType raw) => raw switch
        {
            Kitchen.ItemType.RawMeat => chopMeatSeconds,
            Kitchen.ItemType.RawFish => chopFishSeconds,
            _ => chopVegSeconds,
        };

        public float EnemyHpMultiplier(int wave) => 1f + hpGrowthPerWave * Mathf.Max(0, wave - 1);

        public const int MaxLevel = 5;
        public const int EvolveLevel = 3;

        /// <summary>빈 칸에 소환하는 비용</summary>
        public int SummonCost => CostToReach(1);

        /// <summary>level이 되는 데 드는 음식(1=소환)</summary>
        public int CostToReach(int level) => Pick(levelCosts, level, 1);
        public float DamageAt(int level) => Pick(levelDamage, level, 1f);
        public float RangeAt(int level) => Pick(levelRange, level, 1f);

        public static AllyTier TierOf(int level)
            => level <= 0 ? AllyTier.None : level < EvolveLevel ? AllyTier.Basic : AllyTier.Evolved;

        static T Pick<T>(T[] values, int level, T fallback)
        {
            int index = level - 1;
            return values != null && index >= 0 && index < values.Length ? values[index] : fallback;
        }
    }
}
