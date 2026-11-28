using Game.Combat;
using Game.Enemies;
using Game.Player;
using UnityEngine;

namespace Game
{
    public sealed class ArenaRun : MonoBehaviour
    {
        public enum RunResult { Playing, Won, OutOfHealth, OutOfPower }

        [SerializeField] private Health playerHealth;
        [SerializeField] private FlashlightBattery battery;
        [SerializeField] private ArenaWaveDirector waves;

        private InputReader inputReader;
        private float timeScaleBeforeFailure;

        public RunResult Result { get; private set; }

        private void Awake() => inputReader = playerHealth.GetComponent<InputReader>();

        private void OnEnable()
        {
            playerHealth.Died += OnPlayerDied;
            battery.Depleted += OnBatteryDepleted;
            waves.WavesCleared += OnWavesCleared;
        }

        private void OnDisable()
        {
            playerHealth.Died -= OnPlayerDied;
            battery.Depleted -= OnBatteryDepleted;
            waves.WavesCleared -= OnWavesCleared;
        }

        private void OnDestroy()
        {
            if (Result == RunResult.OutOfPower)
                Time.timeScale = timeScaleBeforeFailure;
        }

        private void OnPlayerDied(DamageInfo _) => Finish(RunResult.OutOfHealth);
        private void OnBatteryDepleted() => Finish(RunResult.OutOfPower);
        private void OnWavesCleared() => Finish(RunResult.Won);

        private void Finish(RunResult result)
        {
            // 首个结束条件决定结果。
            if (Result != RunResult.Playing)
                return;

            Result = result;
            battery.StopDraining();

            if (result == RunResult.OutOfPower)
            {
                inputReader.enabled = false;
                timeScaleBeforeFailure = Time.timeScale;
                Time.timeScale = 0f;
            }
            else if (result == RunResult.Won)
            {
                // 清完波次后仍可拾取，场上残留的敌弹不会打断收尾。
                playerHealth.SetDamageBlocker(() => true);
            }
        }
    }
}