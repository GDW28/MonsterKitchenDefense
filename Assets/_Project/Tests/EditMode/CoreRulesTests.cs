using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using MonsterKitchen.Network;
using NUnit.Framework;
using UnityEngine;

namespace MonsterKitchen.Tests
{
    /// <summary>기획서 규칙을 코드가 그대로 따르는지 확인한다.</summary>
    public class CoreRulesTests
    {
        // 기획서 3.5 상성표 (행: 아군, 열: 적) 불, 물, 풀
        static readonly float[,] Chart =
        {
            { 1f, 0.5f, 2f },
            { 2f, 1f, 0.5f },
            { 0.5f, 2f, 1f },
        };

        [Test]
        public void ElementChart_MatchesDesignTable()
        {
            for (int attacker = 0; attacker < 3; attacker++)
            {
                for (int defender = 0; defender < 3; defender++)
                {
                    Assert.AreEqual(Chart[attacker, defender], ElementChart.Multiplier((Element)attacker, (Element)defender),
                        $"{(Element)attacker} -> {(Element)defender}");
                }
            }
        }

        [Test]
        public void ElementChart_CounterIsStrongAgainstDefender()
        {
            foreach (Element defender in new[] { Element.Fire, Element.Water, Element.Grass })
            {
                var counter = ElementChart.CounterOf(defender);
                Assert.AreEqual(ElementChart.Strong, ElementChart.Multiplier(counter, defender));
                Assert.AreEqual(defender, ElementChart.StrongAgainst(counter));
            }
        }

        [Test]
        public void FoodStock_IndexerAndEquality()
        {
            var stock = new FoodStock(1, 2, 3);
            Assert.AreEqual(2, stock[Element.Water]);
            stock[Element.Grass] += 4;
            Assert.AreEqual(7, stock.Grass);
            Assert.AreEqual(10, stock.Total);
            Assert.AreEqual(new FoodStock(1, 2, 7), stock);
        }

        [Test]
        public void PathRoute_PositionsAlongSegments()
        {
            var go = new GameObject("route");
            try
            {
                var route = go.AddComponent<PathRoute>();
                var so = new UnityEditor.SerializedObject(route);
                var points = so.FindProperty("points");
                points.arraySize = 3;
                points.GetArrayElementAtIndex(0).vector3Value = new Vector3(0, 0);
                points.GetArrayElementAtIndex(1).vector3Value = new Vector3(4, 0);
                points.GetArrayElementAtIndex(2).vector3Value = new Vector3(4, 3);
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.AreEqual(7f, route.Length, 1e-4f);
                Assert.AreEqual(new Vector3(2, 0), route.PositionAt(2f));
                Assert.AreEqual(new Vector3(4, 1), route.PositionAt(5f));
                Assert.AreEqual(new Vector3(4, 3), route.PositionAt(100f));
                Assert.AreEqual(new Vector3(0, 0), route.PositionAt(-1f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PathRoute_LanesSpreadSidewaysButGatherAtEnds()
        {
            var go = new GameObject("route");
            try
            {
                var route = go.AddComponent<PathRoute>();
                var so = new UnityEditor.SerializedObject(route);
                var points = so.FindProperty("points");
                points.arraySize = 3;
                points.GetArrayElementAtIndex(0).vector3Value = new Vector3(0, 0);
                points.GetArrayElementAtIndex(1).vector3Value = new Vector3(4, 0);
                points.GetArrayElementAtIndex(2).vector3Value = new Vector3(4, 3);
                so.ApplyModifiedPropertiesWithoutUndo();

                float lane = PathRoute.MaxLane;
                // 동굴 입구와 식당 문 앞에서는 길 가운데로 모인다.
                Assert.AreEqual(route.PositionAt(0f), route.PositionAt(0f, lane));
                Assert.AreEqual(route.PositionAt(route.Length), route.PositionAt(route.Length, lane));
                // 곧은 구간 가운데에서는 진행 방향 왼쪽(+y)으로 lane만큼 비켜선다.
                var side = route.PositionAt(2f, lane) - route.PositionAt(2f);
                Assert.AreEqual(0f, side.x, 1e-4f);
                Assert.AreEqual(lane, side.y, 1e-4f);
                // 꺾이는 곳을 지나도 위치가 튀지 않는다.
                var previous = route.PositionAt(0f, lane);
                for (int step = 1; step <= 700; step++)
                {
                    var next = route.PositionAt(step * 0.01f, lane);
                    Assert.Less(Vector3.Distance(previous, next), 0.03f, $"jump at {step * 0.01f}");
                    previous = next;
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [TestCase("192.168.0.10", 7777, "192.168.0.10")]
        [TestCase("192.168.0.10", 7790, "192.168.0.10:7790")]
        public void ConnectionManager_HidesDefaultPort(string ip, int port, string expected)
        {
            string shown = ConnectionManager.FormatAddress(ip, (ushort)port);
            Assert.AreEqual(expected, shown);
            // 보이는 주소를 그대로 입력하면 같은 곳으로 접속한다.
            Assert.IsTrue(ConnectionManager.TryParseAddress(shown, LaunchArgs.DefaultPort, out var parsedIp, out var parsedPort));
            Assert.AreEqual(ip, parsedIp);
            Assert.AreEqual(port, parsedPort);
        }

        [TestCase("192.168.0.10", "192.168.0.10", 7777)]
        [TestCase("192.168.0.10:7790", "192.168.0.10", 7790)]
        [TestCase(" localhost ", "127.0.0.1", 7777)]
        public void ConnectionManager_ParsesAddresses(string input, string ip, int port)
        {
            Assert.IsTrue(ConnectionManager.TryParseAddress(input, 7777, out var parsedIp, out var parsedPort));
            Assert.AreEqual(ip, parsedIp);
            Assert.AreEqual(port, parsedPort);
        }

        [TestCase("")]
        [TestCase("abc")]
        [TestCase("1.2.3.4:notaport")]
        public void ConnectionManager_RejectsBadAddresses(string input)
        {
            Assert.IsFalse(ConnectionManager.TryParseAddress(input, 7777, out _, out _));
        }

        [Test]
        public void Balance_HpGrowsPerWave()
        {
            var balance = ScriptableObject.CreateInstance<GameBalance>();
            try
            {
                Assert.AreEqual(1f, balance.EnemyHpMultiplier(1), 1e-4f);
                Assert.Greater(balance.EnemyHpMultiplier(20), balance.EnemyHpMultiplier(10));
            }
            finally
            {
                Object.DestroyImmediate(balance);
            }
        }
    }
}
