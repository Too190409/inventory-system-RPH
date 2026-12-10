using System.Drawing;
using AdvancedInventory.UI.Rendering;
using Rage;

namespace AdvancedInventory.RphHost
{
    /// <summary>Maps normalized inventory UI primitives to the RPH graphics API.</summary>
    internal sealed class RageInventoryRenderer : IInventoryUiRenderer
    {
        private static RectangleF ToPixels(UiRect rect)
        {
            var resolution = Game.Resolution;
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
            Rage.Rage.Graphics.DrawRectangle(ToPixels(rect), ToColor(color));
        }

        public void DrawRectangle(UiRect rect, UiColor color, float thickness)
        {
            var bounds = ToPixels(rect);
            var stroke = thickness * Game.Resolution.Width;
            Rage.Graphics.DrawRectangle(new RectangleF(bounds.X, bounds.Y, bounds.Width, stroke), ToColor(color));
            Rage.Graphics.DrawRectangle(new RectangleF(bounds.X, bounds.Bottom - stroke, bounds.Width, stroke), ToColor(color));
            Rage.Graphics.DrawRectangle(new RectangleF(bounds.X, bounds.Y, stroke, bounds.Height), ToColor(color));
            Rage.Graphics.DrawRectangle(new RectangleF(bounds.Right - stroke, bounds.Y, stroke, bounds.Height), ToColor(color));
        }

        public void DrawText(string text, float x, float y, float size, UiColor color)
        {
            var resolution = Game.Resolution;
            Rage.Graphics.DrawText(text ?? string.Empty, "Arial", size * resolution.Height,
                new PointF(x * resolution.Width, y * resolution.Height), ToColor(color));
        }
    }
}
