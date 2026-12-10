using System.Collections;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using UnityEngine;

namespace MonsterKitchen.Debugging
{
    /// <summary>단계별 자동 테스트 시나리오</summary>
    public partial class AutoTestDriver
    {
        partial void RegisterStageScenarios()
        {
            Register("portal", ScenarioPortal);
            Register("defense", ScenarioDefense);
            Register("kitchen", ScenarioKitchen);
            Register("waves", ScenarioWaves);
            Register("evolve", ScenarioEvolve);
            Register("titles", ScenarioTitles);
            Register("gameover", ScenarioGameOver);
            Register("chat", ScenarioChat);
            Register("skills", ScenarioSkills);
            Register("minimap", ScenarioMinimap);
            Register("rejoin", ScenarioRejoin);
            Register("animation", ScenarioAnimation);
            Register("walk", ScenarioWalk);
            Register("directional", ScenarioDirectional);
            Register("demo", ScenarioDemo);
            Register("online", ScenarioOnline);
            Register("crash", ScenarioCrash);
            Register("crashback", ScenarioCrashBack);
            Register("rehost", ScenarioRehost);
        }

        /// <summary>기술 개선: 게임 중 연결이 끊긴 동료가 같은 주소(또는 참가 코드)로 다시 들어와 이어서 플레이한다.</summary>
        IEnumerator ScenarioRejoin()
        {
            yield return SetupGame();
            var game = Game.GameManager.Instance;
            if (IsHost)
            {
                yield return WaitUntil("teammate left", () => PlayerController.All.Count == 1, 20f);
                Check("game keeps running alone", game.CurrentPhase == Game.GamePhase.Playing);
                yield return WaitUntil("teammate rejoined", () => PlayerController.All.Count == 2, 30f);
                yield return new WaitForSeconds(1f);
                var mate = Remote();
                Check("rejoined player is B", mate != null && mate.PlayerIndex.Value == 1);
            }
            else
            {
                yield return new WaitForSeconds(1.5f);
                bool relay = Network.ConnectionManager.Instance.Mode == Network.ConnectionMode.Relay;
                string code = Network.ConnectionManager.Instance.JoinCode;
                var task = Network.ConnectionManager.Instance.LeaveAsync();
                yield return WaitUntil("left room", () => Network.ConnectionManager.Instance.State == Network.ConnectionState.Offline, 10f);
                yield return VoiceLeft();
                yield return new WaitForSeconds(2f);
                if (relay)
                    task = Network.ConnectionManager.Instance.JoinRelayAsync(code);
                else
                    Network.ConnectionManager.Instance.JoinDirect("127.0.0.1", LaunchArgs.Port);
                yield return WaitUntil("rejoined", () => Network.ConnectionManager.Instance.State == Network.ConnectionState.Connected
                    && PlayerController.Local != null && game.IsSpawned, 20f);
                PlayerController.Local.Input.Scripted = true;
                yield return new WaitForSeconds(1f);
                var local = PlayerController.Local;
                Check("still playing after rejoin", game.CurrentPhase == Game.GamePhase.Playing);
                Check("rejoined at kitchen start", local.GetComponent<PlayerTravel>().CurrentMap.Value == MapId.Kitchen, Pos(local));
                Check("in-game screen shown", IsActive("UI/Canvas/InGame"));
                yield return Shot("rejoined");
            }
            yield return Sync("after rejoin");
            yield return VoiceTogether();
        }

        /// <summary>추가 기능: 주방에서만 미니맵이 보이고 방어 맵 상황(적, 식당 피해)을 비춘다.</summary>
        IEnumerator ScenarioMinimap()
        {
            yield return SetupGame();
            bool MinimapShown() => IsActive("UI/Canvas/InGame/Minimap/Frame");
            if (IsHost)
            {
                Check("no minimap in defense", !MinimapShown());
                Defense.DebugSpawner.SpawnTestGroup();
            }
            else
            {
                yield return WaitUntil("minimap in kitchen", MinimapShown, 3f);
            }
            yield return WaitUntil("enemies walking", () => Defense.Enemy.Active.Count >= 3, 10f);
            yield return new WaitForSeconds(3f);
            if (IsHost)
                Game.TeamResources.Instance.ServerDamageRestaurant(1);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("minimap");
            yield return Sync("minimap seen");
            if (!IsHost)
            {
                yield return TravelToOtherMap();
                yield return new WaitForSeconds(0.5f);
                Check("minimap hidden in defense", !MinimapShown());
            }
            if (IsHost)
                Game.WaveManager.ServerDebugDefeatAll();
        }

        /// <summary>추가 기능: Lv.5까지 강화(비용 확인), Q 응원하기(공격력 2배), E 다 같이 힘내!(주변), 재사용 시간 동기화</summary>
        IEnumerator ScenarioSkills()
        {
            yield return SetupGame();
            var team = Game.TeamResources.Instance;
            var balance = Data.GameDatabase.Current.balance;

            if (IsHost)
            {
                team.ServerAdd(Data.Element.Fire, 20);
                team.ServerAdd(Data.Element.Water, 5);
                yield return new WaitForSeconds(0.3f);
                int before = team.Stock.Value.Fire;
                Defense.DefenseController.Select(SlotAt(0));
                Defense.DefenseController.RequestSummon(Data.Element.Fire);
                yield return WaitUntil("summon Lv.1", () => SlotAt(0).Level.Value == 1, 3f);
                for (int level = 2; level <= Data.GameBalance.MaxLevel; level++)
                {
                    int target = level;
                    Defense.DefenseController.RequestUpgrade();
                    yield return WaitUntil($"upgrade Lv.{level}", () => SlotAt(0).Level.Value == target, 3f);
                }
                int expected = 0;
                for (int level = 1; level <= Data.GameBalance.MaxLevel; level++)
                    expected += balance.CostToReach(level);
                Check("Lv.5 total cost", before - team.Stock.Value.Fire == expected, $"spent={before - team.Stock.Value.Fire} expected={expected}");
                Check("Lv.5 is evolved form", SlotAt(0).Tier.Value == Data.AllyTier.Evolved);
                Defense.DefenseController.RequestUpgrade();
                yield return new WaitForSeconds(0.5f);
                Check("no upgrade past max", SlotAt(0).Level.Value == Data.GameBalance.MaxLevel);

                // 두 번째 몬스터는 시작 위치에서 먼 칸에 둔다(멀리서 E를 누르면 거절되는지 보려고).
                Defense.DefenseController.Select(SlotAt(4));
                Defense.DefenseController.RequestSummon(Data.Element.Water);
                yield return WaitUntil("second ally", () => SlotAt(4).Level.Value == 1, 3f);

                // Q 응원하기: 선택한 몬스터 공격력 2배
                var ally = SlotAt(0).Ally;
                float baseDamage = ally.CurrentDamage;
                Defense.DefenseController.Select(SlotAt(0));
                PlayerController.Local.Input.QueueSkill(1);
                yield return WaitUntil("focus buff on", () => (ally.Buffs.Value & Defense.AllyMonster.BuffFlags.Focus) != 0, 3f);
                Check("focus doubles damage", Mathf.Abs(ally.CurrentDamage - baseDamage * balance.focusDamageMultiplier) < 0.01f,
                    $"{baseDamage} -> {ally.CurrentDamage}");

                // E 다 같이 힘내!: 몬스터에서 멀면 거절, 가까이 가면 주변 모두에게
                var skills = PlayerController.Local.GetComponent<Defense.PlayerSkills>();
                PlayerController.Local.Input.QueueSkill(2);
                yield return new WaitForSeconds(0.8f);
                Check("rally needs nearby allies", skills.SecondsUntilReady(Defense.SkillKind.Rally) <= 0.05f);
                yield return WalkTo((Vector2)SlotAt(0).transform.position + new Vector2(0.6f, -1.1f), 0.3f, 10f);
                PlayerController.Local.Input.QueueSkill(2);
                yield return WaitUntil("rally buff on", () => (ally.Buffs.Value & Defense.AllyMonster.BuffFlags.Rally) != 0, 3f);
                Check("rally cooldown started", skills.SecondsUntilReady(Defense.SkillKind.Rally) > balance.rallyCooldown - 2f);
                yield return Shot("skills");

                // 스킬 버튼에 마우스를 올리면 설명 풍선이 뜨고(숫자는 밸런스 값), 내리면 사라진다.
                var hover = GameObject.Find("UI/Canvas/InGame/SkillBar/Row/QSkill").GetComponent<UI.PointerHover>();
                hover.OnPointerEnter(null);
                yield return null;
                yield return null;
                var tip = GameObject.Find("UI/Canvas/InGame/SkillBar/Row/Tooltip");
                string tipBody = tip != null ? tip.transform.Find("Body").GetComponent<TMPro.TMP_Text>().text : "";
                Check("skill tooltip on hover", tip != null && tipBody.Contains($"{balance.focusSeconds:0.#}초"), tipBody);
                yield return Shot("skill_tooltip");
                hover.OnPointerExit(null);
                yield return null;
                Check("skill tooltip hides", tip != null && !tip.activeInHierarchy);
            }
            yield return Sync("skills used");

            // 상대 화면에도 레벨, 버프, 재사용 시간이 보인다.
            var host = PlayerController.FindByIndex(0).GetComponent<Defense.PlayerSkills>();
            Check("level synced", SlotSummary() == "F5,-,-,-,W1,-,-,-", SlotSummary());
            Check("cooldown synced", host.SecondsUntilReady(Defense.SkillKind.Focus) > 1f && host.SecondsUntilReady(Defense.SkillKind.Rally) > 1f);
            var focusedAlly = Defense.AllyMonster.Active.Find(a => a.SlotIndex.Value == 0);
            Check("buff synced", focusedAlly != null && (focusedAlly.Buffs.Value & Defense.AllyMonster.BuffFlags.Rally) != 0);
            // 레벨마다 모습이 바뀐다: Lv.5 그림이 보여야 한다.
            string bodySprite = null;
            if (focusedAlly != null)
            {
                foreach (var renderer in focusedAlly.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (renderer.gameObject.name == "Body")
                        bodySprite = renderer.sprite != null ? renderer.sprite.name : "none";
                }
            }
            Check("level sprite", bodySprite == "ally_fire_lv5", bodySprite);

            if (!IsHost)
            {
                // 주방에 있는 요리사는 스킬을 쓸 수 없다.
                var mine = PlayerController.Local.GetComponent<Defense.PlayerSkills>();
                PlayerController.Local.Input.QueueSkill(2);
                yield return new WaitForSeconds(0.5f);
                Check("no skills in kitchen", mine.SecondsUntilReady(Defense.SkillKind.Rally) <= 0.05f);
            }
        }

        /// <summary>9단계: 텍스트 채팅 왕복, 서식 태그 차단, 채팅창 표시, 음성 채팅 상태</summary>
        IEnumerator ScenarioChat()
        {
            var received = new System.Collections.Generic.List<Chat.ChatLine>();
            System.Action<Chat.ChatLine> record = line => received.Add(line);
            Chat.ChatManager.LineAdded += record;
            try
            {
                yield return SetupGame();
                var chat = Chat.ChatManager.Instance;
                Check("voice channel assigned", !string.IsNullOrEmpty(chat.VoiceChannelName), chat.VoiceChannelName);
                yield return new WaitForSeconds(1f);
                var voice = Chat.VoiceChat.Instance;
                Log($"Voice status: {voice.Status} ({UI.SettingsScreen.VoiceStatusProvider?.Invoke()})");
                Check("voice falls back without UGS", Network.UgsAuth.IsProjectLinked || voice.Status == Chat.VoiceChat.State.Unavailable,
                    voice.Status.ToString());

                if (IsHost)
                    chat.Send("러시 온다, 주방으로 와!");
                yield return WaitUntil("host message delivered", () => received.Exists(l => l.PlayerIndex == 0 && l.Text.Contains("러시 온다")), 5f);
                yield return Sync("first message");

                if (!IsHost)
                    chat.Send("<color=red>알겠어</color> 바로 갈게");
                yield return WaitUntil("client message delivered", () => received.Exists(l => l.PlayerIndex == 1 && l.Text.Contains("바로 갈게")), 5f);
                var fromClient = received.Find(l => l.PlayerIndex == 1);
                Check("rich text blocked", !fromClient.Text.Contains("<"), fromClient.Text);

                var panelLine = GameObject.Find("UI/Canvas/InGame/Chat/Area/Lines/Line4").GetComponent<TMPro.TMP_Text>();
                Check("chat window shows latest", panelLine.text.Contains("바로 갈게"), panelLine.text);
                Check("long text trimmed", Chat.ChatManager.Sanitize(new string('가', 200)).Length == Chat.ChatManager.MaxLength);
                yield return new WaitForSeconds(0.5f);
                yield return Shot("chat");
            }
            finally
            {
                Chat.ChatManager.LineAdded -= record;
            }
        }

        static UI.UIManager Ui => Object.FindAnyObjectByType<UI.UIManager>();

        static bool IsActive(string path)
        {
            var go = GameObject.Find(path);
            return go != null && go.activeInHierarchy;
        }

        /// <summary>8단계(혼자 실행): 타이틀 → 게임 방법 → 설정 → 로비 접속 화면</summary>
        IEnumerator ScenarioTitles()
        {
            yield return new WaitForSeconds(1.5f);
            Check("title visible", IsActive("UI/Canvas/Title"));
            Check("no credit line", GameObject.Find("UI/Canvas/Title/Credit") == null);
            yield return Shot("title");
            Ui.SetHelpOpen(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("help");
            Ui.SetHelpOpen(false);
            Ui.SetSettingsOpen(true);
            yield return new WaitForSeconds(0.5f);
            Check("settings visible", Ui.SettingsOpen);
            // 설정 창 옆으로 큰 제목 글자가 삐져나오지 않게 제목과 메뉴는 숨는다.
            Check("title hidden behind settings", !IsActive("UI/Canvas/Title/Logo") && !IsActive("UI/Canvas/Title/Menu"));
            yield return Shot("settings");
            Ui.SetSettingsOpen(false);
            GameObject.Find("UI/Canvas/Title/Menu/StartButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSeconds(0.6f);
            Check("lobby connect visible", IsActive("UI/Canvas/Lobby/Card/ConnectPanel"));
            // 접속 패널의 글과 참가 줄이 패널 너비(900)를 쓴다(좁게 접히지 않는다).
            var header = (RectTransform)GameObject.Find("UI/Canvas/Lobby/Card/ConnectPanel/Header").transform;
            var joinRow = (RectTransform)GameObject.Find("UI/Canvas/Lobby/Card/ConnectPanel/JoinRow").transform;
            var codeInput = (RectTransform)joinRow.Find("CodeInput");
            Check("lobby rows use full width", header.rect.width >= 800f && joinRow.rect.width >= 800f && codeInput.rect.width >= 500f,
                $"header={header.rect.width:F0} row={joinRow.rect.width:F0} input={codeInput.rect.width:F0}");
            yield return Shot("lobby_connect");
        }

        /// <summary>8단계: 패배 → 결과 화면 → 다시 하기 → 클리어 → 로비로 돌아가기</summary>
        IEnumerator ScenarioGameOver()
        {
            yield return SetupGame();
            var game = Game.GameManager.Instance;
            var team = Game.TeamResources.Instance;
            var waves = Game.WaveManager.Instance;

            if (IsHost)
            {
                yield return new WaitForSeconds(1f);
                waves.RequestSkipPrepRpc();
            }
            else
            {
                yield return new WaitForSeconds(1f);
                waves.RequestSkipPrepRpc();
            }
            yield return WaitUntil("wave running", () => waves.State.Value == Game.WaveState.Active, 10f);
            yield return new WaitForSeconds(3f);
            if (IsHost)
                team.ServerDamageRestaurant(team.RestaurantHp.Value);

            yield return WaitUntil("game over (defeat)", () => game.CurrentPhase == Game.GamePhase.GameOver, 10f);
            Check("defeat result", !game.Victory.Value);
            yield return new WaitForSeconds(1.2f);
            Check("result screen visible", IsActive("UI/Canvas/GameOver/Card"));
            yield return Shot("gameover");
            yield return Sync("saw defeat");

            if (IsHost)
                game.RequestRestartRpc();
            yield return WaitUntil("restarted", () => game.CurrentPhase == Game.GamePhase.Playing, 10f);
            yield return new WaitForSeconds(0.5f);
            Check("restart reset", team.RestaurantHp.Value == team.RestaurantMaxHp.Value && waves.CurrentWave.Value == 0
                && waves.State.Value == Game.WaveState.Prep, $"hp={team.RestaurantHp.Value} wave={waves.CurrentWave.Value}");
            yield return Sync("restarted");

            if (IsHost)
                game.ServerEndGame(true);
            yield return WaitUntil("game over (clear)", () => game.CurrentPhase == Game.GamePhase.GameOver && game.Victory.Value, 10f);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("clear");
            yield return Sync("saw clear");

            if (IsHost)
                game.RequestReturnToLobbyRpc();
            yield return WaitUntil("back to lobby", () => game.CurrentPhase == Game.GamePhase.Lobby, 10f);
            yield return WaitUntil("ready reset", () => !PlayerController.Local.IsReady.Value, 5f);
            yield return new WaitForSeconds(0.8f);
            Check("lobby room visible", IsActive("UI/Canvas/Lobby/Card/RoomPanel"));
            yield return Shot("lobby_room");
            // 다음 시나리오 종료 동기화를 위해 준비 표시를 다시 올려 둔다.
            PlayerController.Local.IsReady.Value = true;
        }

        /// <summary>7단계: 세 속성 모두 진화 → 감속/묶기/범위 공격 확인 → 보스 속성 변화와 보스 체력바</summary>
        IEnumerator ScenarioEvolve()
        {
            bool rootSeen = false, slowSeen = false;
            var watch = StartCoroutine(WatchStatus(() => rootSeen = true, () => slowSeen = true));
            yield return SetupGame();
            var team = Game.TeamResources.Instance;

            if (IsHost)
            {
                foreach (var element in new[] { Data.Element.Fire, Data.Element.Water, Data.Element.Grass })
                    team.ServerAdd(element, 10);
                yield return new WaitForSeconds(0.3f);
                var plan = new[] { (2, Data.Element.Fire), (0, Data.Element.Water), (3, Data.Element.Grass) };
                foreach (var (slot, element) in plan)
                {
                    Defense.DefenseController.Select(SlotAt(slot));
                    Defense.DefenseController.RequestSummon(element);
                    yield return WaitUntil($"summon {element}", () => SlotAt(slot).Tier.Value == Data.AllyTier.Basic, 3f);
                    // 같은 속성 키 = 한 단계 강화(Lv.3에서 진화)
                    Defense.DefenseController.UseElement(element);
                    yield return WaitUntil($"upgrade {element}", () => SlotAt(slot).Level.Value == 2, 3f);
                    Defense.DefenseController.UseElement(element);
                    yield return WaitUntil($"evolve {element}", () => SlotAt(slot).Tier.Value == Data.AllyTier.Evolved, 3f);
                }
                Defense.DefenseController.Select(null);
                Defense.DebugSpawner.SpawnTestGroup();
                yield return new WaitForSeconds(6f);
                Defense.DebugSpawner.SpawnTestGroup();
                yield return new WaitForSeconds(4f);
                yield return Shot("evolved_fight");
            }

            yield return WaitUntil("evolved slots synced", () => SlotSummary() == "W3,-,F3,G3,-,-,-,-", 10f);
            var stats = Game.MatchStats.Instance;
            yield return WaitUntil("test enemies done", () => stats.EnemiesKilled.Value + (team.RestaurantMaxHp.Value - team.RestaurantHp.Value) >= 12
                && Defense.Enemy.Active.Count == 0, 120f);
            Check("slow applied (해일몽)", slowSeen);
            Check("root applied (덩굴몽)", rootSeen);
            Log($"Evolved result kills={stats.EnemiesKilled.Value} hp={team.RestaurantHp.Value}");
            Check("evolved allies defeat most", stats.EnemiesKilled.Value >= 10, $"kills={stats.EnemiesKilled.Value}");
            yield return Sync("before boss");

            // 보스: 일정 시간마다 속성이 바뀌고, 보스 체력바가 보인다.
            if (IsHost)
                Defense.DefenseDirector.Instance.ServerSpawnEnemy(Data.EnemyKind.Boss, Data.Element.Fire, 20);
            yield return WaitUntil("boss present", () => Defense.Enemy.Active.Exists(e => e.Kind.Value == Data.EnemyKind.Boss), 5f);
            var boss = Defense.Enemy.Active.Find(e => e.Kind.Value == Data.EnemyKind.Boss);
            var bar = Object.FindAnyObjectByType<UI.BossBar>(FindObjectsInactive.Include);
            yield return new WaitForSeconds(0.5f);
            Check("boss bar showing", bar != null && bar.IsShowing);
            var firstElement = boss.ElementType.Value;
            yield return WaitUntil("boss element cycles", () => boss == null || boss.ElementType.Value != firstElement, 9f);
            yield return Shot("boss_bar");
            if (IsHost)
                Game.WaveManager.ServerDebugDefeatAll();
            yield return WaitUntil("boss defeated", () => !Defense.Enemy.Active.Exists(e => e.Kind.Value == Data.EnemyKind.Boss), 5f);
            yield return new WaitForSeconds(0.5f);
            Check("boss bar hidden", bar != null && !bar.IsShowing);

            // 회수: 칸이 비고 양쪽에 반영된다.
            yield return Sync("before recall");
            if (IsHost)
            {
                Defense.DefenseController.Select(SlotAt(3));
                Defense.DefenseController.RequestRecall();
            }
            yield return WaitUntil("recalled slot synced", () => SlotSummary() == "W3,-,F3,-,-,-,-,-", 5f);
            StopCoroutine(watch);
        }

        IEnumerator WatchStatus(System.Action onRoot, System.Action onSlow)
        {
            while (true)
            {
                foreach (var enemy in Defense.Enemy.Active)
                {
                    var status = enemy.Status.Value;
                    if ((status & Defense.Enemy.StatusFlags.Rooted) != 0) onRoot();
                    if ((status & Defense.Enemy.StatusFlags.Slowed) != 0) onSlow();
                }
                yield return null;
            }
        }

        /// <summary>샐러드 하나를 만들어 들고 있는다(주방에 있어야 한다).</summary>
        IEnumerator MakeSalad()
        {
            var board = StationAt(new Vector2(-1.5f, 2.9f));
            for (int i = 0; i < 2; i++)
            {
                yield return UseStation(new Vector2(-4.5f, 2.25f), Vector2.up);
                yield return UseStation(new Vector2(-1.5f, 2.25f), Vector2.up);
                yield return ChopUntilDone(board, Kitchen.ItemType.ChoppedVeg);
                yield return UseStation(new Vector2(-1.5f, 2.25f), Vector2.up);
                yield return UseStation(new Vector2(-0.5f, 0.4f), Vector2.down);
            }
            yield return UseStation(new Vector2(-0.5f, 0.4f), Vector2.down);
            Check("salad ready", Held == Kitchen.ItemType.Salad, Held.ToString());
        }

        /// <summary>6단계: 정비 시간/예고 → 바로 시작 → 웨이브 클리어 → 러시(경보, 보상 2배) → 보스 웨이브 → 클리어</summary>
        IEnumerator ScenarioWaves()
        {
            var announcements = new System.Collections.Generic.List<Game.Announcement>();
            System.Action<Game.Announcement, int> record = (type, wave) => announcements.Add(type);
            Game.WaveManager.Announced += record;
            try
            {
                yield return SetupGame();
                var waves = Game.WaveManager.Instance;
                var team = Game.TeamResources.Instance;
                var game = Game.GameManager.Instance;

                Check("starts in prep", waves.State.Value == Game.WaveState.Prep && waves.CurrentWave.Value == 0);
                var preview = waves.Next.Value;
                float scale = Data.GameDatabase.Current.balance.enemyCountScale;
                var table = waves.Table;
                Check("wave 1 preview", preview.Wave == 1 && preview.Grass == table.Get(1).CountOf(Data.Element.Grass, scale) && preview.Fire == 0,
                    $"wave={preview.Wave} G={preview.Grass}");
                Check("recommend fire vs grass", waves.RecommendedElement == Data.Element.Fire, waves.RecommendedElement?.ToString());
                yield return Shot("prep");

                if (IsHost)
                {
                    foreach (var element in new[] { Data.Element.Fire, Data.Element.Water, Data.Element.Grass })
                        team.ServerAdd(element, 4);
                    yield return new WaitForSeconds(0.3f);
                    foreach (int slot in new[] { 0, 2, 3 })
                    {
                        Defense.DefenseController.Select(SlotAt(slot));
                        Defense.DefenseController.RequestSummon(Data.Element.Fire);
                        yield return new WaitForSeconds(0.25f);
                    }
                }

                // 두 사람 모두 "바로 시작"을 누르면 정비 시간이 끝난다.
                yield return new WaitForSeconds(1f);
                waves.RequestSkipPrepRpc();
                yield return WaitUntil("skip prep starts wave 1", () => waves.State.Value == Game.WaveState.Active && waves.CurrentWave.Value == 1, 10f);
                Check("wave start announced", announcements.Contains(Game.Announcement.WaveStart));
                yield return WaitUntil("wave 1 cleared", () => waves.State.Value == Game.WaveState.Prep && waves.CurrentWave.Value == 1, 90f);
                Check("clear announced", announcements.Contains(Game.Announcement.WaveCleared));
                Check("wave 2 preview", waves.Next.Value.Wave == 2 && waves.Next.Value.Water == table.Get(2).CountOf(Data.Element.Water, scale),
                    $"wave={waves.Next.Value.Wave} W={waves.Next.Value.Water}");
                yield return Sync("after wave 1");

                // 러시 준비: 클라이언트가 샐러드를 들고 납품대 앞에서 기다린다.
                if (!IsHost)
                {
                    yield return MakeSalad();
                    yield return WalkTo((Vector2)KitchenOrigin + new Vector2(6.3f, 0.4f), 0.12f);
                }
                yield return Sync("salad ready", 120f);

                // 러시: 한 웨이브 전 경보 → 러시 중 납품 보상 2배
                if (IsHost)
                    waves.ServerDebugJumpToWave(5, 4f);
                yield return WaitUntil("rush warning", () => announcements.Contains(Game.Announcement.RushWarning), 8f);
                yield return WaitUntil("rush preview tagged", () => waves.Next.Value.Type == Data.WaveType.Rush
                    && waves.Next.Value.Total == table.Get(5).EnemyCount(scale), 3f);

                if (IsHost)
                {
                    yield return WaitUntil("rush started", () => waves.IsRush.Value && waves.State.Value == Game.WaveState.Active, 20f);
                    var stats = Game.MatchStats.Instance;
                    float start = Time.time;
                    while (stats.RecordB.Value.Dishes == 0 && Time.time - start < 70f)
                    {
                        // 테스트가 식당 체력 때문에 끝나지 않도록 적을 정리한다.
                        Game.WaveManager.ServerDebugDefeatAll();
                        yield return new WaitForSeconds(0.5f);
                    }
                    Check("client delivered during rush", stats.RecordB.Value.Dishes == 1);
                    waves.ServerDebugJumpToWave(20, 2f);
                    yield return WaitUntil("boss wave active", () => waves.State.Value == Game.WaveState.Active && waves.CurrentWave.Value == 20, 10f);
                    yield return WaitUntil("boss spawned", () => Defense.Enemy.Active.Exists(e => e.Kind.Value == Data.EnemyKind.Boss), 30f);
                    yield return new WaitForSeconds(2f);
                    // 보스 등장은 가운데 알림이 아니라 위쪽 체력바에서 알린다(싸움을 가리지 않게).
                    var bossName = GameObject.Find("UI/Canvas/InGame/BossBar/Panel/Name")?.GetComponent<TMPro.TMP_Text>();
                    Check("boss intro in top bar", bossName != null && bossName.text.Contains("등장"), bossName != null ? bossName.text : "none");
                    // 적은 길 가운데 한 줄이 아니라 옆으로 조금씩 비켜 걷는다.
                    int spread = 0;
                    foreach (var e in Defense.Enemy.Active)
                    {
                        var center = Defense.PathRoute.Main.PositionAt(e.Distance);
                        if (((Vector2)(e.transform.position - center)).magnitude > 0.05f)
                            spread++;
                    }
                    Check("enemies walk in lanes", spread * 3 >= Defense.Enemy.Active.Count, $"{spread}/{Defense.Enemy.Active.Count} off center");
                    yield return Shot("boss");
                    start = Time.time;
                    while (game.CurrentPhase == Game.GamePhase.Playing && Time.time - start < 60f)
                    {
                        Game.WaveManager.ServerDebugDefeatAll();
                        yield return new WaitForSeconds(0.5f);
                    }
                }
                else
                {
                    yield return WaitUntil("rush active (client)", () => waves.IsRush.Value && waves.State.Value == Game.WaveState.Active, 30f);
                    int before = team.Stock.Value.Grass;
                    yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
                    yield return WaitUntil("rush reward x2", () => team.Stock.Value.Grass == before + 2, 3f);
                    yield return WaitUntil("boss announced", () => announcements.Contains(Game.Announcement.BossStart), 90f);
                }

                yield return WaitUntil("game over", () => game.CurrentPhase == Game.GamePhase.GameOver, 90f);
                Check("victory", game.Victory.Value);
                yield return Shot("end");
            }
            finally
            {
                Game.WaveManager.Announced -= record;
            }
        }

        // ---------------------------------------------------------------- 주방 도우미

        static Vector3 KitchenOrigin => MapArea.Find(MapId.Kitchen).transform.position;

        static Kitchen.KitchenStation StationAt(Vector2 kitchenLocal)
        {
            Vector2 world = (Vector2)KitchenOrigin + kitchenLocal;
            foreach (var station in Kitchen.KitchenStation.All)
            {
                if (Vector2.Distance(station.transform.position, world) < 0.1f)
                    return station;
            }
            return null;
        }

        /// <summary>시설 앞(kitchen 좌표)에 서서 그쪽을 보고 Space를 누른다.</summary>
        IEnumerator UseStation(Vector2 standLocal, Vector2 face)
        {
            yield return WalkTo((Vector2)KitchenOrigin + standLocal, 0.12f);
            yield return Hold(face, 0.12f);
            PlayerController.Local.Input.QueueInteract();
            yield return new WaitForSeconds(0.35f);
        }

        static Kitchen.ItemType Held => PlayerController.Local.GetComponent<Kitchen.PlayerCarry>().Held.Value;

        IEnumerator ChopUntilDone(Kitchen.KitchenStation board, Kitchen.ItemType expected)
        {
            var input = PlayerController.Local.Input;
            input.ScriptedChop = true;
            yield return new WaitForSeconds(0.3f);
            Check("move locked while chopping", PlayerController.Local.IsMoveLocked);
            yield return WaitUntil("chopped " + expected, () => board.Item.Value == expected, 4f);
            input.ScriptedChop = false;
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>5단계: 재료 → 손질 → 조리/접시 → 납품, 탄 음식 처리</summary>
        IEnumerator ScenarioKitchen()
        {
            yield return SetupGame();
            var team = Game.TeamResources.Instance;
            var startStock = team.Stock.Value;
            var up = Vector2.up;

            if (!IsHost)
            {
                // 매운 꼬치: 고기 상자 → 도마 → 화로 → 납품대
                yield return UseStation(new Vector2(-6.5f, 2.25f), up);
                Check("took raw meat", Held == Kitchen.ItemType.RawMeat, Held.ToString());
                var board = StationAt(new Vector2(-2.5f, 2.9f));
                yield return UseStation(new Vector2(-2.5f, 2.25f), up);
                Check("meat on board", board.Item.Value == Kitchen.ItemType.RawMeat && Held == Kitchen.ItemType.None);
                yield return ChopUntilDone(board, Kitchen.ItemType.ChoppedMeat);
                yield return UseStation(new Vector2(-2.5f, 2.25f), up);
                Check("holding chopped meat", Held == Kitchen.ItemType.ChoppedMeat, Held.ToString());

                var grill = StationAt(new Vector2(2.5f, 2.9f));
                yield return UseStation(new Vector2(2.5f, 2.25f), up);
                yield return WaitUntil("skewer cooked", () => grill.Item.Value == Kitchen.ItemType.Skewer, 6f);
                yield return Shot("cooked");
                yield return UseStation(new Vector2(2.5f, 2.25f), up);
                Check("holding skewer", Held == Kitchen.ItemType.Skewer, Held.ToString());

                int fireBefore = team.Stock.Value.Fire;
                yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
                yield return WaitUntil("fire food +1", () => team.Stock.Value.Fire == fireBefore + 1, 2f);
                Check("hands empty after delivery", Held == Kitchen.ItemType.None);

                // 탄 음식: 굽고 꺼내지 않으면 탄다 → 납품 거절 → 쓰레기통
                yield return UseStation(new Vector2(-6.5f, 2.25f), up);
                yield return UseStation(new Vector2(-2.5f, 2.25f), up);
                yield return ChopUntilDone(board, Kitchen.ItemType.ChoppedMeat);
                yield return UseStation(new Vector2(-2.5f, 2.25f), up);
                yield return UseStation(new Vector2(2.5f, 2.25f), up);
                yield return WaitUntil("food burnt", () => grill.Item.Value == Kitchen.ItemType.Burnt, 12f);
                yield return Shot("burnt");
                yield return UseStation(new Vector2(2.5f, 2.25f), up);
                Check("holding burnt", Held == Kitchen.ItemType.Burnt, Held.ToString());
                yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
                Check("burnt delivery rejected", Held == Kitchen.ItemType.Burnt, Held.ToString());
                yield return UseStation(new Vector2(6.7f, 2.25f), up);
                Check("burnt thrown away", Held == Kitchen.ItemType.None, Held.ToString());
            }
            else
            {
                // 새싹 샐러드: 주방으로 이동 → 채소 2개 손질 → 접시 → 납품대
                yield return TravelToOtherMap();
                var board = StationAt(new Vector2(-1.5f, 2.9f));
                var plate = StationAt(new Vector2(-0.5f, -0.4f));
                for (int i = 0; i < 2; i++)
                {
                    yield return UseStation(new Vector2(-4.5f, 2.25f), up);
                    Check($"took veg {i + 1}", Held == Kitchen.ItemType.RawVeg, Held.ToString());
                    yield return UseStation(new Vector2(-1.5f, 2.25f), up);
                    yield return ChopUntilDone(board, Kitchen.ItemType.ChoppedVeg);
                    yield return UseStation(new Vector2(-1.5f, 2.25f), up);
                    yield return UseStation(new Vector2(-0.5f, 0.4f), Vector2.down);
                }
                Check("salad assembled", plate.Item.Value == Kitchen.ItemType.Salad, plate.Item.Value.ToString());
                yield return UseStation(new Vector2(-0.5f, 0.4f), Vector2.down);
                Check("holding salad", Held == Kitchen.ItemType.Salad, Held.ToString());
                yield return Shot("salad");
                yield return UseStation(new Vector2(6.3f, 0.4f), Vector2.right);
                Check("grass food +1", team.Stock.Value.Grass == startStock.Grass + 1, team.Stock.Value.ToString());
            }

            // 두 사람의 결과가 모두 반영됐는지 양쪽에서 확인한다.
            yield return WaitUntil("both deliveries synced",
                () => team.Stock.Value.Fire == startStock.Fire + 1 && team.Stock.Value.Grass == startStock.Grass + 1, 40f);
            var stats = Game.MatchStats.Instance;
            Check("dish records", stats.RecordA.Value.Dishes == 1 && stats.RecordB.Value.Dishes == 1,
                $"A={stats.RecordA.Value.Dishes} B={stats.RecordB.Value.Dishes}");
            yield return Shot("after");
        }

        static Defense.PlacementSlot SlotAt(int index)
        {
            foreach (var slot in Defense.PlacementSlot.All)
            {
                if (slot.Index == index)
                    return slot;
            }
            return null;
        }

        static string SlotSummary()
        {
            var parts = new System.Text.StringBuilder();
            for (int i = 0; i < 8; i++)
            {
                var slot = SlotAt(i);
                parts.Append(slot == null || slot.IsEmpty ? "-" : $"{slot.ElementType.Value.ToString()[0]}{slot.Level.Value}");
                parts.Append(i < 7 ? "," : "");
            }
            return parts.ToString();
        }

        IEnumerator TravelToOtherMap()
        {
            var local = PlayerController.Local;
            var travel = local.GetComponent<PlayerTravel>();
            var current = travel.CurrentMap.Value;
            Portal mine = null;
            foreach (var p in Object.FindObjectsByType<Portal>())
            {
                if (p.Map == current)
                    mine = p;
            }
            yield return WalkTo(mine.transform.position + new Vector3(0.3f, 0f, 0f), 0.3f);
            local.Input.QueuePortal();
            yield return WaitUntil("portal travel", () => travel.CurrentMap.Value != current && !travel.IsBusy, 5f);
        }

        /// <summary>4단계: 소환 → 진화 → 맵 밖 소환 거절 → 적 처치/식당 피해 → 양쪽 동기화</summary>
        IEnumerator ScenarioDefense()
        {
            yield return SetupGame();
            var team = Game.TeamResources.Instance;
            var balance = Data.GameDatabase.Current.balance;
            var start = balance.startingFood;
            Check("starting food", team.Stock.Value.Fire == start.x && team.Stock.Value.Water == start.y && team.Stock.Value.Grass == start.z,
                team.Stock.Value.ToString());
            yield return Sync("checked starting food");

            if (IsHost)
            {
                foreach (var element in new[] { Data.Element.Fire, Data.Element.Water, Data.Element.Grass })
                    team.ServerAdd(element, 3);
                yield return new WaitForSeconds(0.3f);

                Defense.DefenseController.Select(SlotAt(0));
                Defense.DefenseController.RequestSummon(Data.Element.Fire);
                yield return WaitUntil("summon fire", () => SlotAt(0).Tier.Value == Data.AllyTier.Basic, 3f);
                Defense.DefenseController.Select(SlotAt(2));
                Defense.DefenseController.RequestSummon(Data.Element.Water);
                yield return WaitUntil("summon water", () => SlotAt(2).Tier.Value == Data.AllyTier.Basic, 3f);
                Defense.DefenseController.Select(SlotAt(0));
                Defense.DefenseController.RequestUpgrade();
                yield return WaitUntil("upgrade fire to Lv.2", () => SlotAt(0).Level.Value == 2 && SlotAt(0).Tier.Value == Data.AllyTier.Basic, 3f);
                Defense.DefenseController.RequestUpgrade();
                yield return WaitUntil("evolve fire at Lv.3", () => SlotAt(0).Level.Value == 3 && SlotAt(0).Tier.Value == Data.AllyTier.Evolved, 3f);
                int spent = balance.SummonCost + balance.CostToReach(2) + balance.CostToReach(3);
                Check("stock after spend", team.Stock.Value.Fire == start.x + 3 - spent, team.Stock.Value.ToString());
                Defense.DefenseController.Select(SlotAt(0));
                yield return new WaitForSeconds(2.5f);
                Defense.DebugSpawner.SpawnTestGroup();
                yield return new WaitForSeconds(9f);
                yield return Shot("fight");
            }
            else
            {
                // 주방에서는 소환할 수 없어야 한다(호스트가 거절).
                yield return new WaitForSeconds(0.5f);
                SlotAt(1).RequestSummonRpc(Data.Element.Grass);
                yield return new WaitForSeconds(1.2f);
                Check("summon rejected outside defense", SlotAt(1).IsEmpty, SlotSummary());

                yield return TravelToOtherMap();
                Defense.DefenseController.Select(SlotAt(1));
                Defense.DefenseController.RequestSummon(Data.Element.Grass);
                yield return WaitUntil("client summon grass", () => SlotAt(1).Tier.Value == Data.AllyTier.Basic, 3f);
                yield return WalkTo(new Vector2(-6.5f, -4.6f), 0.3f);
                yield return new WaitForSeconds(9f);
                yield return Shot("fight");
            }

            // 시험용 적 6마리가 모두 끝날 때까지(쓰러지거나 식당에 도착) 기다린다.
            var stats = Game.MatchStats.Instance;
            int spawned = 6;
            yield return WaitUntil("all test enemies finished",
                () => stats.EnemiesKilled.Value + (team.RestaurantMaxHp.Value - team.RestaurantHp.Value) >= spawned && Defense.Enemy.Active.Count == 0, 110f);
            Log($"Result kills={stats.EnemiesKilled.Value} hp={team.RestaurantHp.Value}/{team.RestaurantMaxHp.Value} slots={SlotSummary()}");
            Check("some enemies defeated", stats.EnemiesKilled.Value > 0, $"kills={stats.EnemiesKilled.Value}");
            Check("slots synced", SlotSummary() == "F3,G1,W1,-,-,-,-,-", SlotSummary());
            var record = stats.Record(IsHost ? 0 : 1);
            Check("player record", IsHost ? record.Summons == 2 && record.Evolves == 2 : record.Summons == 1,
                $"summons={record.Summons} evolves={record.Evolves}");
            yield return Shot("after");
        }

        /// <summary>3단계: 시작 위치(A=방어 맵, B=주방 맵) → 포털로 서로 맵을 바꿔 이동 → 동료 위치 동기화</summary>
        IEnumerator ScenarioPortal()
        {
            yield return SetupGame();
            var local = PlayerController.Local;
            var travel = local.GetComponent<PlayerTravel>();
            var expectedStart = IsHost ? MapId.Defense : MapId.Kitchen;
            var expectedEnd = IsHost ? MapId.Kitchen : MapId.Defense;

            Check("start map", travel.CurrentMap.Value == expectedStart, $"map={travel.CurrentMap.Value}");
            yield return Shot("start");

            var portal = Object.FindObjectsByType<Portal>();
            Portal mine = null;
            foreach (var p in portal)
            {
                if (p.Map == expectedStart)
                    mine = p;
            }
            yield return WalkTo(mine.transform.position + new Vector3(0.3f, 0f, 0f), 0.3f);
            Check("portal in range", Portal.FindInRange(local.transform.position) == mine);

            local.Input.QueuePortal();
            yield return WaitUntil("traveling", () => travel.IsTraveling.Value, 2f);
            Check("move locked while traveling", local.IsMoveLocked);
            yield return WaitUntil("arrived", () => !travel.IsBusy, 4f);
            Check("end map", travel.CurrentMap.Value == expectedEnd && MapArea.At(local.transform.position) == expectedEnd,
                $"map={travel.CurrentMap.Value} pos={Pos(local)}");

            // 동료도 반대 맵으로 이동했는지(동기화된 값) 확인한다.
            yield return new WaitForSeconds(2f);
            var remote = Remote();
            var remoteTravel = remote != null ? remote.GetComponent<PlayerTravel>() : null;
            Check("teammate map synced", remoteTravel != null && remoteTravel.CurrentMap.Value == expectedStart,
                $"teammate map={(remoteTravel != null ? remoteTravel.CurrentMap.Value.ToString() : "none")}");

            yield return Hold(Vector2.up, 0.6f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("after_portal");
        }
    }
}
