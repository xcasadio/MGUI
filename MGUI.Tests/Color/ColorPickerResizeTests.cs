using MGUI.Core.UI;
using MGUI.Tests.Architecture;
using Microsoft.Xna.Framework;
using Xunit.Abstractions;
using Harness = MGUI.Tests.Controls.ForeignPressReleaseTests.Harness;

namespace MGUI.Tests.ColorPicker;

/// <summary>A popup whose picker grows with it (<see cref="MGColorPickerPopup.CanResizePicker"/>, ADR-0082).</summary>
public class ColorPickerResizeTests
{
    private static readonly ColorValue Red = new(1f, 0f, 0f, 1f);

    private readonly ITestOutputHelper _output;

    public ColorPickerResizeTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ByDefault_ThePickerKeepsItsSize_InALargerWindow()
    {
        var (harness, field) = Open(resizable: false);

        field.Popup.PopupWindow.WindowWidth += 100;
        harness.Settle();

        Assert.False(field.Popup.CanResizePicker);
        harness.Click(InPicker(field, 159, 100));
        Assert.InRange(field.Popup.Picker.Model.HsvValue.S, 0.99f, 1f);
        harness.Click(InPicker(field, 80, 0));
        Assert.InRange(field.Popup.Picker.Model.HsvValue.S, 0.49f, 0.51f);
    }

    [Fact]
    public void ByDefault_TheWindowKeepsItsSizeLimits()
    {
        var harness = new Harness();
        var field = new MGColorField(harness.Window);
        harness.Window.SetContent(field);
        harness.Settle();
        var window = field.Popup.PopupWindow;
        var before = (window.MinWidth, window.MinHeight, window.MaxWidth, window.MaxHeight);

        field.OpenPopup();
        harness.Settle();

        Assert.NotNull(before.MinWidth);
        Assert.Equal(before, (window.MinWidth, window.MinHeight, window.MaxWidth, window.MaxHeight));
    }

    [Fact]
    public void TheSquare_GrowsWithTheWindow()
    {
        var (harness, field) = Open(resizable: true);
        int width = field.Popup.PopupWindow.WindowWidth;

        field.Popup.PopupWindow.WindowWidth = width + 40;
        harness.Settle();

        //  40 pixels wider: the middle of the square is 20 pixels further.
        harness.Click(InPicker(field, 100, 80));
        Assert.InRange(field.Popup.Picker.Model.HsvValue.S, 0.49f, 0.51f);
    }

    [Fact]
    public void TheWindow_OpensAtThePreferredSize_NeitherUnderItsContentNorOffTheScreen()
    {
        var (_, small) = Open(resizable: true, preferred: new Point(10, 10));
        var (_, large) = Open(resizable: true, preferred: new Point(5000, 5000));
        var (_, asked) = Open(resizable: true, preferred: new Point(360, 300));

        var smallest = small.Popup.PopupWindow;
        Assert.Equal((280, 230), (smallest.WindowWidth, smallest.WindowHeight));
        Assert.Equal((640, 360), (large.Popup.PopupWindow.WindowWidth, large.Popup.PopupWindow.WindowHeight));
        Assert.Equal((360, 300), (asked.Popup.PopupWindow.WindowWidth, asked.Popup.PopupWindow.WindowHeight));
    }

    [Fact]
    public void WithRoomAsked_TheWindowOpensShortOfTheRightEdge()
    {
        var (harness, field) = Open(resizable: true);
        field.Popup.CancelAndClose();
        field.Popup.ResizeRoom = 200;
        field.Popup.Open(new Point(600, 20), Red);
        harness.Settle();

        var window = field.Popup.PopupWindow;
        Assert.Equal(640 - 200, window.Left + window.WindowWidth);
    }

    [Theory]
    [InlineData(60, 40)]
    [InlineData(-60, -40)]
    public void ADragOfTheResizeGrip_ResizesWithoutKeepingOrDroppingTheChoice(int x, int y)
    {
        var (harness, field) = Open(resizable: true, preferred: new Point(360, 280));
        var window = field.Popup.PopupWindow;
        harness.Click(InPicker(field, 80, 80));
        ColorValue? chosen = field.Value;
        var grip = new Point(window.Left + window.WindowWidth - 4, window.Top + window.WindowHeight - 4);

        harness.PressAndRelease(grip, grip + new Point(x, y));
        harness.Settle();

        Assert.True(field.Popup.IsOpen);
        Assert.Equal(chosen, field.Value);
        Assert.Equal((360 + x, 280 + y), (window.WindowWidth, window.WindowHeight));
        harness.Click(new Point(630, 350));
        Assert.False(field.Popup.IsOpen);
        Assert.Equal(chosen, field.Value);
    }

    [Fact]
    public void TheGrowingPicker_DrawsInFarFewerCalls_AndAllocatesNothing()
    {
        long fixedSmall = DrawCalls(resizable: false, side: 160, out _);
        long fixedLarge = DrawCalls(resizable: false, side: 320, out _);
        long growingSmall = DrawCalls(resizable: true, side: 160, out _);
        long growingLarge = DrawCalls(resizable: true, side: 320, out FrameBytes bytes);
        _output.WriteLine($"fixed 160: {fixedSmall}, fixed 320: {fixedLarge}, growing 160: {growingSmall}, growing 320: {growingLarge}; {bytes.DrawTotal} B drawn over {bytes.Iterations} frames");

        Assert.True(fixedLarge > fixedSmall + 4000);
        Assert.Equal(growingSmall, growingLarge);
        Assert.True(growingLarge < 250, $"{growingLarge} calls");
        Assert.Equal(0, bytes.DrawTotal);
    }

    //  The calls of one frame of a desktop that shows the picker alone, without its sliders that still draw one line per pixel.
    private static long DrawCalls(bool resizable, int side, out FrameBytes bytes)
    {
        ControlBench bench = new(640, 360);
        MGColorPicker picker = new(bench.Window) { ShowAlpha = false, ShowTextInput = false };
        picker.FillsAvailableSpace = resizable;
        if (resizable)
        {
            picker.PreferredWidth = side + 106;
            picker.PreferredHeight = side;
        }
        else
        {
            picker.SaturationValueSize = side;
        }

        bench.Show(picker);
        bytes = FrameAllocationMeter.Measure(null, bench.Update, bench.Draw);
        long before = bench.Transaction.CallCount;
        bench.Draw();
        return bench.Transaction.CallCount - before;
    }

    private static (Harness, MGColorField) Open(bool resizable, Point? preferred = null)
    {
        Harness harness = new();
        MGColorField field = new(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            PreviewWhileEditing = true,
        };
        field.Model.SetValueFromSource(Red);
        field.Popup.CanResizePicker = resizable;
        field.Popup.PreferredSize = preferred;
        harness.Window.SetContent(field);
        harness.Settle();
        Assert.True(field.OpenPopup());
        harness.Settle();
        return (harness, field);
    }

    private static Point InPicker(MGColorField field, int x, int y)
    {
        MGColorPicker picker = field.Popup.Picker;
        return picker.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, picker.LayoutBounds.Location + new Point(x, y));
    }
}
