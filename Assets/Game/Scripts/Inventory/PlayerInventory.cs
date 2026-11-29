using Game.Persistence;
using UnityEngine;
using System;

namespace Game.Inventory
{
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int Capacity = 30;//背包格子容量

        // 物品格子结构体
        public readonly struct Slot
        {
            public string ItemId { get; }
            public int Quantity { get; }
            public bool IsEmpty => Quantity == 0;

            public Slot(string itemId, int quantity)
            {
                ItemId = itemId;
                Quantity = quantity;
            }
        }

        [SerializeField] private ItemLootCatalog catalog;// 物品配置表

        // 空格也保留编号，后续 UI 和存档可以按同一格子索引读取。
        private readonly Slot[] slots = new Slot[Capacity];

        private bool slotsRestored;

        public event Action Changed;
        public event Action CapacityExceeded;

        public Slot GetSlot(int index) => slots[index];

        public bool HasItem(string itemId) => FindFirstStack(itemId) >= 0;

        public long CountItem(string itemId)
        {
            long quantity = 0;
            foreach (Slot slot in slots)
            {
                if (slot.ItemId == itemId)
                    quantity += slot.Quantity;
            }

            return quantity;
        }

        public void Start()
        {
            if (!slotsRestored)
                AddItem("flashlight", 1);
        }

        public void ValidateSavedSlots(SlotSave[] savedSlots)
        {
            if (savedSlots == null || savedSlots.Length > Capacity)
                throw new ArgumentException("背包存档的格子数据无效。");

            var occupied = new bool[Capacity];
            foreach (var slot in savedSlots)
            {
                if (slot.index < 0 || slot.index >= Capacity || occupied[slot.index] ||
                    !TryGetItem(slot.itemId, out var item) ||
                    slot.quantity <= 0 || slot.quantity > item.stackLimit)
                {
                    throw new ArgumentException("背包存档含有无效的格索引、物品或数量。");
                }

                occupied[slot.index] = true;
            }
        }

        public void RestoreSavedSlots(SlotSave[] savedSlots)
        {
            Array.Clear(slots, 0, slots.Length);
            foreach (var slot in savedSlots)
                slots[slot.index] = new Slot(slot.itemId, slot.quantity);

            slotsRestored = true;
            Changed?.Invoke();
        }

        // 返回已使用格子数量。
        public int UsedSlotCount
        {
            get
            {
                int count = 0;
                foreach (Slot slot in slots)
                {
                    if (!slot.IsEmpty)
                        count++;
                }
                return count;
            }
        }

        // 添加物品，并返回未入包数量
        public int AddItem(string itemId, int quantity)
        {
            if (quantity <= 0)
                return 0;

            if (!TryGetItem(itemId, out var item) || item.stackLimit <= 0)
                return quantity;

            int stackLimit = item.stackLimit;
            if (stackLimit <= 0)
                return quantity;

            int remaining = quantity;//剩余未入包的数量

            // 先补同类旧堆叠，优先用完已有格子的容量。
            for (int i = 0; i < Capacity && remaining > 0; i++)
            {
                Slot slot = slots[i];
                if (slot.IsEmpty || slot.ItemId != itemId || slot.Quantity >= stackLimit)
                    continue;

                int added = Mathf.Min(stackLimit - slot.Quantity, remaining);
                slots[i] = new Slot(itemId, slot.Quantity + added);//直接覆盖原来的格子，避免修改结构体属性
                remaining -= added;
            }

            // 剩余物品按格子顺序放入空格，每格最多放 StackLimit 件。
            for (int i = 0; i < Capacity && remaining > 0; i++)
            {
                if (!slots[i].IsEmpty)
                    continue;

                int added = Mathf.Min(stackLimit, remaining);
                slots[i] = new Slot(itemId, added);
                remaining -= added;
            }

            if (remaining != quantity)
                Changed?.Invoke();

            if (remaining > 0)
                CapacityExceeded?.Invoke();

            return remaining;
        }

        public bool TryGetItem(string itemId, out ItemLootCatalog.Item result)
        {
            if (catalog != null)
            {
                foreach (var item in catalog.Items)
                {
                    if (item.id == itemId)
                    {
                        result = item;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        // 尝试消耗一个物品
        public bool TryConsumeOne(string itemId)
        {
            int index = FindFirstStack(itemId);
            if (index < 0)
                return false;

            Slot slot = slots[index];
            //如果数量为1，直接清空格子，否则数量减1
            slots[index] = slot.Quantity == 1 ? default : new Slot(slot.ItemId, slot.Quantity - 1);

            Changed?.Invoke();
            return true;
        }

        // 查找指定物品的第一个格子索引
        private int FindFirstStack(string itemId)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsEmpty && slots[i].ItemId == itemId)
                    return i;
            }

            return -1;
        }
    }
}
