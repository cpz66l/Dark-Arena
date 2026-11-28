using Game.Combat;
using Game.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    public sealed class InputReader : MonoBehaviour
    {
        [SerializeField] private InventoryPanel inventoryPanel;

        private ArenaPlayerController controller;
        private PlayerWeapon weapon;
        private InputAction move;
        private InputAction aim;
        private InputAction roll;
        private InputAction fire;
        private InputAction toggleInventory;

        private void Awake()
        {
            controller = GetComponent<ArenaPlayerController>();
        }

        private void Start()
        {
            InputActionMap gameplay = GetComponent<PlayerInput>().actions?.FindActionMap("Gameplay");
            if (gameplay == null)
            {
                enabled = false;
                return;
            }

            move = gameplay.FindAction("Move");
            aim = gameplay.FindAction("Aim");
            roll = gameplay.FindAction("Roll");
            fire = gameplay.FindAction("Fire");
            toggleInventory = gameplay.FindAction("ToggleInventory");
            weapon = GetComponentInChildren<PlayerWeapon>();

            if (move == null || aim == null || roll == null)
                enabled = false;
        }

        private void Update()
        {
            bool gameplayEnabled = move.actionMap.enabled;
            if (gameplayEnabled && inventoryPanel != null && toggleInventory != null &&
                toggleInventory.WasPressedThisFrame())
                inventoryPanel.Toggle();

            if (!gameplayEnabled || (inventoryPanel != null && inventoryPanel.BlocksGameplayInput))
            {
                ClearGameplayInput();
                return;
            }

            bool rollPressed = roll.WasPressedThisFrame();
            controller.ApplyInput(
                move.ReadValue<Vector2>(), aim.ReadValue<Vector2>(), rollPressed);

            if (!rollPressed && fire != null && weapon != null && fire.WasPressedThisFrame())
                weapon.RequestFire();
        }

        private void OnDisable()
        {
            ClearGameplayInput();
            if (inventoryPanel != null)
                inventoryPanel.Close();
        }

        // 清除玩家输入，避免在 UI 打开时继续移动或射击
        private void ClearGameplayInput()
        {
            if (controller != null)
                controller.ClearInput();

            if (weapon != null)
                weapon.CancelPendingShot();
        }
    }
}