using System;
using UnityEngine;

namespace Game.Combat
{
    //枚举阵营
    public enum CombatTeam { Player, Enemy }

    // 伤害信息结构体
    public readonly struct DamageInfo
    {
        public int Amount { get; }
        public CombatTeam SourceTeam { get; }
        public Vector2 HitPoint { get; }

        public DamageInfo(int amount, CombatTeam sourceTeam, Vector2 hitPoint)
        {
            Amount = amount;
            SourceTeam = sourceTeam;
            HitPoint = hitPoint;
        }
    }

    //伤害接口
    public interface IDamageable
    {
        bool TryApplyDamage(DamageInfo damage);
    }

    public sealed class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] private CombatTeam team = CombatTeam.Enemy;
        [SerializeField] private int maxHealth = 30;

        private Func<bool> damageBlocker;

        //对外开放的属性
        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead => CurrentHealth <= 0;

        public event Action<int, int> HealthChanged;
        public event Action<DamageInfo> Died;
        public event Action<DamageInfo> Damaged;

        //通过委托设置伤害拦截器，返回 true 则拦截伤害
        public void SetDamageBlocker(Func<bool> blocker) => damageBlocker = blocker;

        private void Awake()
        {
            ResetForSpawn();
        }

        //供外部调用的伤害应用方法
        public bool TryApplyDamage(DamageInfo damage)
        {
            if (IsDead || damage.Amount <= 0 || damage.SourceTeam == team ||
                damageBlocker?.Invoke() == true)
                return false;

            CurrentHealth = Mathf.Max(0, CurrentHealth - damage.Amount);

            // 先写入零血，再通知监听者，重复命中会被 IsDead 拦住。
            bool died = IsDead;
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
            Damaged?.Invoke(damage);

            if (died)
                Died?.Invoke(damage);

            return true;
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0 || CurrentHealth == maxHealth)
                return;

            SetHealth(CurrentHealth + Mathf.Min(amount, maxHealth - CurrentHealth));
        }

        public void ResetForSpawn() => SetHealth(maxHealth);

        public void RestoreCurrentHealth(int value)
        {
            if (value <= 0 || value > maxHealth)
                throw new ArgumentOutOfRangeException(nameof(value), "Saved health must be between 1 and MaxHealth.");

            SetHealth(value);
        }

        private void SetHealth(int value)
        {
            if (CurrentHealth == value)
                return;

            CurrentHealth = value;
            HealthChanged?.Invoke(CurrentHealth, maxHealth);
        }
    }
}