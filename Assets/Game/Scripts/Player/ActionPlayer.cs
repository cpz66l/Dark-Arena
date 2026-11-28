using UnityEngine;

namespace Game.Player
{
    public sealed class PlayerActionPlayer : MonoBehaviour
    {
        // 将动画状态名称哈希化，避免每帧使用字符串查找。
        private static readonly int Idle = Animator.StringToHash("Base Layer.neo2_idle");
        private static readonly int Run = Animator.StringToHash("Base Layer.neo2_run");
        private static readonly int Roll = Animator.StringToHash("Base Layer.neo2_avoid");
        private static readonly int Fire = Animator.StringToHash("Base Layer.neo2_attack_do");
        private static readonly int Death = Animator.StringToHash("Base Layer.neo2_dead");
        private static readonly int BatterySwap = Animator.StringToHash("Base Layer.neo2_zhiliao");

        [SerializeField] private ArenaPlayerController controller;
        [SerializeField] private AnimationClip rollClip;
        [SerializeField] private AnimationClip fireClip;
        [SerializeField] private AnimationClip batterySwapClip;

        private Animator animator;
        private int currentState;
        private float rollPlaybackSpeed;

        // 动画的结束时间。
        private float fireUntil;
        private float batterySwapUntil;

        // 处于开火状态的条件：当前状态为开火动画，且未超过开火持续时间，且不在翻滚中。
        public bool IsFiring => currentState == Fire && Time.time < fireUntil && !controller.IsRolling;
        //处于更换电池状态的条件：当前状态为更换电池动画，且未超过更换电池持续时间。
        public bool IsReplacingBattery => currentState == BatterySwap && Time.time < batterySwapUntil;

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (controller == null || rollClip == null || controller.RollDuration <= 0f)
            {
                enabled = false;
                return;
            }

            // 让原版翻滚片段的播放时长贴合当前翻滚配置。
            rollPlaybackSpeed = rollClip.length / controller.RollDuration;
        }

        private void Update()
        {
            if (currentState == Death || IsReplacingBattery) 
                return;

            if (controller.IsRolling)
            {
                fireUntil = 0f;//翻滚时取消开火状态
                Play(Roll, 0f, rollPlaybackSpeed);
                return;
            }

            if (!IsFiring)
                Play(controller.IsMoving ? Run : Idle, 0.06f);
        }

        private void Play(int stateHash, float fadeSeconds, float speed = 1f)
        {
            // 只在状态变化时切换，持续移动时跑步动画可以正常循环。
            if (stateHash == currentState)
                return;

            animator.speed = speed;
            animator.CrossFadeInFixedTime(stateHash, fadeSeconds, 0);
            currentState = stateHash;
        }

        public bool TryPlayFire()
        {
            if (!isActiveAndEnabled || currentState == Death ||
                controller.IsRolling || IsFiring || IsReplacingBattery)
                return false;

            if (fireClip == null)
            {
                return false;
            }

            fireUntil = Time.time + fireClip.length;
            animator.speed = 1f;
            animator.Play(Fire, 0, 0f);
            currentState = Fire;
            return true;
        }

        public void PlayDeath()
        {
            fireUntil = 0f;
            batterySwapUntil = 0f;
            currentState = Death;
            animator.speed = 1f; 
            animator.Play(Death, 0, 0f);
        }

        public bool CanPlayBatterySwap =>
            isActiveAndEnabled && batterySwapClip != null && currentState != Death &&
            !controller.IsRolling && !controller.HasQueuedRoll && !IsFiring && !IsReplacingBattery;

        public void PlayBatterySwap()
        {
            batterySwapUntil = Time.time + batterySwapClip.length;
            animator.speed = 1f;
            animator.Play(BatterySwap, 0, 0f);
            currentState = BatterySwap;
        }
    }
}