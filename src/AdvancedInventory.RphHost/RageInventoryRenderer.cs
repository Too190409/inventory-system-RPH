using System.Drawing;
using AdvancedInventory.UI.Rendering;

namespace AdvancedInventory.RphHost
{
    /// <summary>Maps normalized inventory UI primitives to the graphics instance supplied by RPH.</summary>
    internal sealed class RageInventoryRenderer : IInventoryUiRenderer
    {
        private Rage.Graphics _graphics;

        public void BeginFrame(Rage.Graphics graphics)
        {
            _graphics = graphics;
        }

        private static RectangleF ToPixels(UiRect rect)
        {
            var resolution = Rage.Game.Resolution;
            return new RectangleF(
                rect.X * resolution.Width,
                rect.Y * resolution.Height,
                rect.Width * resolution.Width,
                rect.Height * resolution.Height);
        }

        private static Color ToColor(UiColor color)
        {
            return Color.FromArgb(color.A, color.R, color.G, color.B);
        }

        public void FillRectangle(UiRect rect, UiColor color)
        {
            if (_graphics == null) return;
            _graphics.DrawRectangle(ToPixels(rect), ToColor(color));
        }

        public void DrawRectangle(UiRect rect, UiColor color, float thickness)
        {
            if (_graphics == null) return;
            var bounds = ToPixels(rect);
            var stroke = thickness * Rage.Game.Resolution.Width;
            _graphics.DrawRectangle(new RectangleF(bounds.X, bounds.Y, bounds.Width, stroke), ToColor(color));
            _graphics.DrawRectangle(new RectangleF(bounds.X, bounds.Bottom - stroke, bounds.Width, stroke), ToColor(color));
            _graphics.DrawRectangle(new RectangleF(bounds.X, bounds.Y, stroke, bounds.Height), ToColor(color));
            _graphics.DrawRectangle(new RectangleF(bounds.Right - stroke, bounds.Y, stroke, bounds.Height), ToColor(color));
        }

        public void DrawText(string text, float x, float y, float size, UiColor color)
        {
            if (_graphics == null) return;
            var resolution = Rage.Game.Resolution;
            _graphics.DrawText(text ?? string.Empty, "Arial", size * resolution.Height,
                new PointF(x * resolution.Width, y * resolution.Height), ToColor(color));
        }
    }
}