namespace AdvancedInventory.UI.Input
{
    public sealed class InventoryUiInput
    {
        public bool TogglePressed { get; set; }
        public bool ClosePressed { get; set; }
        public bool LeftClickPressed { get; set; }
        public bool LeftClickReleased { get; set; }
        public bool LeftButtonDown { get; set; }
        public bool MouseInteractionEnabled { get; set; } = true;
        public bool DarkTheme { get; set; } = true;
        public float UiScale { get; set; } = 1f;
        public bool RightClickPressed { get; set; }
        public bool BackspacePressed { get; set; }
        public bool UsePressed { get; set; }
        public bool BagEvidencePressed { get; set; }
        public string TextInput { get; set; }
        public float MouseX { get; set; }
        public float MouseY { get; set; }
    }
}
