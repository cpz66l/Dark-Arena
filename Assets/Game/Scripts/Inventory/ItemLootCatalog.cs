using System;
using System.Collections.Generic;
using Game.Enemies;
using UnityEngine;

namespace Game.Inventory
{
    public sealed class ItemLootCatalog : ScriptableObject
    {
        [Serializable]
        public struct Item
        {
            public string id;
            public string displayName;
            public Sprite icon;
            public int stackLimit;
        }

        [Serializable]
        public struct LootRule
        {
            public ArenaEnemy.EnemyKind enemy;
            public string itemId;
            public float chance;
            public int minQuantity;
            public int maxQuantity;
        }

        [SerializeField] private Item[] items = Array.Empty<Item>();
        [SerializeField] private LootRule[] loot = Array.Empty<LootRule>();

        // 只读属性，外部无法修改 items 和 loot 的内容
        public IReadOnlyList<Item> Items => items;
        public IReadOnlyList<LootRule> Loot => loot;

        // 在编辑器中使用的方法，用于设置导入的数据
#if UNITY_EDITOR
        public void SetImportedData(Item[] newItems, LootRule[] newLoot)
        {
            items = newItems;
            loot = newLoot;
        }
#endif
    }
}
