using System;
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
        private float? timeScaleBeforeFreeze;

        public RunResult Result { get; private set; }
        public bool IsPaused { get; private set; }

        public event Action<RunResult> Finished;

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

        private void OnDestroy() => RestoreTimeScale();

        public void SetPaused(bool paused)
        {
            if (Result != RunResult.Playing || IsPaused == paused)
                return;

            IsPaused = paused;
            if (paused)
            {
                FreezeTime();
                inputReader.PrepareForPause();
            }
            else
            {
                inputReader.BlockGameplayInputThisFrame();
                RestoreTimeScale();
            }
        }

        public void PrepareForSceneExit()
        {
            inputReader.enabled = false;
            RestoreTimeScale();
        }

        private void OnPlayerDied(DamageInfo _) => Finish(RunResult.OutOfHealth);
        private void OnBatteryDepleted() => Finish(RunResult.OutOfPower);
        private void OnWavesCleared() => Finish(RunResult.Won);

        private void Finish(RunResult result)
        {
            if (Result != RunResult.Playing)
                return;

            Result = result;
            IsPaused = false;
            battery.StopDraining();

            if (result == RunResult.OutOfPower)
            {
                inputReader.enabled = false;
                FreezeTime();
            }
            else
            {
                RestoreTimeScale();

                if (result == RunResult.Won)
                {
                    playerHealth.SetDamageBlocker(() => true);
                    inputReader.EnterVictoryMode();
                }
            }

            Finished?.Invoke(result);
        }

        private void FreezeTime()
        {
            // 暂停和断电共用一份时间快照，避免把 0 记成恢复值。
            timeScaleBeforeFreeze ??= Time.timeScale;
            Time.timeScale = 0f;
        }

        private void RestoreTimeScale()
        {
            if (!timeScaleBeforeFreeze.HasValue)
                return;

            Time.timeScale = timeScaleBeforeFreeze.Value;
            timeScaleBeforeFreeze = null;
        }
    }
}