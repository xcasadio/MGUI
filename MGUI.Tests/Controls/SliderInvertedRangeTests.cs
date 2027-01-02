using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Controls;

/// <summary>
/// <see cref="MGSlider.Minimum"/> and <see cref="MGSlider.Maximum"/> are set one after the other (bindings, markup), so the minimum can be
/// greater than the maximum for a while: the slider then keeps its value, draws no tick and takes no input.
/// </summary>
public class SliderInvertedRangeTests
{
    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void DrawingTicksWhileTheMinimumIsGreaterThanTheMaximum_Ends(Orientation orientation)
    {
        var (runtime, slider) = CreateSlider(orientation);
        TickCounter ticks = new();
        slider.TickFrequency = 1;
        slider.DrawTicks = true;
        slider.TickFillBrush = ticks;
        Draw(runtime, slider);
        Assert.True(ticks.Count > 0);

        slider.Minimum = 20;
        ticks.Count = 0;

        //  A tick loop that does not end is stopped by the brush, so that the test fails instead of hanging.
        Task drawing = Task.Run(() => Draw(runtime, slider));
        Assert.True(drawing.Wait(TimeSpan.FromSeconds(10)), "The draw did not end");
        Assert.Equal(0, ticks.Count);
    }

    [Fact]
    public void WhileTheRangeIsInverted_TheValueIsKept_AndIsClampedOnceTheRangeIsValidAgain()
    {
        var (_, slider) = CreateSlider(Orientation.Horizontal);
        slider.SetValue(4);
        List<float> written = new();
        slider.ValueChangedNonAlloc += (_, e) => written.Add(e.NewValue);

        slider.Minimum = 20;
        Assert.Equal(4, slider.Value);
        Assert.Equal(4, slider.SetValue(15));
        Assert.False(slider.TryHandleNavigationAction(UINavigationAction.Increment));
        Assert.Empty(written);

        slider.Maximum = 30;

        Assert.Equal(20, slider.Value);
        Assert.Equal(new[] { 20f }, written);
    }

    private static (GraphTestRuntime, MGSlider) CreateSlider(Orientation orientation)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 640, 360));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 0, 0, 300, 250);
        desktop.Windows.Add(window);
        MGSlider slider = new(window, 0, 10, 4, false, null, null, orientation);
        window.SetContent(slider);
        desktop.Update();
        desktop.Draw();
        return (runtime, slider);
    }

    private static void Draw(GraphTestRuntime runtime, MGSlider slider)
    {
        GraphNoOpDrawTransaction transaction = new(runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        slider.DrawSelf(drawArgs, slider.LayoutBounds);
    }

    private sealed class TickCounter : IFillBrush
    {
        public int Count;

        public void Draw(ElementDrawArgs DA, MGElement Element, Rectangle Bounds)
        {
            if (++Count > 1000)
            {
                throw new InvalidOperationException("The ticks are drawn without end");
            }
        }

        public IFillBrush Copy() => this;
    }
}
