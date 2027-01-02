using System.Globalization;
using MGUI.Core.UI;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Controls;

/// <summary>A host can write the value label of a slider in one culture whatever the culture of the PC is.</summary>
public class SliderValueLabelProviderTests
{
    [Fact]
    public void WithoutAProvider_TheLabelFollowsTheCultureOfThePc()
        => Assert.Equal("0,50", LabelUnderFrenchCulture(null));

    [Fact]
    public void WithTheInvariantProvider_TheLabelHasAPoint()
        => Assert.Equal("0.50", LabelUnderFrenchCulture(CultureInfo.InvariantCulture));

    private static string LabelUnderFrenchCulture(IFormatProvider provider)
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            MGDesktop desktop = new(new GraphTestRuntime(new Rectangle(0, 0, 640, 360)));
            MGWindow window = new(desktop, 0, 0, 300, 250);
            MGSlider slider = new(window, 0, 1, 0)
            {
                ValueLabelFormat = "F2",
                ShowValueLabel = true,
                ValueLabelProvider = provider,
            };
            slider.SetValue(0.5f);
            return slider.ValueLabelComponent.Element.Text;
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
