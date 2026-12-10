using System.Collections;
using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using MonsterKitchen.Kitchen;
using MonsterKitchen.Player;
using UnityEngine;

namespace MonsterKitchen.Debugging
{
    /// <summary>
    /// 시연 영상 시나리오(-mkd-autotest demo, 보통 -mkd-record와 함께 실행). 사람이 보기 좋게 천천히 움직인다.
    /// 요리사 A(호스트)는 필드에서 몬스터를 소환·강화하고 스킬을 쓰며, 요리사 B(참가자)는 주방에서 요리해 납품하고 필드로 도우러도 간다.
    /// 장면마다 DemoRecorder.Beat로 표시를 남기면 Tools/DemoVideo/make_demo.py가 그 표시를 기준으로 영상을 편집한다.
    /// 영상 길이를 줄이려고 웨이브 2가 끝나면 음식 재고를 넣어 방어선을 채우고 마지막 보스 웨이브(20)로 건너뛰며,
    /// 보스 체력도 BossHpScale배로 줄인다(영상 자막에 밝힌다).
    /// </summary>
    public partial class AutoTestDriver
    {
        const float BossHpScale = 0.3f;

        static void Beat(string name) => DemoRecorder.Beat(name);

        static Vector2 SlotPos(int slot) => SlotAt(slot).transform.position;

        static Vector2 StandNear(int slot) => SlotPos(slot) + new Vector2(0.6f, -1.1f);

        static bool HasBuff(int slot, AllyMonster.BuffFlags flag)
        {
            // 참가자 쪽에서는 칸이 몬스터를 직접 들고 있지 않으므로 칸 번호로 찾는다.
            var ally = AllyMonster.Active.Find(a => a.SlotIndex.Value == slot);
            return ally != null && (ally.Buffs.Value & flag) != 0;
        }

        static Enemy Boss => Enemy.Active.Find(e => e.Kind.Value == EnemyKind.Boss);

        static bool BossAlive => Boss != null;

        static bool EnemyNear(Vector2 point, float radius) =>
            Enemy.Active.Exists(e => ((Vector2)e.transform.position - point).sqrMagnitude <= radius * radius);

        static int DishesByB => MatchStats.Instance.Record(1).Dishes;

        static IEnumerator SelectAndWait(int slot, float seconds)
        {
            DefenseController.Select(SlotAt(slot));
            yield return new WaitForSeconds(seconds);
        }

        IEnumerator ScenarioDemo()
        {
            // ---------------------------------------------------------------- 로비
            yield return WaitUntil("connected", () => Network.ConnectionManager.Instance.State == Network.ConnectionState.Connected
                && PlayerController.Local != null, 30f);
            PlayerController.Local.Input.Scripted = true;
            yield return WaitUntil("two players", () => PlayerController.All.Count == 2, 30f);
            Beat("lobby");
            yield return new WaitForSeconds(3f);
            if (!IsHost)
                PlayerController.Local.IsReady.Value = true;
            yield return new WaitForSeconds(1.5f);
            if (IsHost)
                PlayerController.Local.IsReady.Value = true;
            yield return WaitUntil("all ready", GameManager.AreAllPlayersReady, 15f);
            Beat("ready");
            yield return new WaitForSeconds(1.5f);
            if (IsHost)
                GameManager.Instance.RequestStartGameRpc();
            yield return WaitUntil("phase playing", () => GameManager.Instance.CurrentPhase == GamePhase.Playing, 15f);
            Beat("start");

            var waves = WaveManager.Instance;
            var team = TeamResources.Instance;
            var chat = Chat.ChatManager.Instance;
            var input = PlayerController.Local.Input;
            if (IsHost)
            {
                // 첫 요리가 끝날 때까지 정비 시간을 넉넉히 두고, A가 처음 쓸 불 음식을 조금 넣어 둔다.
                waves.ServerDebugJumpToWave(1, 45f);
                team.ServerAdd(Element.Fire, 2);
            }
            yield return new WaitForSeconds(2.5f);

            // ---------------------------------------------------------------- 정비 시간
            // A: 동굴 가까운 칸에 불 몬스터를 소환하고 B에게 불 음식을 부탁한다. B가 납품하면 Lv.2로 강화한다.
            // B: 매운 꼬치(고기 → 도마 손질 → 화로)를 만들어 납품한다.
            if (IsHost)
            {
                yield return WalkTo(StandNear(0), 0.2f, 10f);
                DefenseController.Select(SlotAt(0));
                Beat("a_select");
                yield return new WaitForSeconds(1.5f);
                DefenseController.RequestSummon(Element.Fire);
                yield return WaitUntil("demo summon fire", () => SlotAt(0).Level.Value == 1, 3f);
                Beat("a_summon");
                yield return new WaitForSeconds(1.2f);
                chat.Send("B야, 불 음식 하나만 부탁해!");
                Beat("a_chat");
                yield return WaitUntil("skewer delivered", () => DishesByB >= 1, 60f);
                yield return new WaitForSeconds(1.2f);
                yield return SelectAndWait(0, 0.8f);
                DefenseController.RequestUpgrade();
                yield return WaitUntil("demo upgrade Lv.2", () => SlotAt(0).Level.Value == 2, 3f);
                Beat("a_upgrade");
                yield return new WaitForSeconds(1.5f);
                DefenseController.Select(null);
            }
            else
            {
                yield return new WaitForSeconds(1f);
                yield return DemoSkewer("b1", "꼬치 굽는 중! 금방 보낼게");
            }
            yield return Sync("demo prep done", 120f);

            // 두 사람 모두 "바로 시작"을 누른다.
            yield return new WaitForSeconds(IsHost ? 0.4f : 1.2f);
            waves.RequestSkipPrepRpc();
            Beat(IsHost ? "a_skip" : "b_skip");
            yield return WaitUntil("wave 1 starts", () => waves.State.Value == WaveState.Active && waves.CurrentWave.Value == 1, 10f);
            Beat("wave1");

            // ---------------------------------------------------------------- 웨이브 1 (풀 적)
            // A: 다음 물 웨이브에 대비해 풀 음식을 부탁하고, 적이 나오면 Lv.3으로 진화시키고 Q 응원하기·E 다 같이 힘내!를 쓴다.
            // B: 새싹 샐러드(채소 2개 손질 → 접시)를 만들어 보낸다.
            if (IsHost)
            {
                StartCoroutine(HoldPrepAfterWave(1, 90f));
                yield return new WaitForSeconds(0.6f);
                chat.Send("다음은 물 웨이브래. 풀 음식 부탁해!");
                Beat("a_chat2");
                yield return WaitUntil("enemies out", () => Enemy.Active.Count > 0, 10f);
                yield return new WaitForSeconds(0.8f);
                yield return SelectAndWait(0, 0.6f);
                DefenseController.RequestUpgrade();
                yield return WaitUntil("demo evolve", () => SlotAt(0).Level.Value == 3 && SlotAt(0).Tier.Value == AllyTier.Evolved, 3f);
                Beat("a_evolve");
                yield return WaitUntil("enemy near slot 0", () => EnemyNear(SlotPos(0), 3f), 10f);
                yield return new WaitForSeconds(0.5f);
                DefenseController.Select(SlotAt(0));
                input.QueueSkill(1);
                yield return WaitUntil("demo focus", () => HasBuff(0, AllyMonster.BuffFlags.Focus), 3f);
                Beat("a_focus");
                yield return new WaitForSeconds(2.2f);
                input.QueueSkill(2);
                yield return WaitUntil("demo rally", () => HasBuff(0, AllyMonster.BuffFlags.Rally), 3f);
                Beat("a_rally");
                yield return new WaitForSeconds(1.5f);
                DefenseController.Select(null);
            }
            else
            {
                yield return new WaitForSeconds(2.2f);
                chat.Send("오케이, 새싹 샐러드 만들게!");
                Beat("b_chat2");
                yield return DemoSalad("b2");
            }
            yield return WaitUntil("wave 1 cleared", () => waves.CurrentWave.Value >= 2
                || (waves.State.Value == WaveState.Prep && waves.CurrentWave.Value == 1), 90f);
            Beat("clear1");

            // ---------------------------------------------------------------- 웨이브 2 정비 시간
            // A: 샐러드로 받은 풀 음식으로 길이 휘는 안쪽 칸에 풀 몬스터를 소환하고(물 적에게 2배) 남은 풀 음식으로 Lv.2까지 올린다.
            // B: 포털을 타고 필드로 와서 함께 막는다.
            if (IsHost)
            {
                yield return WaitUntil("salad delivered", () => DishesByB >= 2, 60f);
                yield return new WaitForSeconds(0.8f);
                yield return WalkTo(StandNear(2), 0.2f, 10f);
                yield return SelectAndWait(2, 0.8f);
                DefenseController.RequestSummon(Element.Grass);
                yield return WaitUntil("demo summon grass", () => SlotAt(2).Level.Value == 1, 3f);
                Beat("a_summon2");
                yield return new WaitForSeconds(1.2f);
                if (team.Stock.Value.Grass >= 1)
                {
                    DefenseController.RequestUpgrade();
                    yield return WaitUntil("demo grass Lv.2", () => SlotAt(2).Level.Value == 2, 3f);
                    Beat("a_upgrade2");
                    yield return new WaitForSeconds(1.2f);
                }
                DefenseController.Select(null);
                yield return WalkTo(StandNear(0), 0.2f, 10f);
            }
            else
            {
                yield return new WaitForSeconds(0.6f);
                chat.Send("샐러드 보냈어! 나도 필드로 갈게");
                Beat("b_chat3");
                yield return new WaitForSeconds(0.8f);
                // 납품대에서 포털로 곧장 가면 가운데 조리대에 걸리므로 아래로 돌아간다.
                yield return WalkTo((Vector2)KitchenOrigin + new Vector2(2.5f, -2.2f), 0.3f);
                yield return TravelToOtherMap();
                Beat("b_portal");
                yield return WalkTo(SlotPos(2) + new Vector2(-0.8f, -1.0f), 0.25f, 10f);
            }
            yield return Sync("demo wave 2 ready", 90f);
            yield return new WaitForSeconds(IsHost ? 0.8f : 1.4f);
            waves.RequestSkipPrepRpc();
            Beat(IsHost ? "a_skip2" : "b_skip2");
            yield return WaitUntil("wave 2 starts", () => waves.State.Value == WaveState.Active && waves.CurrentWave.Value == 2, 10f);
            Beat("wave2");

            // ---------------------------------------------------------------- 웨이브 2 (물 적)
            // A: 상성이 좋은 풀 몬스터에게 Q 응원하기. B: 필드에서 E 다 같이 힘내!
            if (IsHost)
            {
                StartCoroutine(HoldPrepAfterWave(2, 120f));
                yield return WaitUntil("enemy near slot 2", () => EnemyNear(SlotPos(2), 3.2f), 30f);
                DefenseController.Select(SlotAt(2));
                input.QueueSkill(1);
                yield return WaitUntil("demo focus grass", () => HasBuff(2, AllyMonster.BuffFlags.Focus), 3f);
                Beat("a_focus2");
                yield return new WaitForSeconds(1.5f);
                DefenseController.Select(null);
            }
            else
            {
                yield return WaitUntil("enemy near slot 2 (B)", () => EnemyNear(SlotPos(2), 3.2f), 30f);
                yield return new WaitForSeconds(1.2f);
                input.QueueSkill(2);
                yield return WaitUntil("demo rally by B", () => HasBuff(2, AllyMonster.BuffFlags.Rally), 3f);
                Beat("b_rally");
            }
            yield return WaitUntil("wave 2 cleared", () => waves.CurrentWave.Value >= 3
                || (waves.State.Value == WaveState.Prep && waves.CurrentWave.Value == 2), 120f);
            Beat("clear2");
            yield return Sync("demo wave 2 done", 90f);

            // ---------------------------------------------------------------- 빨리 감기 → 보스 웨이브
            // A: 칸을 모두 채우고 강화한 뒤 마지막 웨이브로 건너뛴다. 물 몬스터 하나는 Lv.4로 두고 물 음식은 5개만 남겨,
            //    보스전 도중 B가 보내는 해물 수프로 Lv.5를 만든다. B: 주방으로 돌아간다.
            if (IsHost)
            {
                yield return new WaitForSeconds(1f);
                Beat("ff");
                team.ServerAdd(Element.Fire, 40);
                team.ServerAdd(Element.Grass, 45);
                team.ServerAdd(Element.Water, 30);
                yield return new WaitForSeconds(0.8f);
                var plan = new[] { (1, Element.Water), (3, Element.Grass), (4, Element.Fire), (5, Element.Water), (6, Element.Grass), (7, Element.Fire) };
                foreach (var (slot, element) in plan)
                {
                    yield return SelectAndWait(slot, 0.25f);
                    DefenseController.RequestSummon(element);
                    yield return new WaitForSeconds(0.35f);
                }
                for (int slot = 0; slot < 8; slot++)
                {
                    int target = slot == 5 ? GameBalance.MaxLevel - 1 : GameBalance.MaxLevel;
                    yield return SelectAndWait(slot, 0.15f);
                    for (int i = 0; i < 4 && SlotAt(slot).Level.Value < target; i++)
                    {
                        DefenseController.RequestUpgrade();
                        yield return new WaitForSeconds(0.25f);
                    }
                }
                int extraWater = team.Stock.Value.Water - 5;
                if (extraWater > 0)
                    team.ServerTrySpend(Element.Water, extraWater);
                else if (extraWater < 0)
                    team.ServerAdd(Element.Water, -extraWater);
                yield return new WaitForSeconds(0.5f);
                Beat("ff_built");
                Log("Demo slots " + SlotSummary());
                yield return new WaitForSeconds(1.5f);
                DefenseController.Select(null);
                waves.ServerDebugJumpToWave(20, 5f);
                Beat("jump20");
                yield return WalkTo(StandNear(4), 0.25f, 10f);
            }
            else
            {
                yield return new WaitForSeconds(1.5f);
                chat.Send("나는 주방으로 돌아갈게!");
                yield return TravelToOtherMap();
                Beat("b_back");
            }

            yield return WaitUntil("wave 20 starts", () => waves.State.Value == WaveState.Active && waves.CurrentWave.Value == 20, 60f);
            Beat("wave20");
            if (IsHost)
                yield return DemoBossHost(team);
            else
                yield return DemoBossClient(chat);

            yield return WaitUntil("game over", () => GameManager.Instance.CurrentPhase == GamePhase.GameOver, 150f);
            Beat("result");
            Check("demo victory", GameManager.Instance.Victory.Value);
            yield return new WaitForSeconds(8f);
            Beat("end");
            if (DemoRecorder.Instance != null)
                yield return DemoRecorder.Instance.Finish();
        }

        /// <summary>보스전(A): 보스가 나오면 체력을 줄이고, Q·E를 쿨타임마다 쓰며, B의 수프가 오면 물 몬스터를 Lv.5로 만든다.</summary>
        IEnumerator DemoBossHost(TeamResources team)
        {
            var input = PlayerController.Local.Input;
            yield return WaitUntil("boss appears", () => BossAlive, 40f);
            var boss = Boss;
            if (boss != null)
            {
                boss.MaxHp.Value *= BossHpScale;
                boss.Hp.Value = boss.MaxHp.Value;
            }
            Beat("boss");
            yield return new WaitForSeconds(2.5f);

            float start = Time.time;
            float lastFocus = -99f;
            float lastRally = -99f;
            bool upgraded = false;
            while (BossAlive && Time.time - start < 120f)
            {
                boss = Boss;
                if (!upgraded && SlotAt(5).Level.Value == GameBalance.MaxLevel - 1 && team.Stock.Value.Water >= 6)
                {
                    yield return SelectAndWait(5, 0.7f);
                    DefenseController.RequestUpgrade();
                    yield return WaitUntil("boss-time upgrade", () => SlotAt(5).Level.Value == GameBalance.MaxLevel, 3f);
                    Beat("a_boss_upgrade");
                    upgraded = true;
                    Chat.ChatManager.Instance.Send("고마워! 물 몬스터 Lv.5 완성!");
                    yield return new WaitForSeconds(1.2f);
                    DefenseController.Select(null);
                    continue;
                }
                if (boss != null && Time.time - lastFocus > 16f)
                {
                    int nearest = NearestAllySlot(boss.transform.position);
                    if (nearest >= 0)
                    {
                        DefenseController.Select(SlotAt(nearest));
                        input.QueueSkill(1);
                        lastFocus = Time.time;
                        Beat("a_boss_focus");
                        yield return new WaitForSeconds(0.8f);
                        DefenseController.Select(null);
                    }
                }
                if (Time.time - lastRally > 26f)
                {
                    input.QueueSkill(2);
                    lastRally = Time.time;
                    Beat("a_boss_rally");
                }
                if (team.RestaurantHp.Value <= 6)
                    WaveManager.ServerDebugDefeatAll();
                yield return new WaitForSeconds(0.25f);
            }
            Beat(BossAlive ? "boss_timeout" : "boss_down");

            // 남은 졸개는 몬스터들이 처리하게 두고, 오래 걸리면 정리한다.
            start = Time.time;
            while (GameManager.Instance.CurrentPhase == GamePhase.Playing && Time.time - start < 60f)
            {
                yield return new WaitForSeconds(0.5f);
                if (Time.time - start > 20f || BossAlive)
                    WaveManager.ServerDebugDefeatAll();
            }
        }

        /// <summary>보스전(B): 보스가 나오면 해물 수프를 끓여 보내고, 게임이 끝날 때까지 꼬치를 굽는다.</summary>
        IEnumerator DemoBossClient(Chat.ChatManager chat)
        {
            yield return WaitUntil("boss announced", () => BossAlive, 60f);
            Beat("b_boss_seen");
            yield return new WaitForSeconds(0.8f);
            chat.Send("보스다! 물 음식 바로 보낼게");
            yield return UntilGameOver(DemoSoup("b3"));
            if (GameManager.Instance.CurrentPhase != GamePhase.Playing)
                yield break;
            chat.Send("수프 보냈어! 물 몬스터 강화해 줘");
            Beat("b_chat4");
            yield return UntilGameOver(DemoSkewer("b4", null));
        }

        static int NearestAllySlot(Vector2 point)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                if (SlotAt(i).IsEmpty || SlotAt(i).Ally == null)
                    continue;
                float distance = (SlotPos(i) - point).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>웨이브가 끝나 정비 시간이 되면 정비 시간을 늘린다(다음 장면을 준비하는 동안 다음 웨이브가 시작되지 않게).</summary>
        static IEnumerator HoldPrepAfterWave(int wave, float seconds)
        {
            var waves = WaveManager.Instance;
            while (!(waves.State.Value == WaveState.Prep && waves.CurrentWave.Value == wave))
            {
                if (waves.CurrentWave.Value > wave)
                    yield break;
                yield return null;
            }
            waves.ServerDebugJumpToWave(wave + 1, seconds);
        }

        /// <summary>게임이 끝나면(결과 화면) 하던 요리를 멈춘다. 요리 도중 게임이 끝나 기다림이 실패로 남지 않게 한다.</summary>
        IEnumerator UntilGameOver(IEnumerator routine)
        {
            bool done = false;
            var running = StartCoroutine(RunThen(routine, () => done = true));
            while (!done && GameManager.Instance.CurrentPhase == GamePhase.Playing)
                yield return null;
            if (done)
                yield break;
            StopCoroutine(running);
            PlayerController.Local.Input.ScriptedMove = Vector2.zero;
            PlayerController.Local.Input.ScriptedChop = false;
        }

        static IEnumerator RunThen(IEnumerator routine, System.Action then)
        {
            yield return routine;
            then();
        }

        /// <summary>매운 꼬치: 고기 상자 → 도마 손질 → 화로 4초 → 꺼내서 납품대. message가 있으면 화로에 올린 뒤 채팅을 보낸다.</summary>
        IEnumerator DemoSkewer(string tag, string message)
        {
            var up = Vector2.up;
            yield return UseStation(new Vector2(-6.5f, 2.25f), up);
            Beat(tag + "_meat");
            var board = StationAt(new Vector2(-2.5f, 2.9f));
            yield return UseStation(new Vector2(-2.5f, 2.25f), up);
            Beat(tag + "_chop");
            yield return ChopUntilDone(board, ItemType.ChoppedMeat);
            yield return UseStation(new Vector2(-2.5f, 2.25f), up);
            var grill = StationAt(new Vector2(2.5f, 2.9f));
            yield return UseStation(new Vector2(2.5f, 2.25f), up);
            Beat(tag + "_grill");
            if (message != null)
                Chat.ChatManager.Instance.Send(message);
            yield return WaitUntil("demo skewer cooked", () => grill.Item.Value == ItemType.Skewer, 8f);
            yield return new WaitForSeconds(0.3f);
            yield return UseStation(new Vector2(2.5f, 2.25f), up);
            Beat(tag + "_cooked");
            yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
            Beat(tag + "_deliver");
        }

        /// <summary>새싹 샐러드: 채소를 두 번 꺼내 도마에서 손질해 접시에 올리고, 완성된 샐러드를 납품대로.</summary>
        IEnumerator DemoSalad(string tag)
        {
            var up = Vector2.up;
            var board = StationAt(new Vector2(-1.5f, 2.9f));
            for (int i = 0; i < 2; i++)
            {
                yield return UseStation(new Vector2(-4.5f, 2.25f), up);
                if (i == 0)
                    Beat(tag + "_veg");
                yield return UseStation(new Vector2(-1.5f, 2.25f), up);
                if (i == 0)
                    Beat(tag + "_chop");
                yield return ChopUntilDone(board, ItemType.ChoppedVeg);
                yield return UseStation(new Vector2(-1.5f, 2.25f), up);
                yield return UseStation(new Vector2(-0.5f, 0.4f), Vector2.down);
                Beat(tag + (i == 0 ? "_plate1" : "_plate2"));
            }
            yield return UseStation(new Vector2(-0.5f, 0.4f), Vector2.down);
            Beat(tag + "_salad");
            yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
            Beat(tag + "_deliver");
        }

        /// <summary>해물 수프: 생선 상자 → 도마 손질 → 냄비 5초 → 꺼내서 납품대.</summary>
        IEnumerator DemoSoup(string tag)
        {
            var up = Vector2.up;
            yield return UseStation(new Vector2(-5.5f, 2.25f), up);
            Beat(tag + "_fish");
            var board = StationAt(new Vector2(-2.5f, 2.9f));
            yield return UseStation(new Vector2(-2.5f, 2.25f), up);
            yield return ChopUntilDone(board, ItemType.ChoppedFish);
            yield return UseStation(new Vector2(-2.5f, 2.25f), up);
            var pot = StationAt(new Vector2(3.5f, 2.9f));
            yield return UseStation(new Vector2(3.5f, 2.25f), up);
            Beat(tag + "_pot");
            yield return WaitUntil("demo soup cooked", () => pot.Item.Value == ItemType.Soup, 9f);
            yield return new WaitForSeconds(0.3f);
            yield return UseStation(new Vector2(3.5f, 2.25f), up);
            Beat(tag + "_cooked");
            yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
            Beat(tag + "_deliver");
        }
    }
}
