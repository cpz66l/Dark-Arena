using UnityEngine;

namespace Game.Player
{
    //玩家控制器
    [DefaultExecutionOrder(-10)]// 设置脚本默认执行顺序，确保在其他组件之前执行
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class ArenaPlayerController : MonoBehaviour
    {
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform aimPivot;
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float rollSpeed = 12f;
        [SerializeField] private float rollDuration = 0.18f;
        [SerializeField] private float rollCooldown = 0.45f;
        [SerializeField] private float rotationSpeed = 10f;

        private Rigidbody2D body;
        private CameraFollow cameraFollow;
        private Vector2 moveInput;
        private Vector2 aimDirection;
        private Vector2 queuedRollDirection;
        private Vector2 rollDirection;
        private bool rollQueued;
        private float rollTimeRemaining;
        private float rollCooldownRemaining;

        //只读状态属性，外部只读访问
        public bool IsMoving => moveInput.sqrMagnitude > 0f && body.velocity.sqrMagnitude > 0.01f;
        public bool IsRolling => rollTimeRemaining > 0f;
        public bool HasQueuedRoll => rollQueued;
        public float RollDuration => rollDuration;
        public Vector2 SavedPosition => body.position;
        public float AimDegrees => aimPivot.eulerAngles.z;
        public float RollReadyDelay => IsRolling
            ? rollTimeRemaining + Mathf.Max(0f, rollCooldown)
            : rollCooldownRemaining;
        public float RollReady01
        {
            get
            {
                if (IsRolling)
                    return 0f;

                return rollCooldown > 0f ? Mathf.Clamp01(1f - rollCooldownRemaining / rollCooldown) : 1f;
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (aimCamera == null || aimPivot == null)
            {
                enabled = false;
                return;
            }

            cameraFollow = aimCamera.GetComponent<CameraFollow>();

            aimDirection = aimPivot.up;
        }

        public void ApplyInput(Vector2 move, Vector2 pointerPosition, bool rollPressed)
        {
            if (!isActiveAndEnabled)
                return;

            moveInput = Vector2.ClampMagnitude(move, 1f);
            UpdateAim(pointerPosition);

            if (rollPressed)
            {
                // 在按键这一帧锁定翻滚方向，再交给 FixedUpdate 执行。
                queuedRollDirection = moveInput != Vector2.zero? moveInput.normalized: aimDirection;
                rollQueued = true;
            }
        }

        private void UpdateAim(Vector2 pointerPosition)
        {
            // 每帧重新投影屏幕位置。即使鼠标静止，玩家移动时也能持续瞄准。
            float depth = aimCamera.WorldToScreenPoint(aimPivot.position).z;
            Vector3 screenPoint = new Vector3(pointerPosition.x, pointerPosition.y, depth);
            //求玩家位置与鼠标位置的偏移向量
            Vector3 aimPoint = aimCamera.ScreenToWorldPoint(screenPoint);
            if (cameraFollow != null)
                aimPoint -= cameraFollow.AppliedShakeOffset;

            Vector2 offset = aimPoint - aimPivot.position;

            if (offset.sqrMagnitude < 0.0001f)
                return;
            aimDirection = offset.normalized;//获取瞄准方向向量
            float angle = Vector2.SignedAngle(Vector2.up, aimDirection);

            //每帧平滑旋转瞄准点
            aimPivot.rotation = Quaternion.Lerp(aimPivot.rotation,Quaternion.Euler(0,0, angle), rotationSpeed * Time.deltaTime);
        }

        //处理物理运动和翻滚逻辑
        private void FixedUpdate()
        {
            float step = Time.fixedDeltaTime;

            // 扣除上一次已完成的物理步，让翻滚末步的碰撞也受保护。
            if (IsRolling)
            {
                rollTimeRemaining -= step;
                if (rollTimeRemaining <= 0f)
                    EndRoll();
            }

            rollCooldownRemaining = Mathf.Max(0f, rollCooldownRemaining - step);

            if (rollQueued)
            {
                rollQueued = false;
                if (!IsRolling && rollCooldownRemaining <= 0f)
                {
                    rollDirection = queuedRollDirection;
                    rollTimeRemaining = rollDuration;
                }
            }

            body.velocity = IsRolling ? rollDirection * rollSpeed : moveInput * moveSpeed;
        }

        public void RestorePose(Vector2 position, float aimDegrees, float rollReadyDelay)
        {
            ClearInput();
            rollTimeRemaining = 0f;
            rollCooldownRemaining = rollReadyDelay;
            body.position = position;
            Vector3 worldPosition = transform.position;
            transform.position = new Vector3(position.x, position.y, worldPosition.z);
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            aimPivot.rotation = Quaternion.Euler(0f, 0f, aimDegrees);
            aimDirection = aimPivot.up;

            if (cameraFollow != null && cameraFollow.isActiveAndEnabled)
                cameraFollow.SnapToTarget();
        }

        public void StopControl()
        {
            ClearInput();
            rollTimeRemaining = 0f;
            body.velocity = Vector2.zero;
            enabled = false;
        }

        private void EndRoll()
        {
            rollTimeRemaining = 0f;
            rollCooldownRemaining = rollCooldown;
        }

        public void ClearInput()
        {
            moveInput = Vector2.zero;
            rollQueued = false;
        }
    }
}