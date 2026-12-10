using System.Collections;
using System.IO;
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
        /// <summary>
        /// 캐릭터 움직임: 요리사·적 4종이 움직이는 메시로 그려지고, 불·물·풀 아군이 모두 공격 동작 → 발사 → 명중까지 이어지며 실제 피해가 들어간다.
        /// </summary>
        IEnumerator ScenarioAnimation()
        {
            yield return SetupGame();
            if (!IsHost)
                yield return TravelToOtherMap();
            yield return Sync("both on defense map");

            var local = PlayerController.Local;
            var rig = local.GetComponentInChildren<SpriteMotionRig>();
            Check("chef has animated mesh", rig != null && rig.AnimatedMesh != null);
            local.Input.ScriptedMove = Vector2.right;
            yield return new WaitForSeconds(0.25f);
            yield return WalkBurst("chefwalk", 10, 0.02f);
            local.Input.ScriptedMove = Vector2.zero;
            yield return new WaitForSeconds(0.2f);
            string expected = IsHost ? "chef_blue" : "chef_red";
            if (DirectionalSprites.Current != null) expected += "_side";
            Check("chef sprite", local.GetComponent<PlayerVisual>().Body.sprite.name == expected, expected);

            if (IsHost)
            {
                foreach (Element element in new[] { Element.Fire, Element.Water, Element.Grass })
                    TeamResources.Instance.ServerAdd(element, 50);
                for (int i = 0; i < 3; i++)
                {
                    DefenseController.Select(SlotAt(i));
                    DefenseController.RequestSummon((Element)i);
                    int slot = i;
                    yield return WaitUntil("summon element " + i, () => SlotAt(slot).Ally != null, 4f);
                    for (int level = 2; level <= GameBalance.MaxLevel; level++)
                    {
                        DefenseController.RequestUpgrade();
                        int target = level;
                        yield return WaitUntil($"upgrade {i} to {level}", () => SlotAt(slot).Level.Value == target, 4f);
                    }
                }
            }
            yield return WaitUntil("three max-level allies synced", () => AllyMonster.Active.Count >= 3 && SlotAt(2).Level.Value == GameBalance.MaxLevel, 15f);
            yield return new WaitForSeconds(1f);

            int[] fired = new int[3];
            int[] impacted = new int[3];
            void OnFired(AllyDefinition definition, Vector3 position) => fired[(int)definition.element]++;
            void OnImpacted(AllyDefinition definition, Vector3 position, float multiplier) => impacted[(int)definition.element]++;
            AllyVisual.Fired += OnFired;
            AllyVisual.Impacted += OnImpacted;
            try
            {
                yield return Sync("effects observers ready");
                if (IsHost)
                {
                    // 체력이 높은 적을 보내 세 아군 모두의 사거리를 지나가게 한다.
                    foreach (EnemyKind kind in new[] { EnemyKind.Normal, EnemyKind.Rusher, EnemyKind.Tank, EnemyKind.Boss })
                        DefenseDirector.Instance.ServerSpawnEnemy(kind, Element.Fire, 20);
                }
                yield return WaitUntil("four enemy rigs", () => Object.FindObjectsByType<EnemyVisual>().Length >= 4, 8f);
                yield return new WaitForSeconds(0.4f);
                foreach (var enemy in Enemy.Active)
                {
                    var enemyRig = enemy.GetComponentInChildren<SpriteMotionRig>();
                    Check("animated enemy " + enemy.Kind.Value, enemyRig != null && enemyRig.AnimatedMesh != null);
                }
                yield return Shot("new_units");

                yield return WaitUntil("all three elements fired and hit",
                    () => fired[0] > 0 && fired[1] > 0 && fired[2] > 0 && impacted[0] > 0 && impacted[1] > 0 && impacted[2] > 0, 65f);
                for (int i = 0; i < 3; i++)
                    Check("element effects " + (Element)i, fired[i] > 0 && impacted[i] > 0, $"fired={fired[i]} impacts={impacted[i]}");
                var boss = Enemy.Active.Find(e => e.Kind.Value == EnemyKind.Boss);
                Check("boss stays animated after element change", boss != null && boss.GetComponentInChildren<SpriteMotionRig>().SourceSprite != null);
                yield return Shot("element_attacks");
                Check("actual damage applied", MatchStats.Instance.EnemiesKilled.Value > 0 || Enemy.Active.Exists(e => e.Hp.Value < e.MaxHp.Value));
                yield return Sync("animation checks complete");
                if (IsHost)
                    WaveManager.ServerDebugDefeatAll();
            }
            finally
            {
                AllyVisual.Fired -= OnFired;
                AllyVisual.Impacted -= OnImpacted;
            }
        }

        /// <summary>
        /// 걷는 모습 영상(사람이 눈으로 확인하는 용도): 아군 없이 보스·탱커를 먼저 보내 길에 흩어 놓고,
        /// 호스트 요리사가 오른쪽으로 걸어갔다 돌아오기를 되풀이하는 동안 매 프레임을 찍는다(walk 폴더).
        /// 일반형·돌격형은 찍는 도중에 보내 동굴에서 튀어나오는 모습도 함께 담는다.
        /// </summary>
        IEnumerator ScenarioWalk()
        {
            yield return SetupGame();
            if (IsHost)
            {
                DefenseDirector.Instance.ServerSpawnEnemy(EnemyKind.Boss, Element.Fire, 1);
                yield return new WaitForSeconds(1.2f);
                DefenseDirector.Instance.ServerSpawnEnemy(EnemyKind.Tank, Element.Grass, 1);
                yield return new WaitForSeconds(2.5f);
                var stroll = StartCoroutine(Stroll(2.6f));
                StartCoroutine(SpawnAfter(0.5f, EnemyKind.Normal, Element.Water));
                StartCoroutine(SpawnAfter(2.5f, EnemyKind.Rusher, Element.Fire));
                yield return Record("walk", 8f, 30, 1920);
                StopCoroutine(stroll);
                PlayerController.Local.Input.ScriptedMove = Vector2.zero;
                Check("enemies walked", Enemy.Active.Count >= 4);
            }
            // 호스트가 한 프레임씩 찍는 동안 시간이 오래 걸리므로 넉넉히 기다린다.
            yield return Sync("walk video done", 300f);
            if (IsHost)
                WaveManager.ServerDebugDefeatAll();
        }

        static IEnumerator SpawnAfter(float seconds, EnemyKind kind, Element element)
        {
            yield return new WaitForSeconds(seconds);
            DefenseDirector.Instance.ServerSpawnEnemy(kind, element, 1);
        }

        /// <summary>제자리에서 오른쪽으로 distance만큼 걸어갔다 돌아오기를 멈출 때까지 되풀이한다(돌아올 곳을 정해 두어 포털 쪽으로 밀려나지 않는다).</summary>
        static IEnumerator Stroll(float distance)
        {
            Vector2 home = PlayerController.Local.transform.position;
            Vector2 away = home + Vector2.right * distance;
            while (true)
            {
                yield return WalkTo(away, 0.15f, 1.5f);
                yield return new WaitForSeconds(0.6f);
                yield return WalkTo(home, 0.15f, 1.5f);
                yield return new WaitForSeconds(0.6f);
            }
        }

        /// <summary>
        /// 동영상용으로 seconds초 동안 매 프레임을 찍어 name 폴더에 0000.jpg부터 저장한다.
        /// 한 장 찍는 데 실제 시간이 오래 걸려도 게임 시간은 프레임마다 1/fps초씩만 흐르게 해서(captureFramerate) 영상 속도가 실제 게임과 같다.
        /// 프레임마다 요리사·적의 발 위치와 그림 높이(찍은 그림 픽셀)를 track.txt에 남겨, 확대 영상에서 캐릭터를 따라가게 한다.
        /// </summary>
        IEnumerator Record(string name, float seconds, int fps, int width)
        {
            string dir = Path.Combine(m_ShotDir, name);
            Directory.CreateDirectory(dir);
            var camera = Camera.main;
            var track = new System.Text.StringBuilder();
            int frames = Mathf.RoundToInt(seconds * fps);
            Time.captureFramerate = fps;
            try
            {
                for (int i = 0; i < frames; i++)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    var texture = Capture(camera, width);
                    File.WriteAllBytes(Path.Combine(dir, $"{i:D4}.jpg"), texture.EncodeToJPG(92));
                    void Add(string label, Component character)
                    {
                        var rig = character.GetComponentInChildren<SpriteMotionRig>();
                        float height = rig != null && rig.SourceSprite != null ? rig.SourceSprite.bounds.size.y * rig.transform.lossyScale.y : 1f;
                        Vector3 foot = camera.WorldToViewportPoint(character.transform.position);
                        Vector3 top = camera.WorldToViewportPoint(character.transform.position + Vector3.up * height);
                        track.AppendLine($"{i} {label} {foot.x * texture.width:F1} {(1f - foot.y) * texture.height:F1} {(top.y - foot.y) * texture.height:F1}");
                    }
                    foreach (var player in PlayerController.All)
                        Add("chef" + player.PlayerIndex.Value, player);
                    foreach (var enemy in Enemy.Active)
                        Add($"{enemy.Kind.Value}_{enemy.NetworkObjectId}", enemy);
                    Destroy(texture);
                }
            }
            finally
            {
                Time.captureFramerate = 0;
            }
            File.WriteAllText(Path.Combine(dir, "track.txt"), track.ToString());
            Log($"Recorded {frames} frames to {dir}");
        }

        /// <summary>
        /// 걷는 모습을 연속으로 찍는다(사람이 눈으로 확인하는 용도). 찍을 때마다 요리사·적의 화면 위치(발 기준, 1280 너비 기준 픽셀)를 로그에 남긴다.
        /// </summary>
        IEnumerator WalkBurst(string name, int count, float interval)
        {
            var camera = Camera.main;
            for (int i = 0; i < count; i++)
            {
                var line = new System.Text.StringBuilder($"[Walk] {name}_{i}");
                void Add(string label, Vector3 world)
                {
                    var view = camera.WorldToViewportPoint(world);
                    line.Append($" {label}={Mathf.RoundToInt(view.x * 1280f)},{Mathf.RoundToInt((1f - view.y) * 1280f * Screen.height / Screen.width)}");
                }
                foreach (var player in PlayerController.All)
                    Add("chef" + player.PlayerIndex.Value, player.transform.position);
                foreach (var enemy in Enemy.Active)
                    Add(enemy.Kind.Value.ToString(), enemy.transform.position);
                Log(line.ToString());
                yield return Shot($"{name}_{i}");
                yield return new WaitForSeconds(interval);
            }
        }
    }
}
