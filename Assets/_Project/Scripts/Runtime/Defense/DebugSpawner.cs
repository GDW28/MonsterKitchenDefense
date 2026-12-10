using MonsterKitchen.Data;
using MonsterKitchen.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 개발용: 호스트가 F9를 누르면 시험용 적 무리를 보내고, F10을 누르면 음식을 3개씩 받는다.
    /// (에디터와 개발 빌드에서만 동작)
    /// </summary>
    public class DebugSpawner : MonoBehaviour
    {
        void Update()
        {
            if (!Debug.isDebugBuild)
                return;
            var net = NetworkManager.Singleton;
            var keyboard = Keyboard.current;
            if (net == null || !net.IsServer || keyboard == null || GameManager.Instance == null
                || GameManager.Instance.CurrentPhase != GamePhase.Playing)
                return;

            if (keyboard.f9Key.wasPressedThisFrame)
                SpawnTestGroup();
            if (keyboard.f10Key.wasPressedThisFrame)
            {
                foreach (Element element in new[] { Element.Fire, Element.Water, Element.Grass })
                    TeamResources.Instance.ServerAdd(element, 3);
            }
        }

        public static void SpawnTestGroup()
        {
            var director = DefenseDirector.Instance;
            director.StartCoroutine(SpawnRoutine(director));
        }

        static System.Collections.IEnumerator SpawnRoutine(DefenseDirector director)
        {
            var kinds = new[] { EnemyKind.Normal, EnemyKind.Normal, EnemyKind.Rusher, EnemyKind.Normal, EnemyKind.Tank, EnemyKind.Rusher };
            for (int i = 0; i < kinds.Length; i++)
            {
                director.ServerSpawnEnemy(kinds[i], (Element)(i % 3), 1);
                yield return new WaitForSeconds(0.9f);
            }
        }
    }
}
