using Game.Pooling;
using UnityEngine;

namespace Game.Inventory
{
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class WorldLootPickup : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer iconRenderer;
        [SerializeField] private string itemId;
        [SerializeField] private int quantity;

        private PrefabPool ownerPool;

        public void Spawn(PrefabPool pool, ItemLootCatalog.Item item, int amount)
        {
            ownerPool = pool;
            itemId = item.id;
            quantity = amount;
            iconRenderer.sprite = item.icon;
            gameObject.SetActive(true);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (ownerPool == null)
                return;

            var inventory = other.GetComponentInParent<PlayerInventory>();
            if (inventory == null)
                return;

            // AddItem 返回装不下的数量，直接作为地上剩余量。
            quantity = inventory.AddItem(itemId, quantity);
            if (quantity == 0)
                ownerPool.Return(this);
        }

        private void OnDisable()
        {
            ownerPool = null;
            itemId = null;
            quantity = 0;
            iconRenderer.sprite = null;
        }
    }
}