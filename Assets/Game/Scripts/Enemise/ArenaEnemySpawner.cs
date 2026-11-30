using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Persistence;
using Game.Performance;
using Game.Pooling;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class ArenaEnemySpawner : MonoBehaviour
    {
        [SerializeField] private Health player;
        [SerializeField] private PrefabPool combatPool;
        [SerializeField] private ArenaEnemy meleePrefab;
        [SerializeField] private ArenaEnemy rangedPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private LayerMask enemyMask;
        [Min(0f)][SerializeField] private float safeRadius = 3f;
        [Min(0f)][SerializeField] private float spawnRadius = 0.7f;

        private readonly List<Transform> candidates = new();

        public bool PlayerAlive => player != null && !player.IsDead;

        public bool TrySpawn(ArenaEnemy.EnemyKind kind, out ArenaEnemy enemy)
        {
            enemy = null;
            if (!PlayerAlive || spawnPoints == null)
                return false;

            Vector2 playerPosition = player.transform.position;
            float safeRadiusSquared = safeRadius * safeRadius;
            candidates.Clear();

            foreach (Transform point in spawnPoints)
            {
                if (point == null || !point.gameObject.activeInHierarchy)
                    continue;

                Vector2 position = point.position;
                if ((position - playerPosition).sqrMagnitude <= safeRadiusSquared)
                    continue;

                // 手摆点保证地形可用。这里只检查当前是否有敌人占位。
                if (Physics2D.OverlapCircle(position, spawnRadius, enemyMask) != null)
                    continue;

                candidates.Add(point);
            }

            if (candidates.Count == 0)
                return false;

            Transform pointToUse = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            enemy = SpawnAt(kind, pointToUse.position, Quaternion.identity);
            return true;
        }

        internal void ValidateEnemySave(EnemySave save)
        {
            if (!Enum.IsDefined(typeof(ArenaEnemy.EnemyKind), save.kind) ||
                !IsFinite(save.position.x) || !IsFinite(save.position.y) || !IsFinite(save.position.z) ||
                !IsFinite(save.rotation) || !IsFinite(save.facingAngle))
            {
                throw new ArgumentException("Invalid enemy type or pose in saved wave.", nameof(save));
            }

            ArenaEnemy prefab = PrefabFor((ArenaEnemy.EnemyKind)save.kind);
            Health health = prefab != null ? prefab.GetComponent<Health>() : null;
            if (health == null)
                throw new InvalidOperationException("The configured enemy prefab is missing Health.");
            if (save.health <= 0 || save.health > health.MaxHealth)
                throw new ArgumentException("Invalid enemy health in saved wave.", nameof(save));
        }

        internal ArenaEnemy RestoreEnemy(EnemySave save) => SpawnAt(
            (ArenaEnemy.EnemyKind)save.kind, save.position, Quaternion.Euler(0f, 0f, save.rotation), save);

        internal void ReturnRestoredEnemy(ArenaEnemy enemy) => combatPool.Return(enemy);

        internal ArenaEnemy SpawnForStress(ArenaEnemy.EnemyKind kind, Vector2 position, ArenaStressRun stress) =>
            SpawnAt(kind, position, Quaternion.identity, stress: stress);

        private ArenaEnemy SpawnAt(ArenaEnemy.EnemyKind kind, Vector3 position, Quaternion rotation,
            EnemySave? save = null, ArenaStressRun stress = null)
        {
            ArenaEnemy enemy = combatPool.RentInactive(PrefabFor(kind), position, rotation);
            try
            {
                enemy.Spawn(player, combatPool, stress);
                if (save.HasValue)
                    enemy.RestoreSave(save.Value);
                return enemy;
            }
            catch
            {
                combatPool.Return(enemy);
                throw;
            }
        }

        private ArenaEnemy PrefabFor(ArenaEnemy.EnemyKind kind) =>
            kind == ArenaEnemy.EnemyKind.Melee ? meleePrefab : rangedPrefab;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}