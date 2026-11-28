using UnityEngine;

namespace Game.Inventory
{
    public sealed class InventorySlotView : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image backgound;
        [SerializeField] private UnityEngine.UI.Image icon;
        [SerializeField] private TMPro.TMP_Text itemName;
        [SerializeField] private TMPro.TMP_Text quantity;

        public void Clear()
        {
            backgound.enabled = false;
            icon.enabled = false;
            icon.sprite = null;
            itemName.text = string.Empty;
            quantity.text = string.Empty;
        }

        public void Show(Sprite sprite, string displayName, int count)
        {
            backgound.enabled = true;
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            itemName.text = displayName;
            quantity.text = count.ToString();
        }
    }
}
