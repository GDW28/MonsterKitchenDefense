using MonsterKitchen.Data;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 호스트에서 적과 아군을 생성하고, 게임을 다시 시작할 때 방어 맵을 깨끗하게 정리한다.
    /// </summary>
    public class DefenseDirector : MonoBehaviour
    {
        public static DefenseDirector Instance { get; private set; }

        [SerializeField] PathRoute route;
        [SerializeField] Enemy enemyPrefab;
        [SerializeField] AllyMonster allyPrefab;

        public PathRoute Route => route;

        void Awake()
        {
            Instance = this;
        }

        public Enemy ServerSpawnEnemy(EnemyKind kind, Element element, int wave, float pathOffset = 0f)
        {
            var database = GameDatabase.Current;
            var definition = database.Enemy(kind);
            float hp = definition.baseHp * database.balance.EnemyHpMultiplier(wave);
            var enemy = Instantiate(enemyPrefab, route.Start, Quaternion.identity);
            enemy.ServerInit(definition, element, hp, route);
            enemy.NetworkObject.Spawn(true);
            return enemy;
        }

        public AllyMonster ServerSpawnAlly(Element element, PlacementSlot slot)
        {
            var ally = Instantiate(allyPrefab, slot.transform.position + new Vector3(0f, 0.08f, 0f), Quaternion.identity);
            ally.ServerInit(element, slot.Index);
            ally.NetworkObject.Spawn(true);
            return ally;
        }

        /// <summary>남은 적과 아군을 모두 없애고 배치 칸을 비운다.</summary>
        public void ServerResetAll()
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer)
                return;
            CombatSystem.Clear();
            foreach (var player in Player.PlayerController.All)
            {
                if (player.TryGetComponent(out PlayerSkills skills) && skills.IsSpawned)
                    skills.ServerResetCooldowns();
            }
            for (int i = Enemy.Active.Count - 1; i >= 0; i--)
                Enemy.Active[i].ServerRemoveSilently();
            foreach (var slot in PlacementSlot.All)
                slot.ServerClear();
            for (int i = AllyMonster.Active.Count - 1; i >= 0; i--)
            {
                if (AllyMonster.Active[i].IsSpawned)
                    AllyMonster.Active[i].NetworkObject.Despawn();
            }
        }
    }
}
