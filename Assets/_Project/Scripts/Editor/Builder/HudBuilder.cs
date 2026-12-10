using MonsterKitchen.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.EditorTools
{
    /// <summary>인게임 화면 UI(HUD, 몬스터 상점 등)를 만든다.</summary>
    public static class HudBuilder
    {
        static readonly Color PillColor = new(0.17f, 0.11f, 0.13f, 0.86f);

        public static void Build(RectTransform inGame)
        {
            BuildHud(inGame);
            BuildShop(inGame);
            BuildOrders(inGame);
            BuildHeldItem(inGame);
            BuildWaveHud(inGame);
            BuildChat(inGame);
            BuildSkillBar(inGame);
            BuildMinimap(inGame);
            BuildBanner(inGame);
            BuildBossBar(inGame);
        }

        // ------------------------------------------------------------ 스킬 버튼(방어 맵 오른쪽 아래)

        static void BuildSkillBar(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("SkillBar", inGame));
            var bar = holder.gameObject.AddComponent<SkillBar>();
            var row = UIFactory.Rect("Row", holder);
            UIFactory.Place(row, new Vector2(1f, 0f), new Vector2(-412, 18), new Vector2(232, 118), new Vector2(1f, 0f));

            var kinds = new[] { MonsterKitchen.Defense.SkillKind.Focus, MonsterKitchen.Defense.SkillKind.Rally };
            string[] icons = { "icon_skill_focus", "icon_skill_rally" };
            string[] keys = { "Q", "E" };
            string[] names = { "응원하기", "다 같이 힘내!" };
            var so = new UnityEditor.SerializedObject(bar);
            var list = so.FindProperty("buttons");
            list.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                var rt = UIFactory.Rect(keys[i] + "Skill", row);
                UIFactory.Place(rt, new Vector2(0f, 0f), new Vector2(i * 118, 0), new Vector2(110, 118));
                var group = rt.gameObject.AddComponent<CanvasGroup>();

                var circle = UIFactory.Image(rt, "Icon", Color.white, BuilderUtil.Sprite("Icons", icons[i]), false);
                UIFactory.Place(circle.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(92, 92), new Vector2(0.5f, 1f));
                circle.raycastTarget = true;
                UIFactory.DropShadow(circle, 5f, 0.3f);
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = circle;
                var hover = rt.gameObject.AddComponent<PointerHover>();

                var fill = UIFactory.Image(circle.transform, "Cooldown", new Color(0.1f, 0.06f, 0.08f, 0.68f), UIFactory.Circle, false);
                UIFactory.Stretch(fill.rectTransform);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Radial360;
                fill.fillOrigin = (int)Image.Origin360.Top;
                fill.fillClockwise = false;
                fill.fillAmount = 0f;
                var seconds = UIFactory.Text(circle.transform, "Seconds", "", 40, Color.white);
                seconds.fontSharedMaterial = UIBuilder.OutlineMaterial;
                UIFactory.Stretch(seconds.rectTransform, 0, 0, 0, 4);

                var keyBox = UIFactory.Image(rt, "Key", Palette.Ink.WithAlpha(0.9f), UIFactory.RoundedSmall);
                UIFactory.Place(keyBox.rectTransform, new Vector2(0f, 1f), new Vector2(2, -2), new Vector2(34, 34));
                var key = UIFactory.Text(keyBox.transform, "Label", keys[i], 22, Palette.Cream);
                UIFactory.Stretch(key.rectTransform, 0, 0, 0, 3);

                var label = UIFactory.Text(rt, "Name", names[i], 19, Palette.Cream, TextAlignmentOptions.Center);
                label.fontSharedMaterial = UIBuilder.OutlineMaterial;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                UIFactory.Place(label.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(118, 26), new Vector2(0.5f, 0f));

                var entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("kind").enumValueIndex = (int)kinds[i];
                entry.FindPropertyRelative("button").objectReferenceValue = button;
                entry.FindPropertyRelative("cooldownFill").objectReferenceValue = fill;
                entry.FindPropertyRelative("cooldownText").objectReferenceValue = seconds;
                entry.FindPropertyRelative("group").objectReferenceValue = group;
                entry.FindPropertyRelative("hover").objectReferenceValue = hover;
            }
            so.FindProperty("root").objectReferenceValue = row.gameObject;

            // 설명 풍선: 스킬 버튼 줄 바로 위, 오른쪽 끝을 맞춰 위로 자란다(글 길이에 맞춰 높이가 정해진다).
            var tip = UIFactory.Image(row, "Tooltip", PillColor, UIFactory.Rounded);
            UIFactory.Place(tip.rectTransform, new Vector2(1f, 1f), new Vector2(0, 14), new Vector2(580, 0), new Vector2(1f, 0f));
            UIFactory.DropShadow(tip, 6f, 0.3f);
            var tipGroup = tip.gameObject.AddComponent<CanvasGroup>();
            tipGroup.blocksRaycasts = false;
            tipGroup.interactable = false;
            UIFactory.Vertical(tip, 8, new RectOffset(26, 26, 18, 20), TextAnchor.UpperLeft);
            tip.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var tipTitle = UIFactory.Text(tip.transform, "Title", "", 30, Palette.Cream, TextAlignmentOptions.Left);
            var tipBody = UIFactory.Text(tip.transform, "Body", "", 24, Palette.Cream, TextAlignmentOptions.Left, false);
            tipBody.lineSpacing = 8;
            var tipFooter = UIFactory.Text(tip.transform, "Footer", "", 21, Palette.CreamDark, TextAlignmentOptions.Left, false);
            tip.gameObject.SetActive(false);

            so.FindProperty("tooltip").objectReferenceValue = tip.gameObject;
            so.FindProperty("tooltipTitle").objectReferenceValue = tipTitle;
            so.FindProperty("tooltipBody").objectReferenceValue = tipBody;
            so.FindProperty("tooltipFooter").objectReferenceValue = tipFooter;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------ 미니맵(주방 오른쪽 아래)

        static void BuildMinimap(RectTransform inGame)
        {
            // 방어 맵만 비추는 카메라(UI 레이어는 그리지 않는다)
            var camGo = BuilderUtil.Create("MinimapCamera", null, new Vector3(0f, 0f, -10f));
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.25f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Hex("2A2230");
            cam.nearClipPlane = -50f;
            cam.farClipPlane = 50f;
            cam.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
            cam.enabled = false;
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

            var holder = UIFactory.Stretch(UIFactory.Rect("Minimap", inGame));
            var minimap = holder.gameObject.AddComponent<MinimapView>();
            var frame = UIFactory.Image(holder, "Frame", PillColor, UIFactory.Rounded);
            UIFactory.Place(frame.rectTransform, new Vector2(1f, 0f), new Vector2(-22, 96), new Vector2(412, 278), new Vector2(1f, 0f));
            UIFactory.DropShadow(frame, 6f, 0.3f);
            var view = UIFactory.Rect("View", frame.transform);
            UIFactory.Place(view, new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(392, 220), new Vector2(0.5f, 1f));
            var raw = view.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            var status = UIFactory.Text(frame.transform, "Status", "방어 맵", 21, Palette.Cream, TextAlignmentOptions.Center, false);
            UIFactory.Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(392, 36), new Vector2(0.5f, 0f));
            status.textWrappingMode = TextWrappingModes.NoWrap;

            BuilderUtil.Set(minimap, "root", frame.gameObject);
            BuilderUtil.Set(minimap, "view", raw);
            BuilderUtil.Set(minimap, "minimapCamera", cam);
            BuilderUtil.Set(minimap, "frame", frame);
            BuilderUtil.Set(minimap, "status", status);
        }

        // ------------------------------------------------------------ 채팅(왼쪽 아래)

        static void BuildChat(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("Chat", inGame));
            var area = UIFactory.Rect("Area", holder);
            UIFactory.Place(area, Vector2.zero, new Vector2(22, 22), new Vector2(620, 290));

            var linesRoot = UIFactory.Rect("Lines", area);
            UIFactory.Place(linesRoot, Vector2.zero, new Vector2(4, 60), new Vector2(610, 170));
            var layout = UIFactory.Vertical(linesRoot, 2, null, TextAnchor.LowerLeft);
            layout.childForceExpandHeight = false;
            var lines = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                var line = UIFactory.Text(linesRoot, $"Line{i}", "", 24, Palette.Cream, TextAlignmentOptions.BottomLeft, false);
                line.fontSharedMaterial = UIBuilder.OutlineMaterial;
                line.richText = true;
                line.textWrappingMode = TextWrappingModes.NoWrap;
                line.overflowMode = TextOverflowModes.Ellipsis;
                UIFactory.Layout(line, 610, 32);
                lines[i] = line;
            }

            // 평소: 마이크 상태 + 키 안내
            var idle = UIFactory.Image(area, "IdleBar", PillColor, UIFactory.Pill);
            UIFactory.Place(idle.rectTransform, Vector2.zero, Vector2.zero, new Vector2(380, 50));
            var mic = UIFactory.Image(idle.transform, "Mic", Palette.Cream, BuilderUtil.Sprite("UI", "ui_mic"), false);
            UIFactory.Place(mic.rectTransform, new Vector2(0f, 0.5f), new Vector2(14, 0), new Vector2(36, 36), new Vector2(0f, 0.5f));
            var micLabel = UIFactory.Text(idle.transform, "Label", "<b>Enter</b> 채팅", 22, Palette.Cream, TextAlignmentOptions.Left, false);
            UIFactory.Place(micLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(58, 0), new Vector2(310, 40), new Vector2(0f, 0.5f));
            micLabel.richText = true;
            micLabel.textWrappingMode = TextWrappingModes.NoWrap;

            // 입력 중: 입력창 + 빠른 문구
            var inputRoot = UIFactory.Rect("Input", area);
            UIFactory.Stretch(inputRoot);
            var input = UIFactory.Input(inputRoot, "Field", "메시지를 입력하고 Enter (Esc 취소)", new Vector2(610, 52), 26);
            UIFactory.Place((RectTransform)input.transform, Vector2.zero, Vector2.zero, new Vector2(610, 52));
            var quick = UIFactory.Rect("Quick", inputRoot);
            UIFactory.Place(quick, Vector2.zero, new Vector2(0, 238), new Vector2(620, 48));
            UIFactory.Horizontal(quick, 8, null, TextAnchor.MiddleLeft);
            var quickButtons = new Object[4];
            for (int i = 0; i < 4; i++)
                quickButtons[i] = UIFactory.Button(quick, $"Quick{i}", "...", Palette.Accent, new Vector2(146, 44), 20);

            var panel = holder.gameObject.AddComponent<MonsterKitchen.Chat.ChatPanel>();
            BuilderUtil.SetArray(panel, "lines", lines);
            BuilderUtil.Set(panel, "inputRoot", inputRoot.gameObject);
            BuilderUtil.Set(panel, "input", input);
            BuilderUtil.SetArray(panel, "quickButtons", quickButtons);
            BuilderUtil.Set(panel, "idleBar", idle.gameObject);
            BuilderUtil.Set(panel, "micIcon", mic);
            BuilderUtil.Set(panel, "micLabel", micLabel);
            BuilderUtil.Set(panel, "micSprite", BuilderUtil.Sprite("UI", "ui_mic"));
            BuilderUtil.Set(panel, "micOffSprite", BuilderUtil.Sprite("UI", "ui_mic_off"));
        }

        // ------------------------------------------------------------ 보스 체력바(위 가운데, 웨이브 표시 아래)

        static void BuildBossBar(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("BossBar", inGame));
            var bar = holder.gameObject.AddComponent<BossBar>();

            var panel = UIFactory.Image(holder, "Panel", PillColor, UIFactory.Rounded);
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -124), new Vector2(760, 92), new Vector2(0.5f, 1f));
            UIFactory.DropShadow(panel, 6f, 0.3f);
            var portrait = UIFactory.Image(panel.transform, "Portrait", Color.white, BuilderUtil.Sprite("Monsters", "enemy_boss_fire"), false);
            portrait.preserveAspect = true;
            UIFactory.Place(portrait.rectTransform, new Vector2(0f, 0.5f), new Vector2(8, 4), new Vector2(84, 84), new Vector2(0f, 0.5f));
            var name = UIFactory.Text(panel.transform, "Name", "대식가 킹", 28, Palette.Hex("FFD166"), TextAlignmentOptions.Left);
            UIFactory.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(100, -6), new Vector2(190, 36));
            // 처음 나올 때 "대식가 킹 등장!"으로 길어지면 글자를 줄여 체력바와 겹치지 않게 한다.
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.enableAutoSizing = true;
            name.fontSizeMin = 18;
            name.fontSizeMax = 28;
            var icon = UIFactory.Image(panel.transform, "Element", Color.white, BuilderUtil.Sprite("Icons", "element_fire"), false);
            UIFactory.Place(icon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-12, 0), new Vector2(64, 64), new Vector2(1f, 0.5f));

            var bg = UIFactory.Image(panel.transform, "BarBg", new Color(1f, 1f, 1f, 0.15f), UIFactory.Pill);
            UIFactory.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(300, -14), new Vector2(370, 24));
            bg.pixelsPerUnitMultiplier = 2.5f;
            var fill = UIFactory.Image(bg.transform, "Fill", Palette.Fire, UIFactory.Pill);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = new Vector2(3, 3);
            fill.rectTransform.offsetMax = new Vector2(-3, -3);
            fill.pixelsPerUnitMultiplier = 2.5f;

            var cycle = UIFactory.Text(panel.transform, "Cycle", "", 22, Palette.Cream, TextAlignmentOptions.Left, false);
            UIFactory.Place(cycle.rectTransform, new Vector2(0f, 0f), new Vector2(100, 10), new Vector2(580, 34));
            cycle.richText = true;
            cycle.textWrappingMode = TextWrappingModes.NoWrap;

            BuilderUtil.Set(bar, "root", panel.gameObject);
            BuilderUtil.Set(bar, "fill", fill.rectTransform);
            BuilderUtil.Set(bar, "fillImage", fill);
            BuilderUtil.Set(bar, "elementIcon", icon);
            BuilderUtil.Set(bar, "nameText", name);
            BuilderUtil.Set(bar, "cycleText", cycle);
            BuilderUtil.SetArray(bar, "elementIcons", PrefabFactory.ElementIcons());
            panel.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ 웨이브(위 가운데) / 다음 웨이브·동료 위치(위 오른쪽)

        static void BuildWaveHud(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("WaveHud", inGame));
            var hud = holder.gameObject.AddComponent<WaveHud>();

            var center = UIFactory.Image(holder, "Wave", PillColor, UIFactory.Pill);
            UIFactory.Place(center.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(420, 92), new Vector2(0.5f, 1f));
            UIFactory.DropShadow(center, 6f, 0.3f);
            var waveText = UIFactory.Text(center.transform, "WaveText", "웨이브 1 / 20", 38, Palette.Cream);
            UIFactory.Place(waveText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -6), new Vector2(400, 48), new Vector2(0.5f, 1f));
            waveText.textWrappingMode = TextWrappingModes.NoWrap;
            var stateText = UIFactory.Text(center.transform, "StateText", "정비 시간 20초", 26, Palette.Cream, TextAlignmentOptions.Center, false);
            UIFactory.Place(stateText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(400, 36), new Vector2(0.5f, 0f));
            stateText.textWrappingMode = TextWrappingModes.NoWrap;

            // 웨이브 칸 바로 아래에 붙인다. 더 내려오면 주방 위쪽 줄(재료 상자·도마)에 선 요리사의 이름표를 가린다.
            var skip = UIFactory.Button(holder, "SkipButton", "바로 시작", Palette.Accent, new Vector2(210, 50), 24);
            UIFactory.Place((RectTransform)skip.transform, new Vector2(0.5f, 1f), new Vector2(0, -116), new Vector2(210, 50), new Vector2(0.5f, 1f));

            // 오른쪽 위: 다음 웨이브 예고
            var preview = UIFactory.Image(holder, "NextWave", PillColor, UIFactory.Rounded);
            UIFactory.Place(preview.rectTransform, new Vector2(1f, 1f), new Vector2(-22, -22), new Vector2(430, 150), new Vector2(1f, 1f));
            UIFactory.DropShadow(preview, 6f, 0.3f);
            var title = UIFactory.Text(preview.transform, "Title", "다음 웨이브", 26, Palette.Cream, TextAlignmentOptions.Left);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(20, -10), new Vector2(340, 36));
            title.richText = true;

            // 0마리인 속성은 숨기고 나머지는 왼쪽부터 붙여 보여 준다.
            var row = UIFactory.Rect("Counts", preview.transform);
            UIFactory.Place(row, new Vector2(0f, 1f), new Vector2(18, -48), new Vector2(400, 58));
            var rowLayout = UIFactory.Horizontal(row, 10, null, TextAnchor.MiddleLeft);
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;

            var groups = new Object[3];
            var counts = new Object[3];
            var icons = PrefabFactory.ElementIcons();
            for (int i = 0; i < 3; i++)
            {
                var group = UIFactory.Rect(new[] { "Fire", "Water", "Grass" }[i], row);
                group.sizeDelta = new Vector2(104, 54);
                var icon = UIFactory.Image(group, "Icon", Color.white, (Sprite)icons[i], false);
                UIFactory.Place(icon.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48, 48), new Vector2(0f, 0.5f));
                var count = UIFactory.Text(group, "Count", "×0", 28, Palette.Cream, TextAlignmentOptions.Left);
                UIFactory.Place(count.rectTransform, new Vector2(0f, 0.5f), new Vector2(50, 0), new Vector2(56, 44), new Vector2(0f, 0.5f));
                count.textWrappingMode = TextWrappingModes.NoWrap;
                groups[i] = group.gameObject;
                counts[i] = count;
            }
            var boss = UIFactory.Image(row, "Boss", Color.white, BuilderUtil.Sprite("Monsters", "enemy_boss_fire"), false);
            boss.preserveAspect = true;
            boss.rectTransform.sizeDelta = new Vector2(60, 60);
            var recommend = UIFactory.Text(preview.transform, "Recommend", "", 22, Palette.Cream.WithAlpha(0.85f), TextAlignmentOptions.Left, false);
            UIFactory.Place(recommend.rectTransform, new Vector2(0f, 0f), new Vector2(20, 10), new Vector2(340, 32));
            recommend.richText = true;

            // 예고 아래: 동료 위치. 배경 판 위에 동료 요리사 그림과 글을 놓고, 글 길이에 맞춰 왼쪽으로 늘어난다
            // (예전에는 글자만 나무 위에 떠 있어서 잘 읽히지 않았다).
            var mate = UIFactory.Image(holder, "Teammate", PillColor, UIFactory.Pill);
            UIFactory.Place(mate.rectTransform, new Vector2(1f, 1f), new Vector2(-22, -184), new Vector2(320, 52), new Vector2(1f, 1f));
            UIFactory.DropShadow(mate, 4f, 0.25f);
            UIFactory.Horizontal(mate, 8, new RectOffset(14, 22, 4, 4), TextAnchor.MiddleRight);
            mate.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var mateIcon = UIFactory.Image(mate.transform, "Chef", Color.white, BuilderUtil.Sprite("Characters", "chef_red"), false);
            mateIcon.preserveAspect = true;
            UIFactory.Layout(mateIcon, 34, 44);
            var teammate = UIFactory.Text(mate.transform, "Label", "동료: -", 24, Palette.Cream, TextAlignmentOptions.Left);
            teammate.richText = true;
            teammate.textWrappingMode = TextWrappingModes.NoWrap;

            BuilderUtil.Set(hud, "waveText", waveText);
            BuilderUtil.Set(hud, "stateText", stateText);
            BuilderUtil.Set(hud, "waveBackground", center);
            BuilderUtil.Set(hud, "skipButton", skip);
            BuilderUtil.Set(hud, "skipLabel", skip.GetComponentInChildren<TMP_Text>());
            BuilderUtil.Set(hud, "previewRoot", preview.rectTransform);
            BuilderUtil.Set(hud, "previewTitle", title);
            BuilderUtil.SetArray(hud, "elementGroups", groups);
            BuilderUtil.SetArray(hud, "elementCounts", counts);
            BuilderUtil.Set(hud, "bossGroup", boss.gameObject);
            BuilderUtil.Set(hud, "recommendText", recommend);
            BuilderUtil.Set(hud, "teammateText", teammate);
            BuilderUtil.Set(hud, "teammateIcon", mateIcon);
            BuilderUtil.SetArray(hud, "chefSprites", BuilderUtil.Sprite("Characters", "chef_blue"), BuilderUtil.Sprite("Characters", "chef_red"));
        }

        // ------------------------------------------------------------ 가운데 알림

        static void BuildBanner(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("Announcement", inGame));
            var banner = holder.gameObject.AddComponent<AnnouncementBanner>();

            // 길을 덜 가리도록 작게, 뒤가 조금 비치게 만든다(AnnouncementBanner가 배경 투명도를 정한다).
            var group = UIFactory.Rect("Banner", holder);
            UIFactory.Place(group, new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(820, 140));
            var canvasGroup = group.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            var bg = UIFactory.Image(group, "Background", Palette.Ink.WithAlpha(0.82f), UIFactory.Rounded);
            UIFactory.Stretch(bg.rectTransform);
            UIFactory.DropShadow(bg, 8f, 0.3f);
            var title = UIFactory.Text(group, "Title", "웨이브 1", 60, Color.white);
            title.fontSharedMaterial = UIBuilder.TitleMaterial;
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(800, 78), new Vector2(0.5f, 1f));
            title.textWrappingMode = TextWrappingModes.NoWrap;
            var subtitle = UIFactory.Text(group, "Subtitle", "", 27, Palette.Cream, TextAlignmentOptions.Center, false);
            UIFactory.Place(subtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(790, 44), new Vector2(0.5f, 0f));
            subtitle.textWrappingMode = TextWrappingModes.NoWrap;
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 20;
            subtitle.fontSizeMax = 27;

            var hit = UIFactory.Rect("RestaurantHit", holder);
            UIFactory.Place(hit, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(560, 64));
            var hitGroup = hit.gameObject.AddComponent<CanvasGroup>();
            hitGroup.blocksRaycasts = false;
            var hitBg = UIFactory.Image(hit, "Background", Palette.Bad.WithAlpha(0.92f), UIFactory.Pill);
            UIFactory.Stretch(hitBg.rectTransform);
            var hitText = UIFactory.Text(hit, "Label", "식당이 공격받고 있어요!", 32, Color.white);
            UIFactory.Stretch(hitText.rectTransform, 10, 10, 0, 4);

            BuilderUtil.Set(banner, "group", canvasGroup);
            BuilderUtil.Set(banner, "panel", group);
            BuilderUtil.Set(banner, "title", title);
            BuilderUtil.Set(banner, "subtitle", subtitle);
            BuilderUtil.Set(banner, "background", bg);
            BuilderUtil.Set(banner, "hitAlert", hitGroup);
        }

        // ------------------------------------------------------------ 주문서(주방 맵 왼쪽)

        static void BuildOrders(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("KitchenOrders", inGame));
            var orders = holder.gameObject.AddComponent<KitchenOrderPanel>();

            var panel = UIFactory.Card(holder, "Panel", Palette.Cream);
            UIFactory.Place(panel.rectTransform, new Vector2(0f, 1f), new Vector2(22, -136), new Vector2(370, 660), new Vector2(0f, 1f));
            panel.raycastTarget = true;

            var header = UIFactory.Image(panel.transform, "Header", Palette.PlayerB, UIFactory.Rounded);
            UIFactory.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(346, 70), new Vector2(0.5f, 1f));
            var title = UIFactory.Text(header.transform, "Title", "주문서", 36, Color.white);
            UIFactory.Stretch(title.rectTransform);

            var rush = UIFactory.Text(panel.transform, "Rush", "러시! 납품 보상 2배", 26, Palette.Bad);
            UIFactory.Place(rush.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -88), new Vector2(340, 36), new Vector2(0.5f, 1f));
            rush.gameObject.SetActive(false);

            var rows = new KitchenOrderPanel.RecipeRow[3];
            var dishes = new[] { Kitchen.ItemType.Skewer, Kitchen.ItemType.Soup, Kitchen.ItemType.Salad };
            var elementIcons = PrefabFactory.ElementIcons();
            for (int i = 0; i < 3; i++)
            {
                var element = (MonsterKitchen.Data.Element)i;
                var row = UIFactory.Rect($"Recipe{i + 1}", panel.transform);
                UIFactory.Place(row, new Vector2(0.5f, 1f), new Vector2(0, -126 - i * 162), new Vector2(340, 150), new Vector2(0.5f, 1f));

                var highlight = UIFactory.Image(row, "Highlight", MonsterKitchen.Data.ElementChart.Color(element).WithAlpha(0f), UIFactory.Rounded);
                UIFactory.Stretch(highlight.rectTransform, -6, -6, -6, -6);
                var bg = UIFactory.Image(row, "Bg", Palette.Paper, UIFactory.Rounded);
                UIFactory.Stretch(bg.rectTransform);
                UIFactory.DropShadow(bg, 4f, 0.15f);

                var dish = UIFactory.Image(row, "Dish", Color.white, BuilderUtil.Sprite("Icons", "icon_" + Kitchen.ItemInfo.SpriteKey(dishes[i])), false);
                UIFactory.Place(dish.rectTransform, new Vector2(0f, 1f), new Vector2(8, -6), new Vector2(88, 88));
                var name = UIFactory.Text(row, "Name", Kitchen.ItemInfo.Name(dishes[i]), 30, Palette.Ink, TextAlignmentOptions.Left);
                UIFactory.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(110, -16), new Vector2(126, 40));
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.enableAutoSizing = true;
                name.fontSizeMin = 20;
                name.fontSizeMax = 30;

                var reward = UIFactory.Image(row, "Reward", Color.white, (Sprite)elementIcons[i], false);
                UIFactory.Place(reward.rectTransform, new Vector2(1f, 1f), new Vector2(-58, -14), new Vector2(44, 44), new Vector2(1f, 1f));
                var plus = UIFactory.Text(row, "Plus", "+1", 28, MonsterKitchen.Data.ElementChart.Color(element), TextAlignmentOptions.Left);
                UIFactory.Place(plus.rectTransform, new Vector2(1f, 1f), new Vector2(-10, -18), new Vector2(46, 38), new Vector2(1f, 1f));

                var elementName = UIFactory.Text(row, "Gives", $"{MonsterKitchen.Data.ElementChart.Name(element)} 음식", 20, Palette.InkSoft, TextAlignmentOptions.Left, false);
                UIFactory.Place(elementName.rectTransform, new Vector2(0f, 1f), new Vector2(110, -56), new Vector2(200, 30));

                var steps = UIFactory.Text(row, "Steps", "", 20, Palette.Ink, TextAlignmentOptions.TopLeft, false);
                UIFactory.Place(steps.rectTransform, new Vector2(0f, 0f), new Vector2(14, 6), new Vector2(316, 52));

                var tag = UIFactory.Image(row, "Recommend", Palette.Accent, UIFactory.Pill);
                UIFactory.Place(tag.rectTransform, new Vector2(1f, 1f), new Vector2(6, 16), new Vector2(92, 40), new Vector2(1f, 1f));
                var tagText = UIFactory.Text(tag.transform, "Label", "추천!", 24, Color.white);
                UIFactory.Stretch(tagText.rectTransform, 0, 0, 0, 3);
                tag.gameObject.SetActive(false);

                rows[i] = new KitchenOrderPanel.RecipeRow { element = element, highlight = highlight, recommendTag = tag.gameObject, stepsText = steps };
            }

            var keys = UIFactory.Text(panel.transform, "Keys", "<b>Space</b> 집기·놓기   <b>E</b> 손질   <b>F</b> 포털", 21, Palette.InkSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(keys.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(350, 40), new Vector2(0.5f, 0f));

            BuilderUtil.Set(orders, "root", panel.gameObject);
            BuilderUtil.Set(orders, "rushBanner", rush);
            var so = new UnityEditor.SerializedObject(orders);
            var rowsProp = so.FindProperty("rows");
            rowsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                var element = rowsProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("element").enumValueIndex = (int)rows[i].element;
                element.FindPropertyRelative("highlight").objectReferenceValue = rows[i].highlight;
                element.FindPropertyRelative("recommendTag").objectReferenceValue = rows[i].recommendTag;
                element.FindPropertyRelative("stepsText").objectReferenceValue = rows[i].stepsText;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------ 들고 있는 것(주방)

        static void BuildHeldItem(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("HeldItem", inGame));
            var panel = holder.gameObject.AddComponent<HeldItemPanel>();

            var pill = UIFactory.Image(holder, "Pill", PillColor, UIFactory.Pill);
            UIFactory.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(120, 132), new Vector2(700, 104), new Vector2(0.5f, 0f));
            UIFactory.DropShadow(pill, 6f, 0.3f);
            var iconBg = UIFactory.Image(pill.transform, "IconBg", new Color(1f, 1f, 1f, 0.14f), UIFactory.Circle, false);
            UIFactory.Place(iconBg.rectTransform, new Vector2(0f, 0.5f), new Vector2(18, 0), new Vector2(80, 80), new Vector2(0f, 0.5f));
            var icon = UIFactory.Image(iconBg.transform, "Icon", Color.white, null, false);
            icon.preserveAspect = true;
            UIFactory.Stretch(icon.rectTransform, 6, 6, 6, 6);
            var label = UIFactory.Text(pill.transform, "Label", "들고 있는 것: 없음", 30, Palette.Cream, TextAlignmentOptions.Left);
            UIFactory.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(112, -12), new Vector2(560, 44));
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var hint = UIFactory.Text(pill.transform, "Hint", "", 22, Palette.Cream.WithAlpha(0.75f), TextAlignmentOptions.Left, false);
            UIFactory.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(112, 12), new Vector2(560, 36));
            hint.textWrappingMode = TextWrappingModes.NoWrap;

            BuilderUtil.Set(panel, "root", pill.gameObject);
            BuilderUtil.Set(panel, "icon", icon);
            BuilderUtil.Set(panel, "label", label);
            BuilderUtil.Set(panel, "actionHint", hint);
        }

        // ------------------------------------------------------------ HUD

        static void BuildHud(RectTransform inGame)
        {
            var hudRoot = UIFactory.Stretch(UIFactory.Rect("Hud", inGame));
            var hud = hudRoot.gameObject.AddComponent<HudPanel>();

            // 왼쪽 위: 식당 체력
            var hp = UIFactory.Image(hudRoot, "RestaurantHp", PillColor, UIFactory.Pill);
            UIFactory.Place(hp.rectTransform, new Vector2(0f, 1f), new Vector2(26, -22), new Vector2(450, 92));
            UIFactory.DropShadow(hp, 6f, 0.3f);
            var icon = UIFactory.Image(hp.transform, "Icon", Color.white, BuilderUtil.Sprite("Map", "restaurant"), false);
            icon.preserveAspect = true;
            UIFactory.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(14, 2), new Vector2(82, 78), new Vector2(0f, 0.5f));
            var label = UIFactory.Text(hp.transform, "Label", "식당 체력", 22, Palette.Cream.WithAlpha(0.8f), TextAlignmentOptions.Left, false);
            UIFactory.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(108, -12), new Vector2(160, 30));
            var barBg = UIFactory.Image(hp.transform, "BarBg", new Color(1f, 1f, 1f, 0.15f), UIFactory.Pill);
            UIFactory.Place(barBg.rectTransform, new Vector2(0f, 0f), new Vector2(108, 18), new Vector2(190, 26));
            var fill = UIFactory.Image(barBg.transform, "Fill", Palette.Good, UIFactory.Pill);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = new Vector2(3, 3);
            fill.rectTransform.offsetMax = new Vector2(-3, -3);
            fill.pixelsPerUnitMultiplier = 2.5f;
            barBg.pixelsPerUnitMultiplier = 2.5f;
            var hpText = UIFactory.Text(hp.transform, "Value", "20/20", 40, Palette.Cream, TextAlignmentOptions.Right);
            UIFactory.Place(hpText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28, 0), new Vector2(120, 60), new Vector2(1f, 0.5f));
            hpText.textWrappingMode = TextWrappingModes.NoWrap;

            // 아래 가운데: 음식 재고
            var stock = UIFactory.Image(hudRoot, "FoodStock", PillColor, UIFactory.Pill);
            UIFactory.Place(stock.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(600, 96), new Vector2(0.5f, 0f));
            UIFactory.DropShadow(stock, 6f, 0.3f);
            var stockLabel = UIFactory.Text(stock.transform, "Label", "음식\n재고", 22, Palette.Cream.WithAlpha(0.8f), TextAlignmentOptions.Center, false);
            UIFactory.Place(stockLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(30, 0), new Vector2(70, 70), new Vector2(0f, 0.5f));
            stockLabel.lineSpacing = -20;
            var counts = new Object[3];
            var icons = new Object[3];
            string[] names = { "Fire", "Water", "Grass" };
            var elementIcons = PrefabFactory.ElementIcons();
            for (int i = 0; i < 3; i++)
            {
                var group = UIFactory.Rect(names[i], stock.transform);
                UIFactory.Place(group, new Vector2(0f, 0.5f), new Vector2(130 + i * 152, 0), new Vector2(140, 80), new Vector2(0f, 0.5f));
                var elementIcon = UIFactory.Image(group, "Icon", Color.white, (Sprite)elementIcons[i], false);
                UIFactory.Place(elementIcon.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(66, 66), new Vector2(0f, 0.5f));
                var count = UIFactory.Text(group, "Count", "0", 46, Palette.Cream, TextAlignmentOptions.Left);
                UIFactory.Place(count.rectTransform, new Vector2(0f, 0.5f), new Vector2(76, 2), new Vector2(70, 70), new Vector2(0f, 0.5f));
                count.textWrappingMode = TextWrappingModes.NoWrap;
                counts[i] = count;
                icons[i] = elementIcon.rectTransform;
            }

            BuilderUtil.Set(hud, "hpText", hpText);
            BuilderUtil.Set(hud, "hpFill", fill);
            BuilderUtil.Set(hud, "hpRoot", hp.rectTransform);
            BuilderUtil.SetArray(hud, "stockTexts", counts);
            BuilderUtil.SetArray(hud, "stockIcons", icons);
        }

        // ------------------------------------------------------------ 몬스터 상점(방어 맵 오른쪽)

        static void BuildShop(RectTransform inGame)
        {
            var holder = UIFactory.Stretch(UIFactory.Rect("DefenseShop", inGame));
            var shop = holder.gameObject.AddComponent<DefenseShopPanel>();

            var panel = UIFactory.Card(holder, "Panel", Palette.Cream);
            UIFactory.Place(panel.rectTransform, new Vector2(1f, 0.5f), new Vector2(-22, -64), new Vector2(340, 700), new Vector2(1f, 0.5f));
            panel.raycastTarget = true;

            var header = UIFactory.Image(panel.transform, "Header", Palette.Accent, UIFactory.Rounded);
            UIFactory.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(316, 70), new Vector2(0.5f, 1f));
            var title = UIFactory.Text(header.transform, "Title", "몬스터 상점", 36, Color.white);
            UIFactory.Stretch(title.rectTransform);

            var slotTitle = UIFactory.Text(panel.transform, "SlotTitle", "배치 칸을 선택하세요", 28, Palette.Ink);
            UIFactory.Place(slotTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -96), new Vector2(316, 44), new Vector2(0.5f, 1f));
            slotTitle.textWrappingMode = TextWrappingModes.NoWrap;
            slotTitle.enableAutoSizing = true;
            slotTitle.fontSizeMin = 18;
            slotTitle.fontSizeMax = 28;

            var cards = new Object[3];
            for (int i = 0; i < 3; i++)
                cards[i] = BuildCard(panel.rectTransform, i);

            var guide = UIFactory.Text(panel.transform, "Guide", "", 26, Palette.InkSoft, TextAlignmentOptions.Top, false);
            UIFactory.Place(guide.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(300, 420), new Vector2(0.5f, 1f));
            guide.richText = true;
            var hint = UIFactory.Text(panel.transform, "Hint", "", 22, Palette.InkSoft, TextAlignmentOptions.Center, false);
            UIFactory.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(310, 66), new Vector2(0.5f, 0f));
            hint.richText = true;

            BuilderUtil.Set(shop, "root", panel.gameObject);
            BuilderUtil.Set(shop, "slotTitle", slotTitle);
            BuilderUtil.Set(shop, "guide", guide);
            BuilderUtil.Set(shop, "hint", hint);
            BuilderUtil.SetArray(shop, "cards", cards);
            BuilderUtil.SetArray(shop, "elementIcons", PrefabFactory.ElementIcons());
        }

        static ShopOptionCard BuildCard(RectTransform panel, int index)
        {
            var rt = UIFactory.Rect($"Card{index + 1}", panel);
            UIFactory.Place(rt, new Vector2(0.5f, 1f), new Vector2(0, -148 - index * 156), new Vector2(308, 146), new Vector2(0.5f, 1f));
            var group = rt.gameObject.AddComponent<CanvasGroup>();

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UIFactory.Rounded;
            bg.type = Image.Type.Sliced;
            bg.color = Palette.Paper;
            UIFactory.DropShadow(bg, 5f, 0.18f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.96f, 0.88f);
            colors.pressedColor = new Color(0.9f, 0.85f, 0.78f);
            colors.disabledColor = Color.white;
            button.colors = colors;
            rt.gameObject.AddComponent<UIButtonFeedback>();

            var portrait = UIFactory.Image(rt, "Portrait", Color.white, BuilderUtil.Sprite("Monsters", "ally_fire_lv1"), false);
            UIFactory.Place(portrait.rectTransform, new Vector2(0f, 0.5f), new Vector2(8, 4), new Vector2(104, 104), new Vector2(0f, 0.5f));

            var title = UIFactory.Text(rt, "Title", "불꼬몽 소환", 27, Palette.Ink, TextAlignmentOptions.Left);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(116, -12), new Vector2(184, 38));
            title.enableAutoSizing = true;
            title.fontSizeMin = 18;
            title.fontSizeMax = 27;
            title.textWrappingMode = TextWrappingModes.NoWrap;

            var description = UIFactory.Text(rt, "Description", "설명", 19, Palette.InkSoft, TextAlignmentOptions.TopLeft, false);
            UIFactory.Place(description.rectTransform, new Vector2(0f, 1f), new Vector2(116, -52), new Vector2(184, 50));
            description.enableAutoSizing = true;
            description.fontSizeMin = 14;
            description.fontSizeMax = 19;

            var costIcon = UIFactory.Image(rt, "CostIcon", Color.white, BuilderUtil.Sprite("Icons", "element_fire"), false);
            UIFactory.Place(costIcon.rectTransform, new Vector2(1f, 0f), new Vector2(-82, 10), new Vector2(38, 38), new Vector2(1f, 0f));
            var cost = UIFactory.Text(rt, "Cost", "× 1", 28, Palette.Ink, TextAlignmentOptions.Left);
            UIFactory.Place(cost.rectTransform, new Vector2(1f, 0f), new Vector2(-14, 8), new Vector2(68, 40), new Vector2(1f, 0f));
            cost.textWrappingMode = TextWrappingModes.NoWrap;

            var keyBox = UIFactory.Image(rt, "Key", Palette.Ink.WithAlpha(0.85f), UIFactory.RoundedSmall);
            UIFactory.Place(keyBox.rectTransform, new Vector2(0f, 1f), new Vector2(6, -6), new Vector2(34, 34));
            var key = UIFactory.Text(keyBox.transform, "Label", "1", 22, Palette.Cream);
            UIFactory.Stretch(key.rectTransform, 0, 0, 0, 3);

            var card = rt.gameObject.AddComponent<ShopOptionCard>();
            BuilderUtil.Set(card, "button", button);
            BuilderUtil.Set(card, "background", bg);
            BuilderUtil.Set(card, "portrait", portrait);
            BuilderUtil.Set(card, "title", title);
            BuilderUtil.Set(card, "description", description);
            BuilderUtil.Set(card, "costIcon", costIcon);
            BuilderUtil.Set(card, "costText", cost);
            BuilderUtil.Set(card, "keyHint", key);
            BuilderUtil.Set(card, "group", group);
            rt.gameObject.SetActive(false);
            return card;
        }
    }
}
