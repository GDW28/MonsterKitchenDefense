using System.Collections;
using MonsterKitchen.Animation;
using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using UnityEngine;

namespace MonsterKitchen.Debugging
{
    public partial class AutoTestDriver
    {
        /// <summary>두 PC에서 네 방향 이동·정지 방향 유지·적의 경로 회전·보스 속성 전환을 실제 게임으로 확인한다.</summary>
        IEnumerator ScenarioDirectional()
        {
            yield return SetupGame();
            var local = PlayerController.Local;
            var visual = local.GetComponent<PlayerVisual>();
            Vector2[] moves = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            FacingDirection[] directions = { FacingDirection.Up, FacingDirection.Right, FacingDirection.Down, FacingDirection.Left };
            for (int i = 0; i < moves.Length; i++)
            {
                yield return Sync("start " + directions[i]);
                Vector3 before = local.transform.position;
                yield return Hold(moves[i], .18f);
                yield return new WaitForSeconds(.35f);
                var expected = directions[i];
                Check("chef moved " + expected, (local.transform.position - before).magnitude > .25f);
                Check("chef faces " + expected, visual.Facing == expected, visual.Facing.ToString());
                var set = DirectionalSprites.Current.Chef(local.PlayerIndex.Value);
                var sprite = set.For(expected, out bool flip);
                Check("chef drawing " + expected, visual.Body.sprite == sprite && visual.Body.flipX == flip, visual.Body.sprite.name);
                yield return Sync("stopped " + expected);
                yield return new WaitForSeconds(.25f);
                Check("stopped facing " + expected, visual.Facing == expected);
                var remote = Remote().GetComponent<PlayerVisual>();
                Check("remote facing " + expected, remote.Facing == expected, remote.Facing.ToString());
                yield return Shot("direction_" + expected);
            }

            if (IsHost)
                foreach (EnemyKind kind in new[] { EnemyKind.Normal, EnemyKind.Rusher, EnemyKind.Tank, EnemyKind.Boss })
                    DefenseDirector.Instance.ServerSpawnEnemy(kind, Element.Fire, 1);
            yield return WaitUntil("four enemy kinds spawned", () => Enemy.Active.Count >= 4, 8f);
            int[] seen = new int[4];
            const int required = (1 << (int)FacingDirection.Right) | (1 << (int)FacingDirection.Down) | (1 << (int)FacingDirection.Up);
            int bossElements = 0;
            bool allSpritesCorrect = true;
            float deadline = Time.realtimeSinceStartup + 55f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForEndOfFrame();
                foreach (var enemy in Enemy.Active)
                {
                    var view = enemy.GetComponent<EnemyVisual>();
                    if (view == null || view.Body.sprite == null) continue;
                    int kind = (int)enemy.Kind.Value;
                    seen[kind] |= 1 << (int)view.Facing;
                    var set = DirectionalSprites.Current.Enemy(enemy.Kind.Value, enemy.ElementType.Value);
                    var expected = set.For(view.Facing, out bool flip);
                    allSpritesCorrect &= view.Body.sprite == expected && view.Body.flipX == flip;
                    if (enemy.Kind.Value == EnemyKind.Boss) bossElements |= 1 << (int)enemy.ElementType.Value;
                }
                if (seen[0] == required && seen[1] == required && seen[2] == required && seen[3] == required && bossElements == 7) break;
            }
            for (int i = 0; i < seen.Length; i++)
                Check("enemy turns " + (EnemyKind)i, (seen[i] & required) == required, "direction mask=" + seen[i]);
            Check("enemy directional palette stays correct", allSpritesCorrect);
            Check("boss cycles all three elements while turning", bossElements == 7);
            yield return Shot("enemy_turns");
            yield return Sync("direction checks complete");
            if (IsHost) WaveManager.ServerDebugDefeatAll();
        }
    }
}
