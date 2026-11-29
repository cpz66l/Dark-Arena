using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow : MonoBehaviour
    {
        // Arena 地面以世界原点为中心，大小为 48 × 34。
        private const float MapHalfWidth = 24f;
        private const float MapHalfHeight = 17f;

        [SerializeField] private Transform target;
        [SerializeField] private float smoothSpeed = 0.125f;

        private Camera followCamera;
        private float defaultOrthographicSize;
        private Vector3 followPosition;
        private float shakeStartedAt;
        private float shakeDuration;
        private float shakeMagnitude;

        public Vector3 AppliedShakeOffset { get; private set; }

        private void Awake()
        {
            followCamera = GetComponent<Camera>();
            defaultOrthographicSize = followCamera.orthographicSize;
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

        public void SnapToTarget()
        {
            Vector3 destination = target.position;
            destination.z = followPosition.z;
            followPosition = destination;
            LateUpdate();
        }

        private void LateUpdate()
        {
            float aspect = followCamera.aspect;
            float maxHalfHeight = Mathf.Min(MapHalfHeight, MapHalfWidth / aspect);
            float halfHeight = Mathf.Min(defaultOrthographicSize, maxHalfHeight);

            if (followCamera.orthographicSize != halfHeight)
                followCamera.orthographicSize = halfHeight;

            // 从地图半宽、半高中扣除视野半宽、半高，得到相机中心的活动范围。
            float limitX = Mathf.Max(0f, MapHalfWidth - halfHeight * aspect);
            float limitY = MapHalfHeight - halfHeight;

            Vector3 destination = target.position;
            destination.z = followPosition.z;
            followPosition = ClampToMap(
                Vector3.Lerp(followPosition, destination, smoothSpeed), limitX, limitY);

            // 震动也受边界限制，瞄准只补偿实际发生的相机偏移。
            Vector3 visiblePosition = ClampToMap(
                followPosition + SampleShake(), limitX, limitY);
            AppliedShakeOffset = visiblePosition - followPosition;
            transform.position = visiblePosition;
        }

        private static Vector3 ClampToMap(Vector3 position, float limitX, float limitY)
        {
            position.x = Mathf.Clamp(position.x, -limitX, limitX);
            position.y = Mathf.Clamp(position.y, -limitY, limitY);
            return position;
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