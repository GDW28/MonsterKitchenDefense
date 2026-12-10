using System.Collections.Generic;
using UnityEngine;

namespace MonsterKitchen.Data
{
    /// <summary>
    /// 게임에서 쓰는 모든 데이터 에셋을 한 곳에서 찾게 해 준다. GameManager가 들고 있다가 <see cref="Current"/>로 알린다.
    /// </summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public static GameDatabase Current { get; set; }

        public GameBalance balance;
        public Kitchen.ItemCatalog items;
        public List<AllyDefinition> allies = new();
        public List<EnemyDefinition> enemies = new();

        public AllyDefinition Ally(Element element, AllyTier tier)
        {
            foreach (var ally in allies)
            {
                if (ally != null && ally.element == element && ally.tier == tier)
                    return ally;
            }
            return null;
        }

        public EnemyDefinition Enemy(EnemyKind kind)
        {
            foreach (var enemy in enemies)
            {
                if (enemy != null && enemy.kind == kind)
                    return enemy;
            }
            return null;
        }
    }
}
