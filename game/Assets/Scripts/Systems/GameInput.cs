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

        public static InputActionAsset Asset => InputSystem.actions;
        public static InputActionMap Player => Asset != null ? Asset.FindActionMap(PlayerMapName) : null;

        public static InputAction Move => Find(MoveName);
        public static InputAction Look => Find(LookName);
        public static InputAction Mine => Find(MineName);
        public static InputAction Interact => Find(InteractName);
        public static InputAction Inventory => Find(InventoryName);

        public static void EnablePlayer()
        {
            Player?.Enable();
        }

        public static void DisablePlayer()
        {
            Player?.Disable();
        }

        static InputAction Find(string actionName)
        {
            return Player?.FindAction(actionName);
        }
    }
}
