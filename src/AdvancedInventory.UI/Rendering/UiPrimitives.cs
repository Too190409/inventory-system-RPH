namespace AdvancedInventory.UI.Rendering
{
    public struct UiColor
    {
        public byte R { get; private set; }
        public byte G { get; private set; }
        public byte B { get; private set; }
        public byte A { get; private set; }

        public UiColor(byte r, byte g, byte b, byte a)
        {
            R = r; G = g; B = b; A = a;
        }
    }

    public struct UiRect
    {
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Width { get; private set; }
        public float Height { get; private set; }

        public UiRect(float x, float y, float width, float height)
        {
            X = x; Y = y; Width = width; Height = height;
        }

        public bool Contains(float x, float y)
        {
            return x >= X && x <= X + Width && y >= Y && y <= Y + Height;
        }
    }

    /// <summary>Rendering boundary. The RPH host implements this using Rage.Graphics.</summary>
    public interface IInventoryUiRenderer
    {
        void FillRectangle(UiRect rect, UiColor color);
        void DrawRectangle(UiRect rect, UiColor color, float thickness);
        void DrawText(string text, float x, float y, float size, UiColor color);
    }
}
