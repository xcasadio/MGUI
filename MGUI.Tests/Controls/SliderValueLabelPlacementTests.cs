using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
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

    [Theory]
    [InlineData(Orientation.Horizontal, 56)]
    [InlineData(Orientation.Horizontal, 55)]
    [InlineData(Orientation.Horizontal, 40)]
    [InlineData(Orientation.Horizontal, 20)]
    [InlineData(Orientation.Horizontal, 5)]
    [InlineData(Orientation.Vertical, 30)]
    [InlineData(Orientation.Vertical, 5)]
    public void AClickOnASliderWithoutTrack_NeverWritesAValueThatIsNotANumber(Orientation orientation, int length)
    {
        var (runtime, desktop, slider) = Scene(orientation, 1000f, 500f);
        bool horizontal = orientation == Orientation.Horizontal;
        if (horizontal)
        {
            (slider.MinWidth, slider.PreferredWidth, slider.HorizontalAlignment) = (0, length, HorizontalAlignment.Left);
        }
        else
        {
            (slider.MinHeight, slider.PreferredHeight, slider.VerticalAlignment) = (0, length, VerticalAlignment.Top);
        }

        int elapsed = 0;
        Frame(runtime, desktop, ref elapsed, new Point(1, 1), ButtonState.Released);
        Frame(runtime, desktop, ref elapsed, new Point(1, 1), ButtonState.Released);
        Rectangle bounds = slider.LayoutBounds;
        Assert.Equal(length, horizontal ? bounds.Width : bounds.Height);
        Rectangle track = Draw(runtime, slider)[0];
        bool hasTrack = (horizontal ? track.Width : track.Height) > 0;
        List<float> written = new();
        slider.ValueChangedNonAlloc += (_, e) => written.Add(e.NewValue);

        for (int offset = 0; offset <= length; offset++)
        {
            Point layout = horizontal ? new(bounds.Left + offset, bounds.Center.Y) : new(bounds.Center.X, bounds.Top + offset);
            Point screen = slider.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, layout);
            Frame(runtime, desktop, ref elapsed, screen, ButtonState.Released);
            Frame(runtime, desktop, ref elapsed, screen, ButtonState.Pressed);
            Frame(runtime, desktop, ref elapsed, screen, ButtonState.Released);
        }

        Assert.All(written, x => Assert.False(float.IsNaN(x), "NaN was written"));
        Assert.False(float.IsNaN(slider.Value));
        if (!hasTrack)
        {
            Assert.Empty(written);
        }
    }

    [Fact]
    public void WhileTheThumbIsDragged_TheLabelAndTheTrackKeepTheirPlace()
    {
        var (runtime, desktop, slider) = Scene(Orientation.Horizontal, 1000f, 0f);
        int elapsed = 0;
        Frame(runtime, desktop, ref elapsed, new Point(1, 1), ButtonState.Released);
        Frame(runtime, desktop, ref elapsed, new Point(1, 1), ButtonState.Released);
        Rectangle label = slider.ValueLabelComponent.Element.LayoutBounds;
        Rectangle track = Draw(runtime, slider)[0];
        Point At(int x) => slider.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(x, slider.LayoutBounds.Center.Y));
        Frame(runtime, desktop, ref elapsed, At(track.Left), ButtonState.Released);
        Frame(runtime, desktop, ref elapsed, At(track.Left), ButtonState.Released);
        Frame(runtime, desktop, ref elapsed, At(track.Left), ButtonState.Pressed);

        for (int x = track.Left; x <= track.Right; x += 17)
        {
            Frame(runtime, desktop, ref elapsed, At(x), ButtonState.Pressed);
            Rectangle current = slider.ValueLabelComponent.Element.LayoutBounds;
            Assert.Equal((label.Right, label.Top, label.Height), (current.Right, current.Top, current.Height));
            Assert.True(current.Left >= track.Right, $"{current} is over the track {track}");
            Assert.Equal(track, Draw(runtime, slider)[0]);
        }

        Assert.True(slider.Value > 900f, $"The thumb was not dragged: {slider.Value}");
    }

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark)]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue)]
    [InlineData(MGTheme.BuiltInTheme.Light_Gray)]
    public void TheValueIsReadableOnTheWindowOfEveryBuiltInTheme(MGTheme.BuiltInTheme name)
    {
        var (runtime, desktop, slider) = Scene(Orientation.Horizontal, 1f, 0.5f, name);
        int elapsed = 0;
        Frame(runtime, desktop, ref elapsed, new Point(1, 1), ButtonState.Released);

        Color text = slider.ValueLabelComponent.Element.ActualForeground;
        Color window = Assert.IsType<MGSolidFillBrush>(slider.GetTheme().GetBackgroundBrush(MGElementType.Window).NormalValue).Color;

        Assert.True(ThemeContrast.Ratio(text, window) >= 4.5f, $"{name}: {text} on {window} has a contrast of {ThemeContrast.Ratio(text, window):F2}");
    }

    private static (GraphTestRuntime, MGDesktop, MGSlider) Scene(Orientation orientation, float maximum, float value,
        MGTheme.BuiltInTheme? themeName = null)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 640, 360));
        MGDesktop desktop = new(runtime);
        if (themeName.HasValue)
        {
            desktop.Resources.DefaultTheme = new MGTheme(themeName.Value, desktop.DefaultFontFamily);
        }

        MGWindow window = new(desktop, 0, 0, 300, 250);
        desktop.Windows.Add(window);
        MGSlider slider = new(window, 0, maximum, value, false, null, null, orientation) { ShowValueLabel = true, ValueLabelFormat = "F2" };
        window.SetContent(slider);
        return (runtime, desktop, slider);
    }

    private static void Frame(GraphTestRuntime runtime, MGDesktop desktop, ref int elapsed, Point mouse, ButtonState left)
    {
        runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(elapsed), TimeSpan.FromMilliseconds(16),
            new MouseState(mouse.X, mouse.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            new KeyboardState()));
        desktop.Update();
        desktop.Draw();
        elapsed += 400;
    }

    /// <summary>The rectangles the slider fills, the number line first.</summary>
    private static List<Rectangle> Draw(GraphTestRuntime runtime, MGSlider slider)
    {
        GraphNoOpDrawTransaction transaction = new(runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        slider.DrawSelf(drawArgs, slider.LayoutBounds);
        return transaction.FillRectangleCalls.Select(x => (Rectangle)x.Destination).ToList();
    }
}
