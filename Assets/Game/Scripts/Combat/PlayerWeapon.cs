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
        private bool shotPending;

        public int AmmoRemaining { get; private set; }

        private void Awake()
        {
            actionPlayer = GetComponentInParent<PlayerActionPlayer>();
            if (actionPlayer == null || aimPivot == null || muzzle == null ||
                projectilePrefab == null || projectilePool == null)
            {
                enabled = false;
            }
        }

        public bool TryAddAmmo(int amount)
        {
            if (!isActiveAndEnabled || amount <= 0 || amount > int.MaxValue - AmmoRemaining)
                return false;

            AmmoRemaining += amount;
            return true;
        }

        public void RequestFire()
        {
            if (isActiveAndEnabled && AmmoRemaining > 0 && actionPlayer.TryPlayFire())
                shotPending = true;
        }

        // 一发子弹在动画事件真正出弹时扣除，打断开火前摇不会消耗弹药。
        public void OnFireFrame()
        {
            if (!isActiveAndEnabled || !shotPending || AmmoRemaining <= 0 || !actionPlayer.IsFiring)
                return;

            shotPending = false;
            Vector2 direction = aimPivot.up;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

            PlayerProjectile projectile =
                projectilePool.RentInactive(projectilePrefab, muzzle.position, rotation);

            AmmoRemaining--;
            projectile.Launch(projectilePool, direction, aimPivot.position, damage, CombatTeam.Player);
        }

        public void CancelPendingShot() => shotPending = false;

        private void OnDisable() => CancelPendingShot();
    }
}
