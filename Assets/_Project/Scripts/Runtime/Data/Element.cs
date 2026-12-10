using UnityEngine;

namespace MonsterKitchen.Data
{
    public enum Element : byte
    {
        Fire,
        Water,
        Grass,
    }

    /// <summary>
    /// 불은 풀에, 풀은 물에, 물은 불에 강하다. 강하면 ×2, 약하면 ×0.5.
    /// </summary>
    public static class ElementChart
    {
        public const int Count = 3;
        public const float Strong = 2f;
        public const float Weak = 0.5f;

        public static float Multiplier(Element attacker, Element defender)
        {
            if (attacker == defender)
                return 1f;
            return StrongAgainst(attacker) == defender ? Strong : Weak;
        }

        /// <summary>이 속성이 강한 상대</summary>
        public static Element StrongAgainst(Element element) => element switch
        {
            Element.Fire => Element.Grass,
            Element.Grass => Element.Water,
            _ => Element.Fire,
        };

        /// <summary>이 속성을 상대할 때 유리한 속성</summary>
        public static Element CounterOf(Element defender) => defender switch
        {
            Element.Grass => Element.Fire,
            Element.Water => Element.Grass,
            _ => Element.Water,
        };

        public static string Name(Element element) => element switch
        {
            Element.Fire => "불",
            Element.Water => "물",
            _ => "풀",
        };

        public static Color Color(Element element) => element switch
        {
            Element.Fire => Palette.Fire,
            Element.Water => Palette.Water,
            _ => Palette.Grass,
        };

        /// <summary>스프라이트 이름 등에 쓰는 영문 키</summary>
        public static string Key(Element element) => element switch
        {
            Element.Fire => "fire",
            Element.Water => "water",
            _ => "grass",
        };
    }
}
