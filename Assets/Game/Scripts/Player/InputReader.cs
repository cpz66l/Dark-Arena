using UnityEngine;
using UnityEngine.InputSystem;
using Game.Combat;

namespace Game.Player
{
    //输入读取器
    public sealed class InputReader : MonoBehaviour
    {
        private ArenaPlayerController controller;
        private PlayerWeapon weapon;

        private InputAction move;
        private InputAction aim;
        private InputAction roll;
        private InputAction fire;
        
        private void Awake()
        {
            controller = GetComponent<ArenaPlayerController>();
        }

        private void Start()
        {
            // 等 PlayerInput 启用后，读取它实际管理的 Actions 实例。
            InputActionAsset actions = GetComponent<PlayerInput>().actions;
            InputActionMap gameplay = actions?.FindActionMap("Gameplay");

            move = gameplay.FindAction("Move");
            aim = gameplay.FindAction("Aim");
            roll = gameplay.FindAction("Roll");
            fire = gameplay.FindAction("Fire");

            weapon = GetComponentInChildren<PlayerWeapon>();

            if (move == null || aim == null || roll == null)
            {
                enabled = false;
            }
        }

        //每帧读取输入并传递给 ArenaPlayerController
        private void Update()
        {
            if (!move.actionMap.enabled)
            {
                controller.ClearInput();
                return;
            }

            bool rollPressed = roll.WasPressedThisFrame();

            controller.ApplyInput(
                move.ReadValue<Vector2>(),
                aim.ReadValue<Vector2>(),
                rollPressed);

            if (!rollPressed && fire != null && weapon != null && fire.WasPressedThisFrame())
                weapon.RequestFire();
        }

        private void OnDisable()
        {
            if (controller != null)
                controller.ClearInput();
        }
    }
}