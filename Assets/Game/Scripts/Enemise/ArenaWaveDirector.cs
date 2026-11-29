using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class ArenaWaveDirector : MonoBehaviour
    {
        [Serializable]
        private struct WaveSettings
        {
            [Min(1)] public int minCount;
            [Min(1)] public int maxCount;
            [Range(0f, 1f)] public float rangedRatio;
        }

        [SerializeField] private ArenaEnemySpawner spawner;
        [Min(0.02f)]
        [SerializeField] private float spawnInterval = 0.25f;
        [SerializeField, Min(0f)] private float firstWaveDelay = 8f;
        [SerializeField, Min(0f)] private float waveBreak = 3f;
        [SerializeField] private WaveSettings[] waves =
        {
            new WaveSettings { minCount = 6, maxCount = 8, rangedRatio = 0f },
            new WaveSettings { minCount = 8, maxCount = 10, rangedRatio = 0.35f },
            new WaveSettings { minCount = 10, maxCount = 12, rangedRatio = 0.45f }
        };

        private readonly HashSet<ArenaEnemy> living = new();
        private int pendingMelee;
        private int pendingRanged;
        private float nextAttemptAt;

        public int CurrentWave { get; private set; }
        public int TotalWaves => waves.Length;
        public int WaveTarget { get; private set; }
        public int KillCount { get; private set; }
        public int PendingCount => pendingMelee + pendingRanged; 
        public int AliveCount => living.Count;
        public bool AllWavesCleared { get; private set; }

        public event Action WavesCleared;
        public event Action<int> WaveStarted;
        public event Action<ArenaEnemy> EnemyKilled;

        private void FixedUpdate()
        {
            if (AllWavesCleared || !spawner.PlayerAlive)
                return;

            // 配额全部生成，且存活集合清空，才进入下一波。
            if (PendingCount == 0)
            {
                if (AliveCount > 0)
                    return;

                if (CurrentWave == waves.Length)
                {
                    AllWavesCleared = true;
                    WavesCleared?.Invoke();
                    return;
                }

                BeginWave();
            }

            if (Time.time < nextAttemptAt)
                return;

            nextAttemptAt = Time.time + spawnInterval;
            bool ranged = UnityEngine.Random.Range(0, PendingCount) < pendingRanged;
            ArenaEnemy.EnemyKind kind = ranged
                ? ArenaEnemy.EnemyKind.Ranged
                : ArenaEnemy.EnemyKind.Melee;

            // 点位全被封住时保留配额，下个间隔再试。
            if (!spawner.TrySpawn(kind, out ArenaEnemy enemy))
                return;

            if (ranged)
                pendingRanged--;
            else
                pendingMelee--;

            living.Add(enemy);
            //跟踪敌人死亡事件，方便统计存活数量和击杀数
            enemy.Killed += OnEnemyKilled;
        }

        private void BeginWave()
        {
            WaveSettings settings = waves[CurrentWave];
            CurrentWave++;

            int minimum = Mathf.Max(1, settings.minCount);
            int maximum = Mathf.Max(minimum, settings.maxCount);
            WaveTarget = UnityEngine.Random.Range(minimum, maximum + 1);
            pendingRanged = Mathf.RoundToInt(WaveTarget * settings.rangedRatio);
            pendingMelee = WaveTarget - pendingRanged;
            nextAttemptAt = Time.time + (CurrentWave == 1 ? firstWaveDelay : waveBreak);
            WaveStarted?.Invoke(CurrentWave);
        }

        private void OnEnemyKilled(ArenaEnemy enemy)
        {
            if (!living.Remove(enemy))
                return;

            enemy.Killed -= OnEnemyKilled;
            KillCount++;
            EnemyKilled?.Invoke(enemy);
        }

        private void OnDestroy()
        {
            foreach (ArenaEnemy enemy in living)
            {
                if (enemy != null)
                    enemy.Killed -= OnEnemyKilled;
            }
        }
    }
}
