using System;
using UnityEngine;

namespace Game.Persistence
{
    [Serializable]
    public sealed class RunSnapshot
    {
        public string runId;
        public string sceneName;
        public PlayerSave player;
        public WaveSave wave;
        public SupplySave supply;
    }

    [Serializable]
    public struct PlayerSave
    {
        public Vector2 position;
        public float aimDegrees;
        public int health;
        public float batterySeconds;
        public float rollReadyDelay;
        public SlotSave[] slots;
    }

    [Serializable]
    public struct SlotSave
    {
        public int index;
        public string itemId;
        public int quantity;
    }

    [Serializable]
    public sealed class WaveSave
    {
        public int currentWave;
        public int waveTarget;
        public int killCount;
        public int pendingMelee;
        public int pendingRanged;
        public float spawnDelay;
        public EnemySave[] enemies;
    }

    [Serializable]
    public struct EnemySave
    {
        public int kind;
        public int health;
        public Vector3 position;
        public float rotation;
        public float facingAngle;
        public bool trackingPlayer;
    }

    [Serializable]
    public sealed class SupplySave
    {
        public int pendingAmmoPacks;
        public bool cellPending;
        public string lastCellPointId;
        public float emergencyDelay;
        public PickupSave[] pickups;
    }

    [Serializable]
    public struct PickupSave
    {
        public string itemId;
        public int quantity;
        public Vector3 position;
        public string supplyPointId;
    }
}