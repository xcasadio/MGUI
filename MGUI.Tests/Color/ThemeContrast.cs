using Microsoft.Xna.Framework;

namespace MGUI.Tests;

/// <summary>The contrast ratio of two opaque colours (WCAG relative luminance): 4.5 is the usual floor for text.</summary>
internal static class ThemeContrast
{
    public static float Ratio(Color first, Color second)
    {
        float a = Luminance(first);
        float b = Luminance(second);
        return (MathF.Max(a, b) + 0.05f) / (MathF.Min(a, b) + 0.05f);
    }

    private static float Luminance(Color color)
        => 0.2126f * Linear(color.R) + 0.7152f * Linear(color.G) + 0.0722f * Linear(color.B);

    private static float Linear(byte channel)
    {
        float value = channel / 255f;
        return value <= 0.04045f ? value / 12.92f : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);
    }
}
