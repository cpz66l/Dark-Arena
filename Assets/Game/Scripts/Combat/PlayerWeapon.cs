using Game.Inventory;
using Game.Player;
using Game.Pooling;
using UnityEngine;

namespace Game.Combat
{
    public sealed class PlayerWeapon : MonoBehaviour
    {
        [SerializeField] private Transform aimPivot;
        [SerializeField] private Transform muzzle;
        [SerializeField] private PlayerProjectile projectilePrefab;
        [SerializeField] private PrefabPool projectilePool;
        [SerializeField] private int damage = 20;

        private PlayerActionPlayer actionPlayer;
        private PlayerInventory inventory;
        private bool shotPending;

        public long AmmoRemaining => inventory.CountItem(WorldAmmoPickup.ItemId);

        private void Awake()
        {
            actionPlayer = GetComponentInParent<PlayerActionPlayer>();
            inventory = GetComponentInParent<PlayerInventory>();
        }

        public void RequestFire()
        {
            if (AmmoRemaining > 0 && actionPlayer.TryPlayFire())
                shotPending = true;
        }

        public void OnFireFrame()
        {
            if (!shotPending || !actionPlayer.IsFiring)
                return;

            shotPending = false;
            Vector2 direction = aimPivot.up;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

            PlayerProjectile projectile =
                projectilePool.RentInactive(projectilePrefab, muzzle.position, rotation);

            // 到实际出弹的动画帧才扣背包弹药。
            if (!inventory.TryConsumeOne(WorldAmmoPickup.ItemId))
            {
                projectilePool.Return(projectile);
                return;
            }

            projectile.Launch(projectilePool, direction, aimPivot.position,
                damage, CombatTeam.Player);
        }

        public void CancelPendingShot() => shotPending = false;
        private void OnDisable() => CancelPendingShot();
    }
}