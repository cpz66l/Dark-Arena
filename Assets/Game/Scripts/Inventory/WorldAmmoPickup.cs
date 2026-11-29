using Game.Combat;
using Game.Pooling;
using UnityEngine;

namespace Game.Inventory
{
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class WorldAmmoPickup : MonoBehaviour
    {
        public const string ItemId = "rifle_ammo";

        [SerializeField] private SpriteRenderer iconRenderer;

        private PrefabPool ownerPool;
        private int ammoAmount;

        public bool IsAvailable => isActiveAndEnabled && ownerPool != null;

        public void Spawn(PrefabPool pool, ItemLootCatalog.Item item, int amount)
        {
            if (amount <= 0)
            {
                pool.Return(this);
                return;
            }

            ownerPool = pool;
            ammoAmount = amount;
            // 借出时先填入配置里的图标，再激活拾取物。
            iconRenderer.sprite = item.icon;
            gameObject.SetActive(true);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsAvailable || other.attachedRigidbody == null)
                return;

            var weapon = other.attachedRigidbody.GetComponentInChildren<PlayerWeapon>();
            var inventory = other.attachedRigidbody.GetComponentInChildren<PlayerInventory>();
            if (weapon != null && weapon.TryAddAmmo(ammoAmount))
            {
                inventory.AddItem("rifle_ammo", ammoAmount);
                ownerPool.Return(this);
            }
                
        }

        private void OnDisable()
        {
            ownerPool = null;
            ammoAmount = 0;
            iconRenderer.sprite = null;
        }
    }
}
