using System.Collections.Generic;
using Game.Enemies;
using Game.Pooling;
using UnityEngine;

namespace Game.Inventory
{
    public sealed class EnemyLootSpawner : MonoBehaviour
    {
        [SerializeField] private ArenaWaveDirector director;
        [SerializeField] private ItemLootCatalog catalog;
        [SerializeField] private PrefabPool combatPool;
        [SerializeField] private WorldLootPickup dropPrefab;
        [SerializeField] private LayerMask wallMask;
        [SerializeField] private float scatterDistance = 0.65f;

        private readonly Dictionary<string, ItemLootCatalog.Item> itemsById = new();
        private float pickupRadius;

        private void Awake()
        {
            foreach (var item in catalog.Items)
                itemsById.Add(item.id, item);

            pickupRadius = dropPrefab.GetComponent<CircleCollider2D>().radius;
        }

        private void OnEnable() => director.EnemyKilled += SpawnLoot;
        private void OnDisable() => director.EnemyKilled -= SpawnLoot;

        private void SpawnLoot(ArenaEnemy enemy)
        {
            Vector3 origin = enemy.transform.position;
            int dropIndex = 0;

            foreach (var rule in catalog.Loot)
            {
                if (rule.enemy != enemy.Kind || rule.chance <= 0f)
                    continue;

                // 每行独立掷骰，概率为 1 的行必掉。
                if (rule.chance < 1f && Random.value >= rule.chance)
                    continue;

                int countRange = rule.maxQuantity - rule.minQuantity + 1;
                int quantity = rule.minQuantity + Random.Range(0, countRange);
                Vector3 position = GetDropPosition(origin, dropIndex++);
                var pickup = combatPool.RentInactive(dropPrefab, position, Quaternion.identity);
                pickup.Spawn(combatPool, itemsById[rule.itemId], quantity);
            }
        }

        private Vector3 GetDropPosition(Vector3 origin, int index)
        {
            if (index == 0)
                return origin;

            float angle = index * 137.5f * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // 多个掉落在同一尸体附近错开，遇到墙就缩短距离。
            RaycastHit2D wall = Physics2D.CircleCast(
                origin, pickupRadius, direction, scatterDistance, wallMask);
            float distance = wall.collider == null
                ? scatterDistance
                : Mathf.Max(0f, wall.distance - 0.02f);
            return origin + (Vector3)(direction * distance);
        }
    }
}