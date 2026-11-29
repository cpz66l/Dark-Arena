using UnityEngine;
using Game.Player;

namespace Game.Inventory
{
    public sealed class InventoryPanel : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform slotGrid;
        [SerializeField] private TMPro.TMP_Text usedSlotsText;
        [SerializeField] private CombatHud CombatHUD;
        [SerializeField] private CanvasGroup BatteryHud;

        private readonly InventorySlotView[] views =
            new InventorySlotView[PlayerInventory.Capacity];

        private int lastToggleFrame = -1;

        // 关闭当帧也拦截输入，避免关闭按钮的点击传到射击。
        public bool BlocksGameplayInput =>
            panel.activeSelf || lastToggleFrame == Time.frameCount;

        private void Awake()
        {
            panel.SetActive(false);

            for (int i = 0; i < views.Length; i++)
            {
                //拿到每一个背包格子UI的InventorySlotView组件，存入views数组中
                views[i] = slotGrid.GetChild(i)
                    .GetComponentInChildren<InventorySlotView>(true);
            }
        }

        private void OnEnable() => inventory.Changed += RefreshIfOpen;

        private void OnDisable() => inventory.Changed -= RefreshIfOpen;

        public void Toggle() => SetOpen(!panel.activeSelf);

        public void Close()
        {
            CombatHUD.gameObject.SetActive(true);
            BatteryHud.alpha = 1.0f;
            SetOpen(false);
        }

        private void SetOpen(bool open)
        {
            if (panel.activeSelf == open)
                return;

            lastToggleFrame = Time.frameCount;
            CombatHUD.gameObject.SetActive(!open);
            BatteryHud.alpha = BatteryHud.alpha == 1.0f ? 0.0f : 1.0f;
            panel.SetActive(open);
            RefreshIfOpen();
        }

        private void RefreshIfOpen()
        {
            if (!panel.activeSelf)
                return;

            usedSlotsText.text = $"背包 {inventory.UsedSlotCount} / {PlayerInventory.Capacity}";

            //遍历每一个背包格子，更新UI显示
            for (int i = 0; i < views.Length; i++)
            {
                PlayerInventory.Slot slot = inventory.GetSlot(i);
                if (!slot.IsEmpty && inventory.TryGetItem(slot.ItemId, out var item))
                    views[i].Show(item.icon, item.displayName, slot.Quantity);
                else
                    views[i].Clear();//数量为0或没有物品时，清空UI显示
            }
        }
    }
}