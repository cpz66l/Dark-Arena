using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Enemies;
using Game.Inventory;
using Game.Player;
using Pathfinding;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Performance
{
    [DefaultExecutionOrder(-10)]
    public sealed class ArenaStressRun : MonoBehaviour
    {
        public const string SceneName = "StressArena";
        private const int Seed = 20261130;
        private const int SpawnPerFrame = 32;
        private const float SafeRadius = 9f;
        private const float EnemyRadius = 0.72f;
        private const float WarmupSeconds = 5f;
        private const float SampleSeconds = 30f;

        [SerializeField] private ArenaWaveDirector waves;
        [SerializeField] private Health playerHealth;
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private FlashlightBattery battery;
        [SerializeField] private LayerMask wallMask;
        [SerializeField] private LayerMask enemyMask;
        [SerializeField] private TMP_Text statusText;

        private static int target = 100;
        private static int frameLimit;
        private static bool useSharedPaths;

        private readonly List<Vector2> candidates = new();
        private ArenaStressMetrics metrics;
        private SharedEnemyPaths sharedPaths;
        private int candidateIndex;
        private int rangedAlive;
        private int fixedTick;
        private int nextRouteSlot;
        private int meleeAttacks;
        private int rangedShots;
        private int playerHits;
        private int chasing;
        private int attacking;
        private int participated;
        private int previousFrameLimit;
        private int previousVSync;
        private float warmupElapsed;
        private float sampleElapsed;
        private float nextStatusAt;
        private bool configured;
        private bool reachedTarget;
        private bool sampling;
        private bool finished;
        private string reportStatus;

        internal float TrackingRange { get; private set; }
        internal bool UsesSharedPaths => sharedPaths != null;
        internal int SharedVersion => sharedPaths?.Version ?? 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOptions()
        {
            target = 100;
            frameLimit = 0;
            useSharedPaths = false;
        }

        public static void StartTier(int enemyCount, bool sharedPaths, int requestedFrameLimit)
        {
            target = enemyCount;
            useSharedPaths = sharedPaths;
            frameLimit = requestedFrameLimit;
            SceneManager.LoadScene(SceneName);
        }

        private void Awake()
        {
            // 压测接管刷怪节奏，仍由波次导演记录存活、击杀和死亡掉落。
            waves.BeginStress(target);
            previousVSync = QualitySettings.vSyncCount;
            previousFrameLimit = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = frameLimit > 0 ? frameLimit : -1;
        }

        private void Start()
        {
            battery.StopDraining();
            playerInventory.AddItem(WorldAmmoPickup.ItemId, 120);
            metrics = new ArenaStressMetrics(target, useSharedPaths, frameLimit, Seed);
            waves.EnemyKilled += OnEnemyKilled;
            playerHealth.Damaged += OnPlayerDamaged;

            var astar = AstarPath.active;
            GridGraph grid = astar != null ? astar.data.gridGraph : null;
            if (grid == null || grid.nodes == null)
            {
                Fail("StressArena needs a scanned GridGraph.");
                return;
            }

            astar.logPathResults = PathLog.OnlyErrors;
            TrackingRange = new Vector2(grid.width, grid.depth).magnitude * grid.nodeSize + 2f;
            if (useSharedPaths)
                sharedPaths = new SharedEnemyPaths(grid);

            Physics2D.SyncTransforms();
            int initialCapacity = BuildSpawnPoints(grid);
            if (initialCapacity < target)
            {
                Fail($"Only {initialCapacity} usable spawn points for {target} enemies.");
                return;
            }

            configured = true;
            RefreshStatus();
        }

        private int BuildSpawnPoints(GridGraph grid)
        {
            Vector2 playerPosition = playerHealth.transform.position;
            GraphNode start = AstarPath.active.GetNearest(playerPosition, NNConstraint.Default).node;
            if (start == null)
                return 0;

            // 0.5 单位网格上每隔三格取一点，初始间距至少 1.5 单位。
            int step = Mathf.CeilToInt(1.5f / grid.nodeSize);
            int initialCapacity = 0;
            for (int z = step / 2; z < grid.depth; z += step)
            {
                for (int x = step / 2; x < grid.width; x += step)
                {
                    GridNodeBase node = grid.GetNode(x, z);
                    if (!node.Walkable || node.Area != start.Area)
                        continue;

                    Vector2 point = (Vector3)node.position;
                    if (Physics2D.OverlapCircle(point, EnemyRadius, wallMask))
                        continue;

                    candidates.Add(point);
                    if ((point - playerPosition).sqrMagnitude > SafeRadius * SafeRadius)
                        initialCapacity++;
                }
            }

            var random = new System.Random(Seed);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (candidates[i], candidates[other]) = (candidates[other], candidates[i]);
            }

            return initialCapacity;
        }

        private void FixedUpdate() => fixedTick++;

        private void Update()
        {
            if (!configured || Time.timeScale <= 0f)
                return;

            if (playerHealth.IsDead)
            {
                Fail("Player died before the stress run finished.");
                return;
            }

            if (sharedPaths != null && sharedPaths.Refresh(playerHealth.transform.position, out double buildSeconds))
                metrics.RecordSharedBuild(buildSeconds);

            MaintainPopulation();

            float delta = Time.unscaledDeltaTime;
            if (!reachedTarget && waves.AliveCount == target)
            {
                reachedTarget = true;
                metrics.ReachTarget();
            }
            else if (reachedTarget && !sampling && !finished)
            {
                warmupElapsed += delta;
                if (warmupElapsed >= WarmupSeconds)
                {
                    metrics.BeginSample();
                    meleeAttacks = rangedShots = playerHits = 0;
                    sampling = true;
                }
            }

            if (Time.unscaledTime >= nextStatusAt)
            {
                waves.CountStressActivity(out chasing, out attacking, out participated);
                RefreshStatus();
                nextStatusAt = Time.unscaledTime + 0.25f;
            }

            if (!sampling)
                return;

            metrics.RecordFrame(delta, waves.AliveCount, chasing, attacking, participated);
            sampleElapsed += delta;
            if (sampleElapsed >= SampleSeconds)
                FinishSample();
        }

        private void MaintainPopulation()
        {
            int limit = Mathf.Min(target - waves.AliveCount, SpawnPerFrame);
            if (limit == 0)
                return;

            Vector2 playerPosition = playerHealth.transform.position;
            int spawned = 0;
            int rangedTarget = target * 3 / 10;
            // 每个位置一个游标。每帧最多检查候选列表一轮，避免占位时重复扫描。
            for (int attempt = 0; attempt < candidates.Count && spawned < limit; attempt++)
            {
                Vector2 position = candidates[candidateIndex];
                candidateIndex = (candidateIndex + 1) % candidates.Count;
                if ((position - playerPosition).sqrMagnitude <= SafeRadius * SafeRadius ||
                    Physics2D.OverlapCircle(position, EnemyRadius, enemyMask))
                    continue;

                int alive = waves.AliveCount;
                bool ranged = rangedAlive < rangedTarget &&
                    (alive - rangedAlive >= target - rangedTarget || alive % 10 >= 7);
                ArenaEnemy.EnemyKind kind = ranged ? ArenaEnemy.EnemyKind.Ranged : ArenaEnemy.EnemyKind.Melee;
                waves.SpawnStressEnemy(kind, position, this);
                if (ranged)
                    rangedAlive++;
                spawned++;
            }
        }

        private void OnEnemyKilled(ArenaEnemy enemy)
        {
            if (enemy.Kind == ArenaEnemy.EnemyKind.Ranged)
                rangedAlive--;
        }

        private void OnPlayerDamaged(DamageInfo _) => playerHits++;

        internal void CountAttack(ArenaEnemy.EnemyKind kind)
        {
            if (kind == ArenaEnemy.EnemyKind.Ranged)
                rangedShots++;
            else
                meleeAttacks++;
        }

        internal int TakeRouteSlot() => nextRouteSlot++ & 7;
        internal bool CanRefreshRoute(int slot) => (fixedTick & 7) == slot;

        internal ABPath TraceSharedPath(Vector2 position)
        {
            PathRequested();
            double started = Time.realtimeSinceStartupAsDouble;
            ABPath route = sharedPaths.Trace(position);
            PathFinished(Time.realtimeSinceStartupAsDouble - started, route != null);
            return route;
        }

        internal void PathRequested() => metrics?.RequestPath();
        internal void PathFinished(double seconds, bool success) => metrics?.FinishPath(seconds, success);
        internal void PathCanceled() => metrics?.CancelPath();

        private void FinishSample()
        {
            sampling = false;
            finished = true;
            try
            {
                string path = metrics.WriteReport(meleeAttacks, rangedShots, playerHits);
                reportStatus = $"CSV: StressReports/{System.IO.Path.GetFileName(path)}";
                Debug.Log($"Stress CSV: {path}", this);
            }
            catch (Exception error)
            {
                reportStatus = "CSV write failed. See Player.log.";
                Debug.LogError($"Stress CSV write failed: {error.Message}", this);
            }
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            string strategy = useSharedPaths ? "B Shared" : "A A*";
            string state = reportStatus ?? (sampling ? $"Sample {sampleElapsed:0}/{SampleSeconds:0}s" :
                reachedTarget ? $"Warm-up {warmupElapsed:0}/{WarmupSeconds:0}s" : "Spawning");
            statusText.text = $"{strategy}   Alive {waves.AliveCount}/{target}   Chase {chasing}   Attack {attacking}\n{state}";
        }

        private void Fail(string message)
        {
            configured = false;
            reportStatus = message;
            RefreshStatus();
            Debug.LogError(message, this);
        }

        private void OnDestroy()
        {
            waves.EnemyKilled -= OnEnemyKilled;
            playerHealth.Damaged -= OnPlayerDamaged;
            metrics?.Dispose();
            Application.targetFrameRate = previousFrameLimit;
            QualitySettings.vSyncCount = previousVSync;
        }
    }
}
