using Microsoft.Xna.Framework;

namespace MGUI.Core.UI;

/// <summary>The drawing shared by the color controls.</summary>
internal static class ColorControlDrawing
{
    /// <summary>Fills <paramref name="bounds"/> with alternating cells, the top-left one light; the last row and column are cut at the bounds.</summary>
    internal static void DrawCheckerboard(ElementDrawArgs DA, Rectangle bounds, int cellSize, Color lightColor, Color darkColor)
    {
        cellSize = Math.Max(1, cellSize);
        for (var y = bounds.Top; y < bounds.Bottom; y += cellSize)
        {
            var height = Math.Min(cellSize, bounds.Bottom - y);
            for (var x = bounds.Left; x < bounds.Right; x += cellSize)
            {
                var width = Math.Min(cellSize, bounds.Right - x);
                var light = ((x - bounds.Left) / cellSize + (y - bounds.Top) / cellSize) % 2 == 0;
                DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(x, y, width, height), (light ? lightColor : darkColor) * DA.Opacity);
            }
        }
    }

    /// <summary>The color to hand to the batch of the interface, which blends premultiplied colors: <see cref="ColorValue.ToXnaColor"/>
    /// keeps the channels apart from the alpha. An opaque color is unchanged.</summary>
    internal static Color ToDrawColor(ColorValue value)
    {
        var color = value.ToXnaColor();
        return Color.FromNonPremultiplied(color.R, color.G, color.B, color.A);
    }

    /// <summary>Fills the four edges of <paramref name="bounds"/>, inside it.</summary>
    internal static void DrawBorder(ElementDrawArgs DA, Rectangle bounds, int thickness, Color color)
    {
        var actual = color * DA.Opacity;
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X, bounds.Y, bounds.Width, thickness), actual);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X, bounds.Bottom - thickness, bounds.Width, thickness), actual);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X, bounds.Y, thickness, bounds.Height), actual);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.Right - thickness, bounds.Y, thickness, bounds.Height), actual);
    }
}
