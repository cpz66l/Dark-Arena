using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Combat;
using Game.Enemies;
using Game.Persistence;
using Game.Pooling;
using Pathfinding;
using UnityEngine;

namespace Game.Inventory
{
    public sealed class ArenaSupplySpawner : MonoBehaviour
    {
        private static readonly int[] AmmoPacksPerWave = { 2, 3, 3 };
        private const int AmmoPerPack = 5;
        private const float ResupplyDelay = 12f;

        [SerializeField] private ArenaRun arenaRun;
        [SerializeField] private ArenaWaveDirector waves;
        [SerializeField] private PlayerWeapon weapon;
        [SerializeField] private Transform supplyPoints;
        [SerializeField] private PrefabPool pool;
        [SerializeField] private ItemLootCatalog catalog;
        [UnityEngine.Serialization.FormerlySerializedAs("gunPrefab")]
        [SerializeField] private WorldAmmoPickup ammoPrefab;
        [SerializeField] private WorldLootPickup cellPrefab;
        [SerializeField] private LayerMask wallMask;

        private readonly Dictionary<Transform, Component> ground = new();
        private readonly Dictionary<string, Transform> pointsById = new();
        private readonly List<Transform> candidates = new();
        private readonly List<Collider2D> nearbyPickups = new();
        private readonly List<WorldLootPickup> activeLoot = new();
        private readonly List<WorldAmmoPickup> activeAmmo = new();
        private readonly ContactFilter2D pickupFilter = new() { useTriggers = true };
        private readonly NNConstraint walkable = NNConstraint.Default;

        private Transform player;
        private PlayerInventory inventory;
        private Dictionary<string, ItemLootCatalog.Item> itemsById;
        private ItemLootCatalog.Item ammoItem;
        private ItemLootCatalog.Item cellItem;
        private int pendingAmmoPacks;
        private bool cellPending = true;
        private Transform lastCellSpot;
        private float nextCheck;
        private float emergencyDueAt = -1f;

        private void Awake()
        {
            player = weapon.GetComponentInParent<Rigidbody2D>().transform;
            inventory = player.GetComponent<PlayerInventory>();
            itemsById = catalog.Items.ToDictionary(item => item.id);
            ammoItem = itemsById[WorldAmmoPickup.ItemId];
            cellItem = itemsById["cell"];

            foreach (Transform point in supplyPoints)
                pointsById.Add(point.name, point);
        }

        private void OnEnable() => waves.WaveStarted += QueueWaveSupplies;
        private void OnDisable() => waves.WaveStarted -= QueueWaveSupplies;

        private void QueueWaveSupplies(int wave)
        {
            pendingAmmoPacks += AmmoPacksPerWave[wave - 1];
            nextCheck = Time.time;
        }

        private void Update()
        {
            if (arenaRun.Result != ArenaRun.RunResult.Playing ||
                Time.timeScale == 0f || Time.time < nextCheck)
                return;

            nextCheck = Time.time + 0.25f;

            // 先完成普通配额。同一批生成时，已经选过的点立即占位。
            while (pendingAmmoPacks > 0 && PickSpot() is Transform ammoSpot)
            {
                SpawnAmmo(ammoSpot);
                pendingAmmoPacks--;
            }

            if (cellPending && CanSpawnMapCell() && PickSpot(excluded: lastCellSpot) is Transform cellSpot)
            {
                lastCellSpot = cellSpot;
                cellPending = false;
                SpawnPickup(cellItem, 1, cellSpot.position, cellSpot);
            }

            CheckEmergencyAmmo();
        }

        public SupplySave CaptureSave()
        {
            pool.GetComponentsInChildren(false, activeLoot);
            pool.GetComponentsInChildren(false, activeAmmo);
            var pickups = new List<PickupSave>(activeLoot.Count + activeAmmo.Count);

            foreach (WorldLootPickup pickup in activeLoot)
            {
                if (!pickup.IsAvailable)
                    continue;

                pickups.Add(new PickupSave
                {
                    itemId = pickup.ItemId,
                    quantity = pickup.RemainingQuantity,
                    position = pickup.transform.position,
                    supplyPointId = pickup.SupplyPointId
                });
            }

            foreach (WorldAmmoPickup pickup in activeAmmo)
            {
                if (!pickup.IsAvailable)
                    continue;

                pickups.Add(new PickupSave
                {
                    itemId = WorldAmmoPickup.ItemId,
                    quantity = pickup.RemainingQuantity,
                    position = pickup.transform.position,
                    supplyPointId = pickup.SupplyPointId
                });
            }

            return new SupplySave
            {
                pendingAmmoPacks = pendingAmmoPacks,
                cellPending = cellPending,
                lastCellPointId = lastCellSpot != null ? lastCellSpot.name : null,
                emergencyDelay = emergencyDueAt < 0f ? -1f
                    : Mathf.Clamp(emergencyDueAt - Time.time, 0f, ResupplyDelay),
                pickups = pickups.ToArray()
            };
        }

        public void ValidateSave(SupplySave save)
        {
            if (save == null || save.pickups == null)
                throw new InvalidDataException("补给存档缺少拾取物列表。");

            float delay = save.emergencyDelay;
            if (save.pendingAmmoPacks < 0 || !IsFinite(delay) ||
                (delay < 0f && delay != -1f) || delay > ResupplyDelay)
                throw new InvalidDataException("补给配额或应急倒计时无效。");

            if (!string.IsNullOrEmpty(save.lastCellPointId) &&
                !pointsById.ContainsKey(save.lastCellPointId))
                throw new InvalidDataException($"找不到上次电池的点位 {save.lastCellPointId}。");

            var occupiedPoints = new HashSet<string>();
            string mapCellPointId = null;
            foreach (PickupSave pickup in save.pickups)
            {
                if (pickup.quantity <= 0 || !IsFinite(pickup.position.sqrMagnitude))
                    throw new InvalidDataException("存档拾取物的数量或坐标无效。");

                string itemId = pickup.itemId;
                if (string.IsNullOrEmpty(itemId) || !itemsById.ContainsKey(itemId))
                    throw new InvalidDataException($"找不到存档拾取物 {itemId}。");

                string pointId = pickup.supplyPointId;
                if (string.IsNullOrEmpty(pointId))
                    continue;

                if (!pointsById.ContainsKey(pointId) || !occupiedPoints.Add(pointId))
                    throw new InvalidDataException($"存档补给点 {pointId} 不存在或被重复占用。");

                if (itemId == cellItem.id)
                {
                    if (mapCellPointId != null || pickup.quantity != 1)
                        throw new InvalidDataException("存档中的地图电池数量无效。");

                    mapCellPointId = pointId;
                }
                else if (itemId != WorldAmmoPickup.ItemId)
                {
                    throw new InvalidDataException($"物品 {itemId} 不能占用地图补给点。");
                }
            }

            if (mapCellPointId == null && !save.cellPending ||
                mapCellPointId != null && (save.cellPending || mapCellPointId != save.lastCellPointId))
                throw new InvalidDataException("地图电池和待补给状态不一致。");
        }

        // 读档协调器先验证快照并冻结对局，再直接重建本次租出的地面物品。
        public void RestoreSave(SupplySave save)
        {
            pool.GetComponentsInChildren(false, activeLoot);
            foreach (WorldLootPickup pickup in activeLoot)
            {
                if (pickup.IsAvailable)
                    pool.Return(pickup);
            }

            pool.GetComponentsInChildren(false, activeAmmo);
            foreach (WorldAmmoPickup pickup in activeAmmo)
            {
                if (pickup.IsAvailable)
                    pool.Return(pickup);
            }

            ground.Clear();
            pendingAmmoPacks = save.pendingAmmoPacks;
            cellPending = save.cellPending;
            lastCellSpot = string.IsNullOrEmpty(save.lastCellPointId)
                ? null : pointsById[save.lastCellPointId];
            emergencyDueAt = save.emergencyDelay < 0f ? -1f : Time.time + save.emergencyDelay;
            nextCheck = Time.time;

            foreach (PickupSave pickup in save.pickups)
            {
                Transform spot = string.IsNullOrEmpty(pickup.supplyPointId)
                    ? null : pointsById[pickup.supplyPointId];
                SpawnPickup(itemsById[pickup.itemId], pickup.quantity, pickup.position, spot);
            }
        }

        private static bool IsFinite(float value) => !float.IsInfinity(value) && !float.IsNaN(value);

        private bool CanSpawnMapCell()
        {
            if (lastCellSpot == null)
                return true;

            if (inventory.CountItem(cellItem.id) > 1)
                return false;

            pool.GetComponentsInChildren(false, activeLoot);
            return !activeLoot.Any(pickup => pickup.IsAvailableItem(cellItem.id));
        }

        private void QueueNextMapCell()
        {
            cellPending = true;
            nextCheck = Time.time;
        }

        private void CheckEmergencyAmmo()
        {
            if (weapon.AmmoRemaining > 0 || waves.PendingCount + waves.AliveCount == 0)
            {
                emergencyDueAt = -1f;
                return;
            }

            GraphNode playerNode = NodeAt(player.position);
            if (playerNode == null || HasReachableAmmo(playerNode))
            {
                emergencyDueAt = -1f;
                return;
            }

            if (emergencyDueAt < 0f)
                emergencyDueAt = Time.time + ResupplyDelay;

            if (Time.time >= emergencyDueAt &&
                PickSpot(playerNode) is Transform spot)
            {
                SpawnAmmo(spot);
                emergencyDueAt = -1f;
            }
        }

        private bool HasReachableAmmo(GraphNode playerNode)
        {
            pool.GetComponentsInChildren(false, activeAmmo);
            return activeAmmo.Any(pickup => pickup.IsAvailable &&
                IsReachable(playerNode, pickup.transform.position));
        }

        private Transform PickSpot(GraphNode reachableFrom = null, Transform excluded = null)
        {
            candidates.Clear();
            foreach (Transform spot in supplyPoints)
            {
                if (spot == excluded || !spot.gameObject.activeInHierarchy || IsOccupied(spot) ||
                    Physics2D.OverlapCircle(spot.position, 0.8f, wallMask) != null)
                    continue;

                if (excluded != null && HasNearbyPickup(spot.position))
                    continue;

                if (reachableFrom != null &&
                    (((Vector2)(spot.position - player.position)).sqrMagnitude < 2.25f ||
                     !IsReachable(reachableFrom, spot.position)))
                    continue;

                candidates.Add(spot);
            }

            return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
        }

        private bool HasNearbyPickup(Vector2 position)
        {
            Physics2D.OverlapCircle(position, 0.5f, pickupFilter, nearbyPickups);
            return nearbyPickups.Any(hit => hit.TryGetComponent<WorldLootPickup>(out _) ||
                hit.TryGetComponent<WorldAmmoPickup>(out _));
        }

        private bool IsOccupied(Transform spot)
        {
            if (!ground.TryGetValue(spot, out Component item) || item == null)
                return false;

            // 对象被敌方掉落重新借出时不会带原点位，旧占用记录随即失效。
            return item switch
            {
                WorldLootPickup loot => loot.IsAvailable && loot.SupplyPointId == spot.name,
                WorldAmmoPickup ammo => ammo.IsAvailable && ammo.SupplyPointId == spot.name,
                _ => false
            };
        }

        private void SpawnAmmo(Transform spot) =>
            SpawnPickup(ammoItem, AmmoPerPack, spot.position, spot);

        private void SpawnPickup(ItemLootCatalog.Item item, int quantity, Vector3 position, Transform spot)
        {
            string pointId = spot != null ? spot.name : null;
            Component instance;
            if (item.id == WorldAmmoPickup.ItemId)
            {
                var ammo = pool.RentInactive(ammoPrefab, position, Quaternion.identity);
                ammo.Spawn(pool, item, quantity, pointId);
                instance = ammo;
            }
            else
            {
                var loot = pool.RentInactive(cellPrefab, position, Quaternion.identity);
                loot.Spawn(pool, item, quantity, spot != null ? QueueNextMapCell : null, pointId);
                instance = loot;
            }

            if (spot != null)
                ground[spot] = instance;
        }

        private bool IsReachable(GraphNode from, Vector3 position)
        {
            GraphNode to = NodeAt(position);
            return to != null && PathUtilities.IsPathPossible(from, to);
        }

        private GraphNode NodeAt(Vector3 position)
        {
            if (AstarPath.active == null)
                return null;

            NNInfo nearest = AstarPath.active.GetNearest(position, walkable);
            return (nearest.position - position).sqrMagnitude <= 0.75f * 0.75f
                ? nearest.node
                : null;
        }
    }
}