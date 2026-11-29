using System;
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
        private Action onCollected;

        public string ItemId => itemId;
        public int RemainingQuantity => quantity;
        public string SupplyPointId { get; private set; }
        public bool IsAvailable => isActiveAndEnabled && ownerPool != null && quantity > 0;

        public bool IsAvailableItem(string id) => IsAvailable && itemId == id;

        public void Spawn(PrefabPool pool, ItemLootCatalog.Item item, int amount,
            Action onCollected = null, string supplyPointId = null)
        {
            ownerPool = pool;
            this.onCollected = onCollected;
            SupplyPointId = supplyPointId;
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
            if (quantity != 0)
                return;

            // Return clears the callback for the next lease.
            Action collected = onCollected;
            ownerPool.Return(this);
            collected?.Invoke();
        }

        private void OnDisable()
        {
            ownerPool = null;
            onCollected = null;
            SupplyPointId = null;
            itemId = null;
            quantity = 0;
            iconRenderer.sprite = null;
        }
    }
}