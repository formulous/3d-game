using UnityEngine.InputSystem;

namespace Game.Systems
{
    public static class GameInput
    {
        public const string PlayerMapName = "Player";
        public const string MoveName = "Move";
        public const string LookName = "Look";
        public const string MineName = "Mine";
        public const string InteractName = "Interact";
        public const string InventoryName = "Inventory";
        public const string JumpName = "Jump";
        public const string SprintName = "Sprint";
        public const string ReturnBaseName = "ReturnBase";
        public const string PortableShopName = "PortableShop";

        public const string SystemMapName = "System";
        public const string PauseName = "Pause";
        public const string MenuCloseName = "MenuClose";
        public const string ToggleFpsName = "ToggleFps";
        public const string MapToggleName = "MapToggle";

        public static InputActionAsset Asset => InputSystem.actions;
        public static InputActionMap Player => Map(PlayerMapName);
        public static InputActionMap System => Map(SystemMapName);

        public static InputAction Move => Player?.FindAction(MoveName);
        public static InputAction Look => Player?.FindAction(LookName);
        public static InputAction Mine => Player?.FindAction(MineName);
        public static InputAction Interact => Player?.FindAction(InteractName);
        public static InputAction Inventory => Player?.FindAction(InventoryName);
        public static InputAction Jump => Player?.FindAction(JumpName);
        public static InputAction Sprint => Player?.FindAction(SprintName);
        public static InputAction ReturnBase => Player?.FindAction(ReturnBaseName);
        public static InputAction PortableShop => Player?.FindAction(PortableShopName);

        public static InputAction Pause => System?.FindAction(PauseName);
        public static InputAction MenuClose => System?.FindAction(MenuCloseName);
        public static InputAction ToggleFps => System?.FindAction(ToggleFpsName);
        public static InputAction MapToggle => System?.FindAction(MapToggleName);

        public static void EnablePlayer()
        {
            Player?.Enable();
        }

        public static void DisablePlayer()
        {
            Player?.Disable();
        }

        public static void EnableSystem()
        {
            System?.Enable();
        }

        public static bool WasPressed(InputAction action)
        {
            return action != null && action.enabled && action.WasPressedThisFrame();
        }

        public static bool IsHeld(InputAction action)
        {
            return action != null && action.enabled && action.IsPressed();
        }

        static InputActionMap Map(string name)
        {
            return Asset != null ? Asset.FindActionMap(name) : null;
        }
    }
}
