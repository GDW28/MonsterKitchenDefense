using MonsterKitchen.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MonsterKitchen.EditorTools
{
    /// <summary>화면 UI(타이틀, 로비, 안내 문구 등)를 만든다.</summary>
    public static class UIBuilder
    {
        const string TitleMaterialPath = "Assets/_Project/Art/Fonts/Paperlogy-Bold Title.mat";
        const string OutlineMaterialPath = "Assets/_Project/Art/Fonts/Paperlogy-Bold Outline.mat";

        public class Result
        {
            public Canvas Canvas;
            public UIManager Manager;
            public RectTransform InGameRoot;
            public RectTransform GameOverRoot;
            public RectTransform SettingsRoot;
        }

        public static Result Build(Transform parent)
        {
            CreateEventSystem(parent);

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(parent, false);
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)canvasGo.transform;

            var result = new Result { Canvas = canvas };
            var manager = canvasGo.AddComponent<UIManager>();
            result.Manager = manager;

            // 아래에 있을수록 위에 그려진다: 인게임 → 타이틀/로비/결과 → 설정/게임 방법 → 안내 문구 → 화면 전환
            result.InGameRoot = UIFactory.Stretch(UIFactory.Rect("InGame", root));
            HudBuilder.Build(result.InGameRoot);
            var title = BuildTitle(root);
            var lobby = BuildLobby(root);
            result.GameOverRoot = UIFactory.Stretch(UIFactory.Rect("GameOver", root));
            ScreensBuilder.BuildGameOver(result.GameOverRoot);
            result.SettingsRoot = UIFactory.Stretch(UIFactory.Rect("Settings", root));
            ScreensBuilder.BuildSettings(result.SettingsRoot);
            var help = UIFactory.Stretch(UIFactory.Rect("Help", root));
            ScreensBuilder.BuildHelp(help);
            ScreensBuilder.BuildGameMenu(result.InGameRoot, manager, help.gameObject);
            BuildToast(root);
            BuildFader(root);

            BuilderUtil.Set(manager, "titleScreen", title);
            BuilderUtil.Set(manager, "lobbyScreen", lobby);
            BuilderUtil.Set(manager, "inGameRoot", result.InGameRoot.gameObject);
            BuilderUtil.Set(manager, "gameOverRoot", result.GameOverRoot.gameObject);
            BuilderUtil.Set(manager, "settingsRoot", result.SettingsRoot.gameObject);
            BuilderUtil.Set(manager, "helpRoot", help.gameObject);
            return result;
        }

        static void CreateEventSystem(Transform parent)
        {
            var go = BuilderUtil.Create("EventSystem", parent);
            go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ------------------------------------------------------------ 글자 재질

        public static Material TitleMaterial => LoadOrCreateFontMaterial(TitleMaterialPath, 0.22f, 0.6f);
        public static Material OutlineMaterial => LoadOrCreateFontMaterial(OutlineMaterialPath, 0.18f, 0f);

        static Material LoadOrCreateFontMaterial(string path, float outline, float underlay)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            var material = new Material(UIFactory.BoldFont.material);
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, outline);
            material.SetColor(ShaderUtilities.ID_OutlineColor, Palette.Ink);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, outline * 0.6f);
            if (underlay > 0f)
            {
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.45f));
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -underlay);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.2f);
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ------------------------------------------------------------ 타이틀

        static TitleScreen BuildTitle(RectTransform root)
        {
            var screen = UIFactory.Stretch(UIFactory.Rect("Title", root));
            var fade = UIFactory.Image(screen, "Fade", Palette.Overlay.WithAlpha(0.4f));
            UIFactory.Stretch(fade.rectTransform);
            fade.raycastTarget = true;

            var logo = UIFactory.Rect("Logo", screen);
            UIFactory.Place(logo, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1400, 300), new Vector2(0.5f, 1f));

            var titleText = UIFactory.Text(logo, "TitleText", "몬스터 키친 디펜스", 128, Palette.Cream);
            titleText.fontSharedMaterial = TitleMaterial;
            UIFactory.Place(titleText.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400, 170), new Vector2(0.5f, 1f));
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.characterSpacing = 2;

            var english = UIFactory.Text(logo, "English", "MONSTER KITCHEN DEFENSE", 34, Palette.Accent);
            english.fontSharedMaterial = OutlineMaterial;
            english.characterSpacing = 18;
            UIFactory.Place(english.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -172), new Vector2(1200, 50), new Vector2(0.5f, 1f));

            var subtitle = UIFactory.Text(logo, "Subtitle", "요리로 몬스터를 소환해 식당을 지키는 2인 협동 디펜스", 36, Palette.Cream, bold: false);
            UIFactory.Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -236), new Vector2(1400, 56), new Vector2(0.5f, 1f));

            var menu = UIFactory.Rect("Menu", screen);
            UIFactory.Place(menu, new Vector2(0.5f, 0f), new Vector2(0, 130), new Vector2(460, 440), new Vector2(0.5f, 0f));
            UIFactory.Vertical(menu, 20, null, TextAnchor.LowerCenter).childControlWidth = false;

            var start = UIFactory.Button(menu, "StartButton", "시작하기", Palette.Accent, new Vector2(440, 104), 44);
            var help = UIFactory.Button(menu, "HelpButton", "게임 방법", Palette.Cream, new Vector2(440, 80), 34, Palette.Ink);
            var settings = UIFactory.Button(menu, "SettingsButton", "설정", Palette.Cream, new Vector2(440, 80), 34, Palette.Ink);
            var quit = UIFactory.Button(menu, "QuitButton", "종료", Palette.Cream, new Vector2(440, 80), 34, Palette.Ink);

            var title = screen.gameObject.AddComponent<TitleScreen>();
            BuilderUtil.Set(title, "startButton", start);
            BuilderUtil.Set(title, "helpButton", help);
            BuilderUtil.Set(title, "settingsButton", settings);
            BuilderUtil.Set(title, "quitButton", quit);
            BuilderUtil.SetArray(title, "coverable", logo.gameObject, menu.gameObject);
            return title;
        }

        // ------------------------------------------------------------ 로비

        static LobbyScreen BuildLobby(RectTransform root)
        {
            var screen = UIFactory.Stretch(UIFactory.Rect("Lobby", root));
            UIFactory.Dim(screen, "Dim", 0.55f);

            var heading = UIFactory.Text(screen, "Heading", "로비", 72, Palette.Cream);
            heading.fontSharedMaterial = TitleMaterial;
            UIFactory.Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(800, 100), new Vector2(0.5f, 1f));

            var card = UIFactory.Card(screen, "Card", Palette.Cream);
            UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1040, 700));

            var lobby = screen.gameObject.AddComponent<LobbyScreen>();
            BuildConnectPanel(card.rectTransform, lobby);
            BuildRoomPanel(card.rectTransform, lobby);
            return lobby;
        }

        static void BuildConnectPanel(RectTransform card, LobbyScreen lobby)
        {
            var panel = UIFactory.Stretch(UIFactory.Rect("ConnectPanel", card), 70, 70, 50, 50);
            // 칸마다 정한 너비(LayoutElement)를 그대로 쓰고 패널 너비로 늘리지는 않는다.
            // (너비를 정하지 않으면 글자와 참가 줄이 새로 만든 칸의 기본 너비 100~200에 맞춰 좁게 접힌다.)
            UIFactory.Vertical(panel, 22, null, TextAnchor.UpperCenter).childForceExpandWidth = false;

            var header = UIFactory.Text(panel, "Header", "함께 할 방을 만들거나 참가하세요", 40, Palette.Ink);
            UIFactory.Layout(header, 900, 64);

            var create = UIFactory.Button(panel, "CreateButton", "방 만들기", Palette.Accent, new Vector2(560, 104), 42);

            var or = UIFactory.Text(panel, "Or", "또는", 28, Palette.InkSoft, bold: false);
            UIFactory.Layout(or, 900, 44);

            var row = UIFactory.Rect("JoinRow", panel);
            UIFactory.Horizontal(row, 18);
            UIFactory.Layout(row, 900, 96);
            var input = UIFactory.Input(row, "CodeInput", "참가 코드 (예: K7Q2XM)", new Vector2(560, 92), 36);
            var join = UIFactory.Button(row, "JoinButton", "참가", Palette.PlayerA, new Vector2(220, 92), 38);

            var toggle = UIFactory.Toggle(panel, "DirectToggle", "직접 연결 (같은 PC / 같은 와이파이)", 600);

            var hint = UIFactory.Text(panel, "ConnectHint", "", 24, Palette.InkSoft, bold: false);
            UIFactory.Layout(hint, 900, 40);

            var status = UIFactory.Text(panel, "Status", "", 30, Palette.AccentDark);
            UIFactory.Layout(status, 900, 48);

            // 뒤로 버튼은 접속 패널 안에 두되 세로 정렬에서는 빼고 왼쪽 아래에 고정한다.
            var back = UIFactory.Button(panel, "BackButton", "← 뒤로", Palette.CreamDark, new Vector2(200, 70), 28, Palette.Ink);
            back.GetComponent<LayoutElement>().ignoreLayout = true;
            UIFactory.Place((RectTransform)back.transform, new Vector2(0f, 0f), new Vector2(-36, -20), new Vector2(200, 70));

            BuilderUtil.Set(lobby, "connectPanel", panel.gameObject);
            BuilderUtil.Set(lobby, "createButton", create);
            BuilderUtil.Set(lobby, "codeInput", input);
            BuilderUtil.Set(lobby, "joinButton", join);
            BuilderUtil.Set(lobby, "directToggle", toggle);
            BuilderUtil.Set(lobby, "connectHint", hint);
            BuilderUtil.Set(lobby, "statusText", status);
            BuilderUtil.Set(lobby, "backButton", back);
        }

        static void BuildRoomPanel(RectTransform card, LobbyScreen lobby)
        {
            var panel = UIFactory.Stretch(UIFactory.Rect("RoomPanel", card), 60, 60, 44, 44);

            // 참가 코드
            var codeBox = UIFactory.Image(panel, "CodeBox", Palette.Paper, UIFactory.Rounded);
            UIFactory.Place(codeBox.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(820, 130), new Vector2(0.5f, 1f));
            var codeLabel = UIFactory.Text(codeBox.transform, "CodeLabel", "참가 코드", 26, Palette.InkSoft, TextAlignmentOptions.Left, false);
            UIFactory.Place(codeLabel.rectTransform, new Vector2(0f, 1f), new Vector2(36, -14), new Vector2(400, 40));
            var codeValue = UIFactory.Text(codeBox.transform, "CodeValue", "------", 60, Palette.Ink, TextAlignmentOptions.Left);
            codeValue.characterSpacing = 12;
            codeValue.textWrappingMode = TextWrappingModes.NoWrap;
            // 복사 버튼 앞(24px 띄움)까지만 쓰고, 참가 코드보다 긴 IP 주소는 글자를 줄여 그 안에 다 보이게 한다.
            codeValue.enableAutoSizing = true;
            codeValue.fontSizeMin = 30;
            codeValue.fontSizeMax = 60;
            UIFactory.Place(codeValue.rectTransform, new Vector2(0f, 0f), new Vector2(36, 10), new Vector2(580, 80));
            var copy = UIFactory.Button(codeBox.transform, "CopyButton", "복사", Palette.PlayerA, new Vector2(150, 70), 30);
            UIFactory.Place((RectTransform)copy.transform, new Vector2(1f, 0.5f), new Vector2(-30, 0), new Vector2(150, 70), new Vector2(1f, 0.5f));

            // 플레이어 칸
            var slots = UIFactory.Rect("Slots", panel);
            UIFactory.Place(slots, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(820, 250), new Vector2(0.5f, 1f));
            UIFactory.Horizontal(slots, 30).childForceExpandHeight = true;

            var names = new TMP_Text[2];
            var states = new TMP_Text[2];
            var backgrounds = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                var slot = UIFactory.Image(slots, i == 0 ? "SlotA" : "SlotB", Palette.Disabled, UIFactory.Rounded);
                UIFactory.Layout(slot, 395, 250);
                var inner = UIFactory.Image(slot.transform, "Inner", Palette.Paper, UIFactory.Rounded);
                UIFactory.Stretch(inner.rectTransform, 8, 8, 8, 70);

                var chef = UIFactory.Image(inner.transform, "Chef", Color.white,
                    BuilderUtil.Sprite("Characters", i == 0 ? "chef_blue" : "chef_red"), false);
                chef.preserveAspect = true;
                UIFactory.Place(chef.rectTransform, new Vector2(0f, 0.5f), new Vector2(20, 0), new Vector2(150, 150), new Vector2(0f, 0.5f));

                names[i] = UIFactory.Text(inner.transform, "Name", i == 0 ? "요리사 A" : "요리사 B", 36,
                    Palette.PlayerColor(i), TextAlignmentOptions.Left);
                UIFactory.Place(names[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(180, 0), new Vector2(200, 60), new Vector2(0f, 0.5f));

                states[i] = UIFactory.Text(slot.transform, "State", "기다리는 중…", 30, Color.white);
                UIFactory.Place(states[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(380, 46), new Vector2(0.5f, 0f));
                backgrounds[i] = slot;
            }

            var hint = UIFactory.Text(panel, "Hint", "", 28, Palette.InkSoft, bold: false);
            UIFactory.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 130), new Vector2(900, 50), new Vector2(0.5f, 0f));

            var buttons = UIFactory.Rect("Buttons", panel);
            UIFactory.Place(buttons, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(900, 100), new Vector2(0.5f, 0f));
            UIFactory.Horizontal(buttons, 24);
            var leave = UIFactory.Button(buttons, "LeaveButton", "나가기", Palette.CreamDark, new Vector2(220, 92), 32, Palette.Ink);
            var ready = UIFactory.Button(buttons, "ReadyButton", "준비", Palette.Good, new Vector2(280, 92), 38);
            var start = UIFactory.Button(buttons, "StartButton", "게임 시작", Palette.Accent, new Vector2(320, 92), 38);

            BuilderUtil.Set(lobby, "roomPanel", panel.gameObject);
            BuilderUtil.Set(lobby, "codeLabel", codeLabel);
            BuilderUtil.Set(lobby, "codeValue", codeValue);
            BuilderUtil.Set(lobby, "copyButton", copy);
            BuilderUtil.SetArray(lobby, "slotNames", names[0], names[1]);
            BuilderUtil.SetArray(lobby, "slotStates", states[0], states[1]);
            BuilderUtil.SetArray(lobby, "slotBackgrounds", backgrounds[0], backgrounds[1]);
            BuilderUtil.Set(lobby, "readyButton", ready);
            BuilderUtil.Set(lobby, "readyButtonLabel", ready.GetComponentInChildren<TMP_Text>());
            BuilderUtil.Set(lobby, "startButton", start);
            BuilderUtil.Set(lobby, "roomHint", hint);
            BuilderUtil.Set(lobby, "leaveButton", leave);
            panel.gameObject.SetActive(false);
        }

        static void BuildFader(RectTransform root)
        {
            var fader = UIFactory.Image(root, "ScreenFader", new Color(0.08f, 0.05f, 0.1f, 1f));
            UIFactory.Stretch(fader.rectTransform);
            fader.gameObject.AddComponent<CanvasGroup>();
            fader.gameObject.AddComponent<ScreenFader>();
        }

        // ------------------------------------------------------------ 안내 문구

        static void BuildToast(RectTransform root)
        {
            var toast = UIFactory.Rect("Toast", root);
            UIFactory.Place(toast, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(980, 90), new Vector2(0.5f, 1f));
            var group = toast.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var bg = UIFactory.Image(toast, "Background", Palette.Ink.WithAlpha(0.92f), UIFactory.Pill);
            UIFactory.Stretch(bg.rectTransform);
            var label = UIFactory.Text(toast, "Label", "", 32, Palette.Cream);
            UIFactory.Stretch(label.rectTransform, 40, 40, 6, 8);
            label.enableAutoSizing = true;
            label.fontSizeMin = 20;
            label.fontSizeMax = 32;

            var panel = toast.gameObject.AddComponent<ToastPanel>();
            BuilderUtil.Set(panel, "group", group);
            BuilderUtil.Set(panel, "label", label);
        }
    }
}
