using System.Collections.Generic;
using System.Linq;
using Game.Combat;
using Game.Enemies;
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
        private readonly List<Transform> candidates = new();
        private readonly List<Collider2D> nearbyPickups = new();
        private readonly List<WorldLootPickup> activeLoot = new();
        private readonly List<WorldAmmoPickup> activeAmmo = new();
        private readonly ContactFilter2D pickupFilter = new() { useTriggers = true };
        private readonly NNConstraint walkable = NNConstraint.Default;

        private Transform player;
        private PlayerInventory inventory;
        private ItemLootCatalog.Item ammoItem;
        private ItemLootCatalog.Item cellItem;
        private int pendingAmmoPacks;
        private bool cellPending = true;
        private Transform lastCellSpot;
        private float nextCheck;
        private float emptySince = -1f;

        private void Awake()
        {
            player = weapon.GetComponentInParent<Rigidbody2D>().transform;
            inventory = player.GetComponent<PlayerInventory>();
            ammoItem = catalog.Items.First(item => item.id == WorldAmmoPickup.ItemId);
            cellItem = catalog.Items.First(item => item.id == "cell");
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
                var cell = pool.RentInactive(cellPrefab, cellSpot.position, Quaternion.identity);
                ground[cellSpot] = cell;
                lastCellSpot = cellSpot;
                cellPending = false;
                cell.Spawn(pool, cellItem, 1, QueueNextMapCell);
            }

            CheckEmergencyAmmo();
        }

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
                emptySince = -1f;
                return;
            }

            GraphNode playerNode = NodeAt(player.position);
            if (playerNode == null || HasReachableAmmo(playerNode))
            {
                emptySince = -1f;
                return;
            }

            if (emptySince < 0f)
                emptySince = Time.time;

            if (Time.time - emptySince >= ResupplyDelay &&
                PickSpot(playerNode) is Transform spot)
            {
                SpawnAmmo(spot);
                emptySince = -1f;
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
            // 电池 Prefab 和战利品共用。对象换到别处重新借出后，释放原点位。
            return ground.TryGetValue(spot, out Component item) &&
                item != null && item.gameObject.activeInHierarchy &&
                (item.transform.position - spot.position).sqrMagnitude < 0.0025f;
        }

        private void SpawnAmmo(Transform spot)
        {
            var ammo = pool.RentInactive(ammoPrefab, spot.position, Quaternion.identity);
            ground[spot] = ammo;
            ammo.Spawn(pool, ammoItem, AmmoPerPack);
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