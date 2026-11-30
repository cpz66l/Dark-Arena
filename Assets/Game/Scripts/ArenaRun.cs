using System;
using System.Collections.Generic;
using System.IO;
using Game.Combat;
using Game.Enemies;
using Game.Inventory;
using Game.Persistence;
using Game.Performance;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game
{
    public sealed class ArenaRun : MonoBehaviour
    {
        public enum RunResult { Playing, Won, OutOfHealth, OutOfPower }

        [SerializeField] private Health playerHealth;
        [SerializeField] private FlashlightBattery battery;
        [SerializeField] private ArenaWaveDirector waves;

        private InputReader inputReader;
        private PlayerInventory inventory;
        private ArenaPlayerController playerController;
        private ArenaSupplySpawner supplySpawner;
        private string runId;
        private bool hasPersistedRun;
        private float? timeScaleBeforeFreeze;

        public RunResult Result { get; private set; }
        public bool IsPaused { get; private set; }

        public event Action<RunResult> Finished;

        private bool IsStressScene => gameObject.scene.name == ArenaStressRun.SceneName;

        private void Awake()
        {
            inputReader = playerHealth.GetComponent<InputReader>();
            inventory = playerHealth.GetComponent<PlayerInventory>();
            playerController = playerHealth.GetComponent<ArenaPlayerController>();
            supplySpawner = FindObjectOfType<ArenaSupplySpawner>();
            runId = Guid.NewGuid().ToString("N");
        }

        private void Start()
        {
            if (IsStressScene)
                return;

            RunSnapshot snapshot = SceneMenuActions.TakePendingContinue();
            if (snapshot == null)
                return;

            try
            {
                RestoreRun(snapshot);
                inputReader.BlockGameplayInputThisFrame();
                Time.timeScale = 1f;
            }
            catch (Exception error)
            {
                SceneMenuActions.RejectContinue(snapshot.runId);
                Debug.LogError($"恢复对局失败，存档仍可保留：{error.Message}", this);
                inputReader.enabled = false;
                // 退出未完成恢复的 Arena 时，由 OnDestroy 解冻主菜单。
                timeScaleBeforeFreeze = 1f;
                SceneManager.LoadScene("MainMenu");
            }
        }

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

        public bool TrySaveRun()
        {
            if (IsStressScene)
                return true;

            if (Result != RunResult.Playing)
                return TryDiscardRunSave();

            try
            {
                var slots = new List<SlotSave>();
                for (int index = 0; index < PlayerInventory.Capacity; index++)
                {
                    var slot = inventory.GetSlot(index);
                    if (!slot.IsEmpty)
                    {
                        slots.Add(new SlotSave { index = index, itemId = slot.ItemId, quantity = slot.Quantity });
                    }
                }

                var snapshot = new RunSnapshot
                {
                    runId = runId,
                    sceneName = gameObject.scene.name,
                    player = new PlayerSave
                    {
                        position = playerController.SavedPosition,
                        aimDegrees = playerController.AimDegrees,
                        health = playerHealth.CurrentHealth,
                        batterySeconds = battery.RemainingSeconds,
                        rollReadyDelay = playerController.RollReadyDelay,
                        slots = slots.ToArray()
                    },
                    wave = waves.CaptureSave(),
                    supply = supplySpawner.CaptureSave()
                };
                ValidateSnapshot(snapshot);
                RunSaveStore.Save(snapshot);
                hasPersistedRun = true;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogError($"保存对局失败，保留当前游戏：{error.Message}", this);
                return false;
            }
        }

        public bool TryDiscardRunSave()
        {
            if (IsStressScene || !hasPersistedRun)
                return true;

            try
            {
                RunSaveStore.Clear(runId);
                hasPersistedRun = false;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogError($"结束已保存的对局失败：{error.Message}", this);
                return false;
            }
        }

        private void ValidateSnapshot(RunSnapshot snapshot)
        {
            var state = snapshot.player;
            if (snapshot.sceneName != gameObject.scene.name ||
                !IsFinite(state.position.x) || !IsFinite(state.position.y) ||
                !IsFinite(state.aimDegrees) || state.health <= 0 || state.health > playerHealth.MaxHealth ||
                !IsFinite(state.batterySeconds) || state.batterySeconds <= 0f ||
                state.batterySeconds > battery.FullBatterySeconds ||
                !IsFinite(state.rollReadyDelay) || state.rollReadyDelay < 0f)
            {
                throw new InvalidDataException("存档场景或玩家状态与当前对局不兼容。");
            }

            inventory.ValidateSavedSlots(state.slots);
            waves.ValidateSave(snapshot.wave);
            supplySpawner.ValidateSave(snapshot.supply);
        }

        private void RestoreRun(RunSnapshot snapshot)
        {
            ValidateSnapshot(snapshot);
            var state = snapshot.player;
            playerController.RestorePose(state.position, state.aimDegrees, state.rollReadyDelay);
            playerHealth.RestoreCurrentHealth(state.health);
            battery.RestoreRemainingSeconds(state.batterySeconds);
            inventory.RestoreSavedSlots(state.slots);
            waves.RestoreSave(snapshot.wave);
            supplySpawner.RestoreSave(snapshot.supply);
            Physics2D.SyncTransforms();

            runId = snapshot.runId;
            hasPersistedRun = true;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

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

            TryDiscardRunSave();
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