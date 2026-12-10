using MonsterKitchen.Data;

namespace MonsterKitchen.Kitchen
{
    /// <summary>주방에서 다루는 물건(재료 → 손질한 재료 → 요리, 실패하면 탄 음식)</summary>
    public enum ItemType : byte
    {
        None,
        RawMeat,
        RawFish,
        RawVeg,
        ChoppedMeat,
        ChoppedFish,
        ChoppedVeg,
        Skewer,
        Soup,
        Salad,
        Burnt,
    }

    public static class ItemInfo
    {
        public const int Count = 11;

        public static bool IsRaw(ItemType item) => item is ItemType.RawMeat or ItemType.RawFish or ItemType.RawVeg;
        public static bool IsChopped(ItemType item) => item is ItemType.ChoppedMeat or ItemType.ChoppedFish or ItemType.ChoppedVeg;
        public static bool IsDish(ItemType item) => item is ItemType.Skewer or ItemType.Soup or ItemType.Salad;

        public static ItemType Chopped(ItemType raw) => raw switch
        {
            ItemType.RawMeat => ItemType.ChoppedMeat,
            ItemType.RawFish => ItemType.ChoppedFish,
            ItemType.RawVeg => ItemType.ChoppedVeg,
            _ => ItemType.None,
        };

        /// <summary>요리를 납품하면 얻는 속성 음식(매운 꼬치=불, 해물 수프=물, 새싹 샐러드=풀)</summary>
        public static Element DishElement(ItemType dish) => dish switch
        {
            ItemType.Skewer => Element.Fire,
            ItemType.Soup => Element.Water,
            _ => Element.Grass,
        };

        public static ItemType DishFor(Element element) => element switch
        {
            Element.Fire => ItemType.Skewer,
            Element.Water => ItemType.Soup,
            _ => ItemType.Salad,
        };

        public static string Name(ItemType item) => item switch
        {
            ItemType.RawMeat => "고기",
            ItemType.RawFish => "생선",
            ItemType.RawVeg => "채소",
            ItemType.ChoppedMeat => "고기 (손질 완료)",
            ItemType.ChoppedFish => "생선 (손질 완료)",
            ItemType.ChoppedVeg => "채소 (손질 완료)",
            ItemType.Skewer => "매운 꼬치",
            ItemType.Soup => "해물 수프",
            ItemType.Salad => "새싹 샐러드",
            ItemType.Burnt => "탄 음식",
            _ => "없음",
        };

        /// <summary>스프라이트 파일 이름(Items/, Icons/icon_)</summary>
        public static string SpriteKey(ItemType item) => item switch
        {
            ItemType.RawMeat => "raw_meat",
            ItemType.RawFish => "raw_fish",
            ItemType.RawVeg => "raw_veg",
            ItemType.ChoppedMeat => "chopped_meat",
            ItemType.ChoppedFish => "chopped_fish",
            ItemType.ChoppedVeg => "chopped_veg",
            ItemType.Skewer => "skewer",
            ItemType.Soup => "soup",
            ItemType.Salad => "salad",
            ItemType.Burnt => "burnt",
            _ => null,
        };
    }
}
