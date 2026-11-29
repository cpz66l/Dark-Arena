using System;
using Game.Inventory;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Player
{
    [RequireComponent(typeof(PlayerInventory), typeof(PlayerActionPlayer))]
    public sealed class FlashlightBattery : MonoBehaviour
    {
        private const string BatteryItemId = "cell";

        [SerializeField, Min(1f)] private float fullBatterySeconds = 120f;
        [SerializeField, Range(0.01f, 0.99f)] private float lowChargeThreshold = 0.25f;
        [SerializeField] private Light2D[] flashlightLights;

        private PlayerInventory inventory;
        private PlayerActionPlayer actions;
        private float remainingSeconds;
        private bool draining = true;

        public float RemainingSeconds => remainingSeconds;
        public float FullBatterySeconds => fullBatterySeconds;
        public float Charge01 => remainingSeconds / fullBatterySeconds;
        public bool IsLow => remainingSeconds > 0f && Charge01 <= lowChargeThreshold;
        public bool HasSpare => inventory.HasItem(BatteryItemId);
        public bool IsReplacing => actions.IsReplacingBattery;

        public event Action Depleted;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            actions = GetComponent<PlayerActionPlayer>();
            remainingSeconds = fullBatterySeconds;
        }

        private void Update()
        {
            if (!draining)
                return;

            // 按游戏时间耗电，暂停时 deltaTime 为 0。
            remainingSeconds = Mathf.Max(0f, remainingSeconds - Time.deltaTime);
            if (remainingSeconds > 0f)
                return;

            StopDraining();
            foreach (Light2D light in flashlightLights)
                light.enabled = false;

            Depleted?.Invoke();
        }

        public bool TryReplaceBattery()
        {
            if (!draining || !IsLow || Time.timeScale == 0f ||
                !actions.CanPlayBatterySwap || !inventory.TryConsumeOne(BatteryItemId))
                return false;

            remainingSeconds = fullBatterySeconds;
            actions.PlayBatterySwap();
            return true;
        }

        public void RestoreRemainingSeconds(float seconds)
        {
            remainingSeconds = seconds;
            draining = true;
        }

        public void StopDraining() => draining = false;
    }
}