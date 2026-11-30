using System;
using System.Collections.Generic;
using Game.Persistence;
using Game.Performance;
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
        private bool stressMode;
        public int TotalWaves => stressMode ? 1 : waves.Length;
        public int WaveTarget { get; private set; }
        public int KillCount { get; private set; }
        public int PendingCount => pendingMelee + pendingRanged; 
        public int AliveCount => living.Count;
        public bool AllWavesCleared { get; private set; }

        public event Action WavesCleared;
        public event Action<int> WaveStarted;
        public event Action<ArenaEnemy> EnemyKilled;
        public event Action WaveRestored;

        public WaveSave CaptureSave()
        {
            var enemies = new EnemySave[living.Count];
            int i = 0;
            foreach (ArenaEnemy enemy in living)
                enemies[i++] = enemy.CaptureSave();

            return new WaveSave
            {
                currentWave = CurrentWave,
                waveTarget = WaveTarget,
                killCount = KillCount,
                pendingMelee = pendingMelee,
                pendingRanged = pendingRanged,
                spawnDelay = Mathf.Max(0f, nextAttemptAt - Time.time),
                enemies = enemies
            };
        }

        public void ValidateSave(WaveSave save)
        {
            if (save == null)
                throw new ArgumentNullException(nameof(save));

            if (save.currentWave < 0 || save.currentWave > TotalWaves || save.killCount < 0 ||
                save.pendingMelee < 0 || save.pendingRanged < 0 || save.enemies == null ||
                save.spawnDelay < 0f || float.IsNaN(save.spawnDelay) || float.IsInfinity(save.spawnDelay))
            {
                throw new ArgumentException("Invalid saved wave counters or timing.", nameof(save));
            }

            long remaining = (long)save.pendingMelee + save.pendingRanged + save.enemies.Length;
            if (save.currentWave == 0)
            {
                if (remaining != 0 || save.waveTarget != 0 || save.killCount != 0 || save.spawnDelay != 0f)
                    throw new ArgumentException("A saved arena before its first wave cannot have wave progress.", nameof(save));
                return;
            }

            long killedThisWave = save.waveTarget - remaining;
            if (save.waveTarget <= 0 || killedThisWave < 0 || save.killCount < killedThisWave ||
                (save.currentWave == 1 && save.killCount != killedThisWave))
            {
                throw new ArgumentException("Saved wave counts do not match its remaining enemies.", nameof(save));
            }

            foreach (EnemySave enemy in save.enemies)
                spawner.ValidateEnemySave(enemy);
        }

        public void RestoreSave(WaveSave save)
        {
            ValidateSave(save);
            if (CurrentWave != 0 || PendingCount != 0 || AliveCount != 0 || AllWavesCleared)
                throw new InvalidOperationException("Wave saves must be restored before the arena starts.");

            try
            {
                foreach (EnemySave enemy in save.enemies)
                    RegisterLiving(spawner.RestoreEnemy(enemy));
            }
            catch
            {
                // 任何一只恢复失败时，都归还该批次已借出的敌人。
                foreach (ArenaEnemy enemy in living)
                {
                    enemy.Killed -= OnEnemyKilled;
                    spawner.ReturnRestoredEnemy(enemy);
                }
                living.Clear();
                throw;
            }

            CurrentWave = save.currentWave;
            WaveTarget = save.waveTarget;
            KillCount = save.killCount;
            pendingMelee = save.pendingMelee;
            pendingRanged = save.pendingRanged;
            nextAttemptAt = Time.time + save.spawnDelay;

            // 只刷新读者。真正开始下一波时才由 WaveStarted 发放补给。
            WaveRestored?.Invoke();
        }

        internal void BeginStress(int count)
        {
            stressMode = true;
            enabled = false;
            CurrentWave = 1;
            WaveTarget = count;
        }

        internal void SpawnStressEnemy(ArenaEnemy.EnemyKind kind, Vector2 position, ArenaStressRun stress) =>
            RegisterLiving(spawner.SpawnForStress(kind, position, stress));

        internal void CountStressActivity(out int chasing, out int attacking, out int participated)
        {
            chasing = attacking = participated = 0;
            foreach (ArenaEnemy enemy in living)
            {
                if (enemy.StressChasing) chasing++;
                if (enemy.StressAttacking) attacking++;
                if (enemy.StressParticipated) participated++;
            }
        }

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

            RegisterLiving(enemy);
        }

        private void RegisterLiving(ArenaEnemy enemy)
        {
            // 每只敌人在本次借出期间只订阅一次死亡事件。
            if (living.Add(enemy))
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
