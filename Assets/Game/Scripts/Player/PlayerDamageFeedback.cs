using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    // 将一次有效扣血转成镜头震动和屏幕红边。
    [RequireComponent(typeof(Health))]
    public sealed class PlayerDamageFeedback : MonoBehaviour
    {
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private CanvasGroup damageFrame;
        [SerializeField] private float shakeMagnitude = 0.08f;
        [SerializeField] private float shakeDuration = 0.14f;
        [Min(0.01f)]
        [SerializeField] private float flashDuration = 0.22f;
        [Range(0f, 1f)]
        [SerializeField] private float flashOpacity = 0.72f;

        private Health health;
        private float flashUntil;

        private void Awake()
        {
            health = GetComponent<Health>();
            if (cameraFollow == null || damageFrame == null)
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            damageFrame.alpha = 0f;
            health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            flashUntil = 0f;
            if (damageFrame != null)
                damageFrame.alpha = 0f;
        }

        private void OnDamaged(DamageInfo _)
        {
            // 连续受击刷新反馈，震动幅度不累加。
            flashUntil = Time.unscaledTime + flashDuration;
            damageFrame.alpha = flashOpacity;
            cameraFollow.PlayShake(shakeMagnitude, shakeDuration);
        }

        private void Update()
        {
            if (flashUntil <= 0f)
                return;

            float remaining = Mathf.Clamp01((flashUntil - Time.unscaledTime) / flashDuration);
            damageFrame.alpha = flashOpacity * remaining * remaining;
            if (remaining <= 0f)
                flashUntil = 0f;
        }
    }
}
