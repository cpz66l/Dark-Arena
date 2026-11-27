using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(Health), typeof(ArenaPlayerController), typeof(InputReader))]
    [RequireComponent(typeof(PlayerActionPlayer))]
    public sealed class PlayerLife : MonoBehaviour
    {
        private Health health;
        private InputReader inputReader;
        private ArenaPlayerController controller;
        private PlayerActionPlayer actionPlayer;
        private PlayerWeapon weapon;
        private Rigidbody2D body;

        private void Awake()
        {
            health = GetComponent<Health>();
            inputReader = GetComponent<InputReader>();
            controller = GetComponent<ArenaPlayerController>();
            actionPlayer = GetComponent<PlayerActionPlayer>();
            weapon = GetComponentInChildren<PlayerWeapon>();
            body = GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            health.SetDamageBlocker(IsRollInvulnerable);
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
            health.SetDamageBlocker(null);
        }

        //一个用于判断玩家是否处于翻滚状态的方法，可用委托传递
        private bool IsRollInvulnerable() => controller.IsRolling;

        private void OnDied(DamageInfo _)
        {
            inputReader.enabled = false;
            weapon.enabled = false; // 武器的 OnDisable 会清除待发射标记。
            controller.StopControl();
            body.simulated = false; // 尸体退出碰撞模拟，Animator 仍在播放。
            actionPlayer.PlayDeath();
        }
    }
}
