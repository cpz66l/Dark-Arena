using Game.Combat;
using Game.Enemies;
using Game.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Player
{
    public sealed class CombatHud : MonoBehaviour
    {
        [Header("状态来源")]
        [SerializeField] private Health health;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private ArenaWaveDirector waveDirector;
        [SerializeField] private ArenaPlayerController playerController;

        [Header("玩家状态")]
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Slider rollCooldownSlider;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text spareCellsText;

        [Header("波次显示")]
        [SerializeField] private TMP_Text waveText;
        [SerializeField] private TMP_Text remainingEnemiesText;
        [SerializeField] private TMP_Text killCountText;

        private void OnEnable()
        {
            health.HealthChanged += RefreshHealth;
            inventory.Changed += RefreshInventory;
            waveDirector.WaveStarted += OnWaveStarted;
            waveDirector.EnemyKilled += OnEnemyKilled;
            waveDirector.WaveRestored += RefreshWave;

            RefreshHealth(health.CurrentHealth, health.MaxHealth);
            RefreshInventory();
            RefreshWave();
        }

        private void OnDisable()
        {
            health.HealthChanged -= RefreshHealth;
            inventory.Changed -= RefreshInventory;
            waveDirector.WaveStarted -= OnWaveStarted;
            waveDirector.EnemyKilled -= OnEnemyKilled;
            waveDirector.WaveRestored -= RefreshWave;
        }

        private void LateUpdate()
        {
            //更新翻滚冷却进度条
            rollCooldownSlider.SetValueWithoutNotify(playerController.RollReady01);
        }

        private void RefreshHealth(int current, int max)
        {
            float fill = (float)current / max;
            healthSlider.SetValueWithoutNotify(fill);
            healthText.text = $"{current} / {max}";
        }

        private void RefreshInventory()
        {
            ammoText.text = $"×{inventory.CountItem(WorldAmmoPickup.ItemId)}";
            spareCellsText.text = $"×{inventory.CountItem("cell")}";
        }

        private void OnWaveStarted(int _) => RefreshWave();
        private void OnEnemyKilled(ArenaEnemy _) => RefreshWave();

        private void RefreshWave()
        {
            int wave = waveDirector.CurrentWave;
            waveText.text = wave > 0
                ? $"第 {wave} / {waveDirector.TotalWaves} 波" : "准备中";

            // 怪物出生只会从待生成转入存活，剩余总数在击杀时才减少。
            int remaining = waveDirector.PendingCount + waveDirector.AliveCount;
            remainingEnemiesText.text = $"剩余 X{remaining}";
            killCountText.text = $"击败 X{waveDirector.KillCount}";
        }
    }
}