using System.Collections.Generic;
using Game.Combat;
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

            Transform pointToUse = candidates[Random.Range(0, candidates.Count)];
            ArenaEnemy prefab = kind == ArenaEnemy.EnemyKind.Melee ? meleePrefab : rangedPrefab;
            enemy = combatPool.RentInactive(prefab, pointToUse.position, Quaternion.identity);
            enemy.Spawn(player, combatPool);
            return true;
        }
    }
}