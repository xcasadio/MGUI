using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Controls;

/// <summary>The value label of an <see cref="MGSlider"/> has its own room beside the track, so the thumb never covers the value.</summary>
public class SliderValueLabelPlacementTests
{
    [Theory]
    [InlineData(Orientation.Horizontal, 300, 0f)]
    [InlineData(Orientation.Horizontal, 300, 0.5f)]
    [InlineData(Orientation.Horizontal, 300, 1f)]
    [InlineData(Orientation.Horizontal, 110, 0f)]
    [InlineData(Orientation.Horizontal, 110, 0.5f)]
    [InlineData(Orientation.Horizontal, 110, 1f)]
    [InlineData(Orientation.Vertical, 300, 0f)]
    [InlineData(Orientation.Vertical, 300, 0.5f)]
    [InlineData(Orientation.Vertical, 300, 1f)]
    public void NothingTheSliderDraws_CoversItsValueLabel(Orientation orientation, int windowWidth, float value)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 640, 360));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 0, 0, windowWidth, 200);
        desktop.Windows.Add(window);
        MGSlider slider = new(window, 0, 1, value, false, null, null, orientation) { ShowValueLabel = true, ValueLabelFormat = "F2" };
        window.SetContent(slider);
        for (int frame = 0; frame < 2; frame++)
        {
            runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16 * frame), TimeSpan.FromMilliseconds(16),
                new MouseState(630, 350, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            desktop.Update();
            desktop.Draw();
        }

        GraphNoOpDrawTransaction transaction = new(runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        slider.DrawSelf(drawArgs, slider.LayoutBounds);

        Rectangle label = slider.ValueLabelComponent.Element.LayoutBounds;
        Assert.True(label.Width > 0 && label.Height > 0, $"The label has no room: {label}");
        Assert.True(slider.LayoutBounds.Contains(label) || orientation == Orientation.Horizontal, $"{label} leaves {slider.LayoutBounds}");
        Assert.True(label.Left >= slider.LayoutBounds.Left && label.Right <= slider.LayoutBounds.Right, $"{label} leaves {slider.LayoutBounds}");

        var drawn = transaction.FillRectangleCalls.Select(x => x.Destination)
            .Concat(transaction.StrokeAndFillRectangleCalls.Select(x => x.Destination))
            .ToList();
        Assert.NotEmpty(drawn);
        RectangleF labelArea = new(label.X, label.Y, label.Width, label.Height);
        Assert.All(drawn, x => Assert.False(x.Intersects(labelArea), $"{x} covers the value label {labelArea}"));
    }
}
