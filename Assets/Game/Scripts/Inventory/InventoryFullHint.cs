using UnityEngine;

namespace Game.Inventory
{
    public sealed class InventoryFullHint : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private float displaySeconds = 2f;

        private TMPro.TextMeshProUGUI label;
        private float hideAt;

        private void Awake()
        {
            label = GetComponent<TMPro.TextMeshProUGUI>();
            label.enabled = false;
        }

        private void OnEnable() => inventory.CapacityExceeded += ShowHint;

        private void OnDisable()
        {
            inventory.CapacityExceeded -= ShowHint;
            label.enabled = false;
        }

        private void ShowHint()
        {
            // 连续触发时复用同一条提示，并重新计时。
            hideAt = Time.unscaledTime + displaySeconds;
            label.enabled = true;
        }

        private void Update()
        {
            if (label.enabled && Time.unscaledTime >= hideAt)
                label.enabled = false;
        }
    }
}