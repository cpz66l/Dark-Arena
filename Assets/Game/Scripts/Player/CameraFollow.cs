using UnityEngine;

namespace Game.Player
{
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float smoothSpeed = 0.125f;

        private Vector3 followPosition;
        private float shakeStartedAt;
        private float shakeDuration;
        private float shakeMagnitude;

        public Vector3 AppliedShakeOffset { get; private set; }

        private void Awake()
        {
            followPosition = transform.position;
            if (target == null)
                enabled = false;
        }

        public void PlayShake(float magnitude, float duration)
        {
            shakeStartedAt = Time.unscaledTime;
            shakeMagnitude = magnitude;
            shakeDuration = duration;
        }

        private void LateUpdate()
        {
            Vector3 destination = target.position;
            destination.z = followPosition.z;

            // 平滑跟随只读基准位置，震动仅叠加到最终画面。
            followPosition = Vector3.Lerp(followPosition, destination, smoothSpeed);
            AppliedShakeOffset = SampleShake();
            transform.position = followPosition + AppliedShakeOffset;
        }

        private Vector3 SampleShake()
        {
            float elapsed = Mathf.Max(0f, Time.unscaledTime - shakeStartedAt);
            if (elapsed >= shakeDuration)
                return Vector3.zero;

            float decay = 1f - elapsed / shakeDuration;
            float phase = elapsed * 18f * Mathf.PI * 2f;
            Vector3 direction = new Vector3(
                Mathf.Sin(phase), Mathf.Cos(phase * 1.3f) * 0.65f, 0f);

            return direction * (shakeMagnitude * decay * decay);
        }

        private void OnDisable()
        {
            transform.position -= AppliedShakeOffset;
            AppliedShakeOffset = Vector3.zero;
            shakeDuration = 0f;
        }
    }
}
