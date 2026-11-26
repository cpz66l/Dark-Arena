using UnityEngine;

namespace Game.Player
{
    //玩家控制器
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
        public float RollDuration => rollDuration;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (aimCamera == null || aimPivot == null)
            {
                enabled = false;
                return;
            }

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
            Vector2 offset = aimCamera.ScreenToWorldPoint(screenPoint) - aimPivot.position;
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
            rollCooldownRemaining = Mathf.Max(0f, rollCooldownRemaining - step);// 翻滚冷却计时

            if (rollQueued)
            {
                rollQueued = false;
                if (rollTimeRemaining <= 0f && rollCooldownRemaining <= 0f)
                {
                    rollDirection = queuedRollDirection;
                    rollTimeRemaining = rollDuration;
                }
            }

            //如果不处于翻滚期间，则该帧处理移动逻辑,否则处理翻滚逻辑
            if (rollTimeRemaining <= 0f)
            {
                body.velocity = moveInput * moveSpeed;
                return;
            }


            body.velocity = rollDirection * (rollSpeed );
            rollTimeRemaining -= step;
            if (rollTimeRemaining <= 0f)
                EndRoll();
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