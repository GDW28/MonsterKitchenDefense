using UnityEngine;

namespace MonsterKitchen
{
    /// <summary>게임 전체에서 함께 쓰는 색. UI와 월드 표시가 같은 색을 쓰도록 한 곳에 모았다.</summary>
    public static class Palette
    {
        public static readonly Color Ink = Hex("3D2A2E");
        public static readonly Color InkSoft = Hex("6B5457");
        public static readonly Color Cream = Hex("FFF6E8");
        public static readonly Color CreamDark = Hex("F1E2CB");
        public static readonly Color Paper = Hex("FFFDF8");
        public static readonly Color Accent = Hex("FF8A3D");
        public static readonly Color AccentDark = Hex("E0672A");
        public static readonly Color Good = Hex("5BBF5B");
        public static readonly Color Bad = Hex("E8524A");
        public static readonly Color Disabled = Hex("BDB2A6");
        public static readonly Color Overlay = new(0.12f, 0.08f, 0.1f, 0.62f);

        public static readonly Color PlayerA = Hex("4A8FE7");
        public static readonly Color PlayerB = Hex("E8524A");

        public static readonly Color Fire = Hex("FF6B3D");
        public static readonly Color Water = Hex("3DA5FF");
        public static readonly Color Grass = Hex("4CC25A");

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return color;
        }

        public static Color PlayerColor(int index) => index == 0 ? PlayerA : PlayerB;

        public static Color WithAlpha(this Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
