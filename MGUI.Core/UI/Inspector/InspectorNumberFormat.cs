using System.Globalization;
using System.Numerics;

namespace MGUI.Core.UI.Inspector;

/// <summary>How the inspector shows a number at rest (ADR-0075). A display rule only: nothing parses this text back.</summary>
internal static class InspectorNumberFormat
{
    private const double ScientificLimit = 1e9;
    private const double WholePartLimit = 1e5;

    public static bool IsFractional<T>() where T : struct, INumber<T>
        => typeof(T) == typeof(float) || typeof(T) == typeof(double) || typeof(T) == typeof(decimal) || typeof(T) == typeof(Half);

    /// <summary>Six significant digits; from 100000 to under 1e9 the whole part is kept. A value that is not zero is never shown as 0.</summary>
    public static string Rounded<T>(T value) where T : struct, INumber<T>
    {
        if (!IsFractional<T>())
        {
            return value.ToString(null, CultureInfo.InvariantCulture);
        }

        var magnitude = Math.Abs(double.CreateSaturating(value));
        var format = magnitude >= WholePartLimit && magnitude < ScientificLimit ? "0.#" : "G6";
        return value.ToString(format, CultureInfo.InvariantCulture);
    }
}
