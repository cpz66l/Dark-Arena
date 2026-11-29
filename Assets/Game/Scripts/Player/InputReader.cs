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
        private InputAction replaceBattery;

        private FlashlightBattery battery;

        private bool isVictory;
        private int blockedInputFrame = -1;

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
            replaceBattery = gameplay.FindAction("ReplaceBattery");

            weapon = GetComponentInChildren<PlayerWeapon>();
            battery = GetComponent<FlashlightBattery>();

            if (move == null || aim == null || roll == null)
                enabled = false;
        }

        private void Update()
        {
            if (Time.timeScale == 0f || Time.frameCount == blockedInputFrame)
                return;

            bool gameplayEnabled = move.actionMap.enabled;
            // 当背包面板打开时，禁用游戏输入，避免误操作。
            if (gameplayEnabled && 
                inventoryPanel != null &&
                toggleInventory != null &&
                toggleInventory.WasPressedThisFrame())
                inventoryPanel.Toggle();

            if (!gameplayEnabled || (inventoryPanel != null && inventoryPanel.BlocksGameplayInput))
            {
                ClearGameplayInput();
                return;
            }

            if (battery != null && battery.IsReplacing)
            {
                // 换电期间保持鼠标瞄准，暂停移动、翻滚和开火。
                controller.ApplyInput(Vector2.zero, aim.ReadValue<Vector2>(), false);
                return;
            }

            if (isVictory)
            {
                controller.ApplyInput(move.ReadValue<Vector2>(), aim.ReadValue<Vector2>(), false);
                return;
            }

            bool rollPressed = roll.WasPressedThisFrame();

            controller.ApplyInput(
                move.ReadValue<Vector2>(), aim.ReadValue<Vector2>(), rollPressed);

            if (!rollPressed && fire != null && weapon != null && fire.WasPressedThisFrame())
                weapon.RequestFire();

            // 换电池，输入在翻滚和换电期间被忽略，避免误操作。
            if (!rollPressed && replaceBattery != null && replaceBattery.WasPressedThisFrame() &&
                battery != null && battery.TryReplaceBattery())
                controller.ClearInput();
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

        public void PrepareForPause()
        {
            controller.ClearInput();
            if (inventoryPanel != null)
                inventoryPanel.Close();
        }

        public void BlockGameplayInputThisFrame() => blockedInputFrame = Time.frameCount;

        //
        public void EnterVictoryMode()
        {
            isVictory = true;
            ClearGameplayInput();

            if (inventoryPanel != null)
                inventoryPanel.Close();
        }
    }
}