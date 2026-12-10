using MonsterKitchen.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.EditorTools
{
    /// <summary>게임 종료 화면, 설정, 게임 방법, 게임 메뉴를 만든다.</summary>
    public static class ScreensBuilder
    {
        // ------------------------------------------------------------ 게임 종료(기획서 7.3)

        public static void BuildGameOver(RectTransform root)
        {
            var screen = root.gameObject.AddComponent<GameOverScreen>();
            UIFactory.Dim(root, "Dim", 0.6f);

            var card = UIFactory.Card(root, "Card", Palette.Cream);
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1060, 740));

            var ribbon = UIFactory.Image(root, "Ribbon", Palette.Good, UIFactory.Pill);
            UIFactory.Place(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 340), new Vector2(680, 130));
            UIFactory.DropShadow(ribbon, 10f, 0.35f);
            var title = UIFactory.Text(ribbon.transform, "Title", "GAME CLEAR", 80, Color.white);
            title.fontSharedMaterial = UIBuilder.TitleMaterial;
            UIFactory.Stretch(title.rectTransform, 0, 0, 0, 8);
            title.textWrappingMode = TextWrappingModes.NoWrap;

            var subtitle = UIFactory.Text(card.transform, "Subtitle", "", 32, Palette.InkSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -84), new Vector2(1000, 50), new Vector2(0.5f, 1f));

            // 왼쪽 그림
            var clearArt = UIFactory.Rect("ClearArt", card.transform);
            UIFactory.Place(clearArt, new Vector2(0f, 0.5f), new Vector2(40, 10), new Vector2(330, 360), new Vector2(0f, 0.5f));
            string[] allies = { "ally_fire_lv5", "ally_water_lv5", "ally_grass_lv5" };
            Vector2[] spots = { new(60, 230), new(215, 230), new(140, 80) };
            for (int i = 0; i < 3; i++)
            {
                var ally = UIFactory.Image(clearArt, allies[i], Color.white, BuilderUtil.Sprite("Monsters", allies[i]), false);
                ally.preserveAspect = true;
                UIFactory.Place(ally.rectTransform, Vector2.zero, spots[i], new Vector2(150, 150), new Vector2(0.5f, 0.5f));
            }
            var overArt = UIFactory.Rect("OverArt", card.transform);
            UIFactory.Place(overArt, new Vector2(0f, 0.5f), new Vector2(40, 10), new Vector2(330, 360), new Vector2(0f, 0.5f));
            var boss = UIFactory.Image(overArt, "Boss", Color.white, BuilderUtil.Sprite("Monsters", "enemy_boss_fire"), false);
            boss.preserveAspect = true;
            UIFactory.Stretch(boss.rectTransform, 10, 10, 10, 10);

            // 오른쪽 기록
            var table = UIFactory.Rect("Stats", card.transform);
            UIFactory.Place(table, new Vector2(1f, 1f), new Vector2(-50, -150), new Vector2(620, 300), new Vector2(1f, 1f));
            var wave = StatRow(table, 0, "도달 웨이브");
            var kills = StatRow(table, 1, "처치한 적");
            var time = StatRow(table, 2, "플레이 시간");
            var hp = StatRow(table, 3, "남은 식당 체력");

            var recordsTitle = UIFactory.Text(card.transform, "RecordsTitle", "플레이어별 기록", 26, Palette.InkSoft, TextAlignmentOptions.Left);
            UIFactory.Place(recordsTitle.rectTransform, new Vector2(1f, 1f), new Vector2(-50, -452), new Vector2(620, 36), new Vector2(1f, 1f));
            var records = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                var rowBg = UIFactory.Image(card.transform, $"Record{i}", Palette.Paper, UIFactory.RoundedSmall);
                UIFactory.Place(rowBg.rectTransform, new Vector2(1f, 1f), new Vector2(-50, -492 - i * 56), new Vector2(620, 50), new Vector2(1f, 1f));
                var text = UIFactory.Text(rowBg.transform, "Text", "", 26, Palette.Ink, TextAlignmentOptions.Left, false);
                UIFactory.Stretch(text.rectTransform, 18, 10, 0, 2);
                text.richText = true;
                records[i] = text;
            }

            var buttons = UIFactory.Rect("Buttons", card.transform);
            UIFactory.Place(buttons, new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(980, 96), new Vector2(0.5f, 0f));
            UIFactory.Horizontal(buttons, 24);
            var restart = UIFactory.Button(buttons, "RestartButton", "다시 하기", Palette.Accent, new Vector2(300, 92), 38);
            var lobby = UIFactory.Button(buttons, "LobbyButton", "로비로 돌아가기", Palette.PlayerA, new Vector2(320, 92), 34);
            // 참가자에게는 호스트 버튼 자리에 안내 문구가 나온다(같은 줄에 두어 '방 나가기' 버튼이 문구를 가리지 않게).
            var waiting = UIFactory.Text(buttons, "Waiting", "", 26, Palette.InkSoft, TextAlignmentOptions.Center, false);
            UIFactory.Layout(waiting, 620, 92);
            var leave = UIFactory.Button(buttons, "LeaveButton", "방 나가기", Palette.CreamDark, new Vector2(220, 92), 32, Palette.Ink);

            BuilderUtil.Set(screen, "ribbon", ribbon);
            BuilderUtil.Set(screen, "resultTitle", title);
            BuilderUtil.Set(screen, "resultSubtitle", subtitle);
            BuilderUtil.Set(screen, "clearArt", clearArt.gameObject);
            BuilderUtil.Set(screen, "overArt", overArt.gameObject);
            BuilderUtil.Set(screen, "waveValue", wave);
            BuilderUtil.Set(screen, "killsValue", kills);
            BuilderUtil.Set(screen, "timeValue", time);
            BuilderUtil.Set(screen, "hpValue", hp);
            BuilderUtil.SetArray(screen, "playerRecords", records);
            BuilderUtil.Set(screen, "restartButton", restart);
            BuilderUtil.Set(screen, "lobbyButton", lobby);
            BuilderUtil.Set(screen, "leaveButton", leave);
            BuilderUtil.Set(screen, "waitingText", waiting);
        }

        static TMP_Text StatRow(RectTransform table, int index, string label)
        {
            var row = UIFactory.Rect(label, table);
            UIFactory.Place(row, new Vector2(0f, 1f), new Vector2(0, -index * 74), new Vector2(620, 66));
            var line = UIFactory.Image(row, "Line", Palette.CreamDark, null);
            UIFactory.Place(line.rectTransform, new Vector2(0f, 0f), Vector2.zero, new Vector2(620, 2));
            var name = UIFactory.Text(row, "Label", label, 30, Palette.InkSoft, TextAlignmentOptions.Left, false);
            UIFactory.Stretch(name.rectTransform, 4, 300, 0, 0);
            var value = UIFactory.Text(row, "Value", "-", 40, Palette.Ink, TextAlignmentOptions.Right);
            UIFactory.Stretch(value.rectTransform, 260, 4, 0, 0);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            return value;
        }

        // ------------------------------------------------------------ 설정(기획서 7.1)

        public static void BuildSettings(RectTransform root)
        {
            UIFactory.Dim(root, "Dim", 0.6f);
            var card = UIFactory.Card(root, "Card", Palette.Cream);
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 900));

            var header = UIFactory.Text(card.transform, "Title", "설정", 56, Palette.Ink);
            UIFactory.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(700, 76), new Vector2(0.5f, 1f));

            var content = UIFactory.Rect("Content", card.transform);
            UIFactory.Stretch(content, 60, 60, 120, 130);
            UIFactory.Vertical(content, 10, null, TextAnchor.UpperLeft);

            Section(content, "소리");
            var master = SliderRow(content, "전체 음량");
            var music = SliderRow(content, "배경 음악");
            var sfx = SliderRow(content, "효과음");
            Section(content, "음성 채팅");
            var mic = SliderRow(content, "내 마이크 음량");
            var voice = SliderRow(content, "상대 음성 음량");
            var muted = UIFactory.Toggle(content, "MicMuted", "마이크 음소거", 600);

            var modeRow = UIFactory.Rect("VoiceMode", content);
            UIFactory.Layout(modeRow, 700, 52);
            var modeLabel = UIFactory.Text(modeRow, "Label", "말하기 방식", 28, Palette.Ink, TextAlignmentOptions.Left, false);
            UIFactory.Place(modeLabel.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(200, 48), new Vector2(0f, 0.5f));
            var group = modeRow.gameObject.AddComponent<ToggleGroup>();
            var ptt = UIFactory.Toggle(modeRow, "PushToTalk", "V 누르고 말하기", 260);
            UIFactory.Place((RectTransform)ptt.transform, new Vector2(0f, 0.5f), new Vector2(210, 0), new Vector2(260, 48), new Vector2(0f, 0.5f));
            var always = UIFactory.Toggle(modeRow, "AlwaysOn", "항상 켜기", 220);
            UIFactory.Place((RectTransform)always.transform, new Vector2(0f, 0.5f), new Vector2(480, 0), new Vector2(220, 48), new Vector2(0f, 0.5f));
            ptt.group = group;
            always.group = group;
            var status = UIFactory.Text(content, "VoiceStatus", "", 22, Palette.InkSoft, TextAlignmentOptions.Left, false);
            UIFactory.Layout(status, 700, 34);

            Section(content, "화면");
            var fullscreen = UIFactory.Toggle(content, "Fullscreen", "전체 화면", 400);

            var close = UIFactory.Button(card.transform, "CloseButton", "닫기", Palette.Accent, new Vector2(260, 84), 34);
            UIFactory.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(260, 84), new Vector2(0.5f, 0f));

            var settings = root.gameObject.AddComponent<SettingsScreen>();
            BuilderUtil.Set(settings, "master", master);
            BuilderUtil.Set(settings, "music", music);
            BuilderUtil.Set(settings, "sfx", sfx);
            BuilderUtil.Set(settings, "mic", mic);
            BuilderUtil.Set(settings, "voice", voice);
            BuilderUtil.Set(settings, "micMuted", muted);
            BuilderUtil.Set(settings, "pushToTalk", ptt);
            BuilderUtil.Set(settings, "alwaysOn", always);
            BuilderUtil.Set(settings, "fullscreen", fullscreen);
            BuilderUtil.Set(settings, "voiceStatus", status);
            BuilderUtil.Set(settings, "closeButton", close);
        }

        static void Section(RectTransform content, string title)
        {
            var text = UIFactory.Text(content, title, title, 30, Palette.AccentDark, TextAlignmentOptions.BottomLeft);
            UIFactory.Layout(text, 700, 50);
        }

        static Slider SliderRow(RectTransform content, string label)
        {
            var row = UIFactory.Rect(label, content);
            UIFactory.Layout(row, 700, 48);
            var text = UIFactory.Text(row, "Label", label, 28, Palette.Ink, TextAlignmentOptions.Left, false);
            UIFactory.Place(text.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(260, 46), new Vector2(0f, 0.5f));
            var slider = UIFactory.Slider(row, "Slider", 420);
            UIFactory.Place((RectTransform)slider.transform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(420, 36), new Vector2(1f, 0.5f));
            return slider;
        }

        // ------------------------------------------------------------ 게임 방법

        public static void BuildHelp(RectTransform root)
        {
            UIFactory.Dim(root, "Dim", 0.65f);
            var card = UIFactory.Card(root, "Card", Palette.Cream);
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 860));
            var title = UIFactory.Text(card.transform, "Title", "게임 방법", 56, Palette.Ink);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(800, 76), new Vector2(0.5f, 1f));
            var lead = UIFactory.Text(card.transform, "Lead", "주방에서 요리하고, 그 음식으로 몬스터를 불러 식당을 지켜요. 20웨이브를 버티면 승리!", 28, Palette.InkSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(lead.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -100), new Vector2(1400, 44), new Vector2(0.5f, 1f));

            var steps = new (string title, string body, string category, string sprite)[]
            {
                ("1. 요리", "주방 맵에서 재료를 꺼내\n도마에서 손질(E)하고\n화로·냄비·접시로 요리해요.", "Icons", "icon_skewer"),
                ("2. 납품", "완성한 요리를 납품대에 올리면\n속성 음식을 얻어요.\n러시 웨이브에는 2배!", "Kitchen", "station_delivery"),
                ("3. 소환·강화", "방어 맵에서 배치 칸을 클릭해\n음식으로 소환·강화해요.\nLv.3에 진화, 최대 Lv.5!", "Monsters", "ally_grass_lv4"),
                ("4. 방어", "불 ▶ 풀 ▶ 물 ▶ 불\n상성이 맞으면 2배 피해!\nQ·E 스킬로 힘을 보태요.", "Monsters", "enemy_normal_water"),
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var step = UIFactory.Image(card.transform, $"Step{i + 1}", Palette.Paper, UIFactory.Rounded);
                UIFactory.Place(step.rectTransform, new Vector2(0f, 1f), new Vector2(40 + i * 360, -168), new Vector2(340, 400));
                UIFactory.DropShadow(step, 5f, 0.15f);
                var art = UIFactory.Image(step.transform, "Art", Color.white, BuilderUtil.Sprite(steps[i].category, steps[i].sprite), false);
                art.preserveAspect = true;
                UIFactory.Place(art.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(150, 150), new Vector2(0.5f, 1f));
                var stepTitle = UIFactory.Text(step.transform, "Title", steps[i].title, 36, Palette.Ink);
                UIFactory.Place(stepTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -176), new Vector2(320, 50), new Vector2(0.5f, 1f));
                var body = UIFactory.Text(step.transform, "Body", steps[i].body, 24, Palette.InkSoft, TextAlignmentOptions.Top, false);
                UIFactory.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -232), new Vector2(316, 160), new Vector2(0.5f, 1f));
                if (i < steps.Length - 1)
                {
                    var arrow = UIFactory.Text(card.transform, "Arrow", "▶", 30, Palette.Accent);
                    UIFactory.Place(arrow.rectTransform, new Vector2(0f, 1f), new Vector2(40 + i * 360 + 334, -350), new Vector2(32, 40));
                }
            }

            var keys = UIFactory.Text(card.transform, "Keys",
                "<b>W A S D / 방향키</b> 이동    <b>Space</b> 집기·놓기·넣기    <b>E</b>(누르고 있기) 손질    <b>F</b> 포털 이동\n" +
                "<b>마우스 클릭</b> 배치 칸 선택    <b>1 2 3</b> 소환·강화    <b>Q E</b> 스킬    <b>R</b> 회수    <b>Enter</b> 채팅    <b>V</b>(누르고 있기) 음성    <b>Esc</b> 메뉴",
                24, Palette.Ink, TextAlignmentOptions.Center, false);
            UIFactory.Place(keys.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 130), new Vector2(1420, 90), new Vector2(0.5f, 0f));
            keys.richText = true;
            keys.lineSpacing = 20;

            var close = UIFactory.Button(card.transform, "CloseButton", "알겠어요!", Palette.Accent, new Vector2(300, 84), 34);
            UIFactory.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(300, 84), new Vector2(0.5f, 0f));

            var help = root.gameObject.AddComponent<HelpPanel>();
            BuilderUtil.Set(help, "closeButton", close);
        }

        // ------------------------------------------------------------ 게임 메뉴(인게임)

        public static GameMenu BuildGameMenu(RectTransform inGame, UIManager manager, GameObject help)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("GameMenu", inGame));
            var open = UIFactory.Button(holder, "MenuButton", "메뉴", new Color(0.17f, 0.11f, 0.13f, 0.86f), new Vector2(140, 64), 28);
            UIFactory.Place((RectTransform)open.transform, new Vector2(1f, 0f), new Vector2(-22, 22), new Vector2(140, 64), new Vector2(1f, 0f));

            var panel = UIFactory.Stretch(UIFactory.Rect("Panel", holder));
            UIFactory.Dim(panel, "Dim", 0.5f);
            var card = UIFactory.Card(panel, "Card", Palette.Cream);
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 640));
            var title = UIFactory.Text(card.transform, "Title", "게임 메뉴", 48, Palette.Ink);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(480, 70), new Vector2(0.5f, 1f));
            var note = UIFactory.Text(card.transform, "Note", "온라인 게임이라 메뉴를 열어도 게임은 계속돼요.", 22, Palette.InkSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -92), new Vector2(480, 34), new Vector2(0.5f, 1f));

            var list = UIFactory.Rect("Buttons", card.transform);
            UIFactory.Stretch(list, 60, 60, 140, 40);
            UIFactory.Vertical(list, 16, null, TextAnchor.UpperCenter).childControlWidth = false;
            var resume = UIFactory.Button(list, "Resume", "계속하기", Palette.Accent, new Vector2(400, 80), 34);
            var settings = UIFactory.Button(list, "Settings", "설정", Palette.CreamDark, new Vector2(400, 72), 30, Palette.Ink);
            var helpButton = UIFactory.Button(list, "Help", "게임 방법", Palette.CreamDark, new Vector2(400, 72), 30, Palette.Ink);
            var lobby = UIFactory.Button(list, "Lobby", "로비로 돌아가기 (호스트)", Palette.PlayerA, new Vector2(400, 72), 28);
            var leave = UIFactory.Button(list, "Leave", "방 나가기", Palette.Bad, new Vector2(400, 72), 30);

            var menu = holder.gameObject.AddComponent<GameMenu>();
            BuilderUtil.Set(menu, "panel", panel.gameObject);
            BuilderUtil.Set(menu, "openButton", open);
            BuilderUtil.Set(menu, "resumeButton", resume);
            BuilderUtil.Set(menu, "settingsButton", settings);
            BuilderUtil.Set(menu, "helpButton", helpButton);
            BuilderUtil.Set(menu, "lobbyButton", lobby);
            BuilderUtil.Set(menu, "leaveButton", leave);
            BuilderUtil.Set(menu, "manager", manager);
            BuilderUtil.Set(menu, "help", help);
            panel.gameObject.SetActive(false);
            return menu;
        }
    }
}
