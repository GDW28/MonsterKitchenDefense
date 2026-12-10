using UnityEngine;

namespace MonsterKitchen.Kitchen
{
    /// <summary>물건 종류별 그림(월드에 놓일 때 / UI 아이콘). 배열 순서는 <see cref="ItemType"/>.</summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        public Sprite[] worldSprites = new Sprite[ItemInfo.Count];
        public Sprite[] icons = new Sprite[ItemInfo.Count];

        public Sprite World(ItemType item) => Get(worldSprites, item);
        public Sprite Icon(ItemType item) => Get(icons, item);

        static Sprite Get(Sprite[] sprites, ItemType item)
        {
            int index = (int)item;
            return sprites != null && index < sprites.Length ? sprites[index] : null;
        }
    }
}
