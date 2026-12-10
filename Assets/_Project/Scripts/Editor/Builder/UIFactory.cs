using MonsterKitchen.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// uGUI 요소를 코드로 만드는 도우미. 만들어진 UI는 씬에 저장되므로 이후에는 에디터에서 직접 꾸미면 된다.
    /// </summary>
    public static class UIFactory
    {
        public static Sprite Rounded => BuilderUtil.Sprite("UI", "ui_rounded");
        public static Sprite RoundedSmall => BuilderUtil.Sprite("UI", "ui_rounded_small");
        public static Sprite Pill => BuilderUtil.Sprite("UI", "ui_pill");
        public static Sprite Frame => BuilderUtil.Sprite("UI", "ui_frame");
        public static Sprite ShadowSprite => BuilderUtil.Sprite("UI", "ui_shadow");
        public static Sprite Circle => BuilderUtil.Sprite("UI", "ui_circle");
        public static Sprite Fade => BuilderUtil.Sprite("UI", "ui_fade");

        static TMP_FontAsset s_Bold;
        static TMP_FontAsset s_Medium;

        public static TMP_FontAsset BoldFont => s_Bold ??= AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.BoldFontAssetPath);
        public static TMP_FontAsset MediumFont => s_Medium ??= AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.MediumFontAssetPath);

        // ---- 배치 ----

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>부모를 가득 채우고 가장자리에서 여백을 둔다.</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>앵커 한 점에 고정하고 크기를 정한다. anchor (0,0)=왼쪽 아래, (1,1)=오른쪽 위.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static LayoutElement Layout(Component c, float preferredWidth = -1, float preferredHeight = -1, float flexibleWidth = -1)
        {
            var le = BuilderUtil.Add<LayoutElement>(c.gameObject);
            le.preferredWidth = preferredWidth;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
            return le;
        }

        public static VerticalLayoutGroup Vertical(Component c, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.UpperCenter)
        {
            var group = BuilderUtil.Add<VerticalLayoutGroup>(c.gameObject);
            group.spacing = spacing;
            group.padding = padding ?? new RectOffset();
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return group;
        }

        public static HorizontalLayoutGroup Horizontal(Component c, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var group = BuilderUtil.Add<HorizontalLayoutGroup>(c.gameObject);
            group.spacing = spacing;
            group.padding = padding ?? new RectOffset();
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            return group;
        }

        // ---- 그래픽 ----

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = true)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sprite != null && sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>둥근 모서리 카드(아래쪽 그림자 포함)</summary>
        public static Image Card(Transform parent, string name, Color color, bool shadow = true)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = color;
            if (shadow)
                DropShadow(image, 12f, 0.3f);
            return image;
        }

        /// <summary>
        /// 그래픽 자체를 아래로 한 번 더 그려 그림자를 만든다(자식 이미지로 만들면 부모 위에 덮이므로 효과 컴포넌트를 쓴다).
        /// </summary>
        public static UnityEngine.UI.Shadow DropShadow(Graphic graphic, float distance, float alpha)
        {
            var shadow = BuilderUtil.Add<UnityEngine.UI.Shadow>(graphic.gameObject);
            shadow.effectColor = new Color(0.12f, 0.06f, 0.08f, alpha);
            shadow.effectDistance = new Vector2(0f, -distance);
            shadow.useGraphicAlpha = true;
            return shadow;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true)
        {
            var rt = Rect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = bold ? BoldFont : MediumFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button Button(Transform parent, string name, string label, Color color, Vector2 size,
            float fontSize = 34, Color? textColor = null, Sprite sprite = null)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = size;

            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite ?? Pill;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = Color.white;
            DropShadow(image, 6f, 0.25f);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
            colors.selectedColor = color;
            colors.pressedColor = Color.Lerp(color, Color.black, 0.15f);
            colors.disabledColor = Palette.Disabled;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var text = Text(rt, "Label", label, fontSize, textColor ?? Color.white);
            Stretch(text.rectTransform, 12, 12, 4, 8);
            text.textWrappingMode = TextWrappingModes.NoWrap;

            rt.gameObject.AddComponent<UIButtonFeedback>();
            Layout(button, size.x, size.y);
            return button;
        }

        public static TMP_InputField Input(Transform parent, string name, string placeholder, Vector2 size, float fontSize = 30)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = size;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Rounded;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = Color.white;

            var frame = Image(rt, "Frame", Palette.CreamDark, Frame);
            Stretch(frame.rectTransform);

            var area = Rect("Text Area", rt);
            Stretch(area, 24, 24, 6, 6);
            area.gameObject.AddComponent<RectMask2D>();

            var placeholderText = Text(area, "Placeholder", placeholder, fontSize, Palette.InkSoft.WithAlpha(0.55f), TextAlignmentOptions.Left, false);
            Stretch(placeholderText.rectTransform);
            placeholderText.textWrappingMode = TextWrappingModes.NoWrap;
            placeholderText.fontStyle = FontStyles.Italic;

            var inputText = Text(area, "Text", string.Empty, fontSize, Palette.Ink, TextAlignmentOptions.Left);
            Stretch(inputText.rectTransform);
            inputText.textWrappingMode = TextWrappingModes.NoWrap;

            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = inputText;
            input.placeholder = placeholderText;
            input.fontAsset = BoldFont;
            input.pointSize = fontSize;
            input.caretColor = Palette.Ink;
            input.customCaretColor = true;
            input.selectionColor = Palette.Accent.WithAlpha(0.35f);
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            Layout(input, size.x, size.y);
            return input;
        }

        public static Toggle Toggle(Transform parent, string name, string label, float width, float fontSize = 26)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, 48);
            Horizontal(rt, 14, null, TextAnchor.MiddleLeft).childControlWidth = false;

            var box = Image(rt, "Box", Color.white, RoundedSmall);
            box.rectTransform.sizeDelta = new Vector2(40, 40);
            box.raycastTarget = true;
            var boxFrame = Image(box.transform, "Frame", Palette.CreamDark, Frame);
            Stretch(boxFrame.rectTransform);
            var check = Image(box.transform, "Check", Palette.Accent, RoundedSmall);
            Stretch(check.rectTransform, 9, 9, 9, 9);

            var text = Text(rt, "Label", label, fontSize, Palette.Ink, TextAlignmentOptions.Left, false);
            text.rectTransform.sizeDelta = new Vector2(width - 60, 48);

            var toggle = rt.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.isOn = false;
            Layout(toggle, width, 48);
            return toggle;
        }

        public static Slider Slider(Transform parent, string name, float width)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, 36);

            var bg = Image(rt, "Background", Palette.CreamDark, Pill);
            Stretch(bg.rectTransform, 0, 0, 10, 10);

            var fillArea = Rect("Fill Area", rt);
            Stretch(fillArea, 10, 10, 10, 10);
            var fill = Image(fillArea, "Fill", Palette.Accent, Pill);
            Stretch(fill.rectTransform);

            var handleArea = Rect("Handle Slide Area", rt);
            Stretch(handleArea, 16, 16, 0, 0);
            var handle = Image(handleArea, "Handle", Color.white, Circle, false);
            handle.rectTransform.sizeDelta = new Vector2(36, 0);
            handle.raycastTarget = true;
            var handleRing = Image(handle.transform, "Ring", Palette.Accent, Frame);
            Stretch(handleRing.rectTransform, -2, -2, -2, -2);

            var slider = rt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            Layout(slider, width, 36);
            return slider;
        }

        /// <summary>화면 전체를 덮는 반투명 배경(뒤쪽 클릭을 막는다)</summary>
        public static Image Dim(Transform parent, string name = "Dim", float alpha = 0.62f)
        {
            var dim = Image(parent, name, Palette.Overlay.WithAlpha(alpha));
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            return dim;
        }
    }
}
