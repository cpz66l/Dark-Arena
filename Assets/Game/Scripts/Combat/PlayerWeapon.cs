using Game.Player;
using UnityEngine;

namespace Game.Combat
{
    public sealed class PlayerWeapon : MonoBehaviour
    {
        [SerializeField] private Transform aimPivot;
        [SerializeField] private Transform muzzle;
        [SerializeField] private PlayerProjectile projectilePrefab;

        private PlayerActionPlayer actionPlayer;
        private bool shotPending;

        private void Awake()
        {
            actionPlayer = GetComponentInParent<PlayerActionPlayer>();
            if (actionPlayer == null || aimPivot == null || muzzle == null || projectilePrefab == null)
            {
                enabled = false;
            }
        }

        public void RequestFire()
        {
            if (isActiveAndEnabled && actionPlayer.TryPlayFire())
                shotPending = true;
        }

        // 由 Neo 的开火 Animation Event 调用。一轮动作只发一枚弹。
        public void OnFireFrame()
        {
            if (!isActiveAndEnabled || !shotPending || !actionPlayer.IsFiring)
                return;

            shotPending = false;
            Vector2 direction = aimPivot.up;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;// 计算旋转角度，使得弹道朝向瞄准方向
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

            PlayerProjectile projectile =
                Instantiate(projectilePrefab, muzzle.position, rotation);

            projectile.Launch(direction, aimPivot.position);
        }

        private void OnDisable()
        {
            shotPending = false;
        }
    }
}