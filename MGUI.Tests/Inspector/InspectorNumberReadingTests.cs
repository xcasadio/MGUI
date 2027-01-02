using MGUI.Core.UI.Inspector;

namespace MGUI.Tests.Inspector;

/// <summary>The one reading of a typed number (ADR-0053, ADR-0079).</summary>
public class InspectorNumberReadingTests
{
    [Theory]
    [InlineData("1,5", 1.5f)]
    [InlineData("1.5", 1.5f)]
    [InlineData(" -0,25 ", -0.25f)]
    [InlineData("1,000", 1f)]
    [InlineData("1,000.5", 1000.5f)]
    [InlineData("1,000,000", 1000000f)]
    public void A_Fractional_Number_Is_Read(string text, float expected)
    {
        Assert.True(InspectorNumberEditor<float>.TryRead(text, out float value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("1,5,5")]
    [InlineData("12,34.5")]
    [InlineData("abc")]
    [InlineData("1 000")]
    [InlineData("NaN")]
    public void A_Text_That_Is_Not_A_Fractional_Number_Is_Refused(string text)
        => Assert.False(InspectorNumberEditor<float>.TryRead(text, out _));

    [Theory]
    [InlineData("15", 15)]
    [InlineData("-7", -7)]
    [InlineData("1,000", 1000)]
    [InlineData("12,345,678", 12345678)]
    public void An_Integer_Is_Read(string text, int expected)
    {
        Assert.True(InspectorNumberEditor<int>.TryRead(text, out int value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("1,5")]
    [InlineData("1,50")]
    [InlineData("0,5")]
    [InlineData(",5")]
    [InlineData("1.5")]
    public void An_Integer_Field_Never_Reads_A_Decimal_Comma_As_A_Bigger_Number(string text)
        => Assert.False(InspectorNumberEditor<int>.TryRead(text, out _));
}
