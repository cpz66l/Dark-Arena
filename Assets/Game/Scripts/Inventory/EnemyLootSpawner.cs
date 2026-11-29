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
        [SerializeField] private WorldAmmoPickup ammoPrefab;
        [SerializeField] private LayerMask wallMask;
        [SerializeField] private float scatterDistance = 0.65f;// 掉落散开距离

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

                //计算掉落数量
                int countRange = rule.maxQuantity - rule.minQuantity + 1;
                int quantity = rule.minQuantity + Random.Range(0, countRange);
                // 计算掉落位置
                Vector3 position = GetDropPosition(origin, dropIndex++);
                // 从对象池中获取掉落物体并初始化
                var item = itemsById[rule.itemId];
                if (rule.itemId == WorldAmmoPickup.ItemId)
                {
                    var ammo = combatPool.RentInactive(ammoPrefab, position, Quaternion.identity);
                    ammo.Spawn(combatPool, item, quantity);
                    continue;
                }

                var pickup = combatPool.RentInactive(dropPrefab, position, Quaternion.identity);
                pickup.Spawn(combatPool, item, quantity);
            }
        }

        // 计算掉落位置，错开散开
        private Vector3 GetDropPosition(Vector3 origin, int index)
        {
            if (index == 0)
                return origin;
            // 斐波那契散点算法，避免掉落物重叠。
            float angle = index * 137.5f * Mathf.Deg2Rad;

            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // 多个掉落在同一尸体附近错开，遇到墙就缩短距离。
            RaycastHit2D wall = Physics2D.CircleCast(
                origin, pickupRadius, direction, scatterDistance, wallMask);//用原散落距离去检测墙体，检测到就必须要缩短掉落距离

            float distance = wall.collider == null? scatterDistance : Mathf.Max(0f, wall.distance - 0.02f);

            return origin + (Vector3)(direction * distance);
        }
    }
}