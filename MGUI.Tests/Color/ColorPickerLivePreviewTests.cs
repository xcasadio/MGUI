using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Harness = MGUI.Tests.Controls.ForeignPressReleaseTests.Harness;

namespace MGUI.Tests.ColorPicker;

/// <summary>The popup of a color field with a live preview (<see cref="MGColorField.PreviewWhileEditing"/>).</summary>
public class ColorPickerLivePreviewTests
{
    private static readonly ColorValue Red = new(1f, 0f, 0f, 1f);

    /// <summary>A point of the screen that neither the field nor its popup covers.</summary>
    private static readonly Point Outside = new(600, 340);

    [Fact]
    public void WithoutPreview_TheValueWaitsForEnter_AndAClickOutsideDropsTheChoice()
    {
        var (harness, field) = Create(Red, preview: false);
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();

        harness.Click(InSquare(field, 80, 80));
        Assert.Equal(Red, field.Value);
        harness.Click(Outside);

        Assert.False(field.Popup.IsOpen);
        Assert.Equal(Red, field.Value);
    }

    [Fact]
    public void Preview_TheValueFollowsThePicker_AndAClickOutsideKeepsIt()
    {
        var (harness, field) = Create(Red, preview: true);
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();

        harness.Click(InSquare(field, 80, 80));
        ColorValue? chosen = field.Value;
        Assert.True(field.Popup.IsOpen);
        Assert.NotEqual(Red, chosen);

        harness.Click(Outside);

        Assert.False(field.Popup.IsOpen);
        Assert.Equal(chosen, field.Value);
    }

    [Fact]
    public void Preview_EscapePutsThePreviousColorBack_BeforeThePopupSaysItClosed()
    {
        var (harness, field) = Create(Red, preview: true);
        ColorValue? atClose = null;
        field.PopupClosed += (_, _) => atClose = field.Value;
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();
        harness.Click(InSquare(field, 80, 80));

        Tap(harness, Keys.Escape);

        Assert.False(field.Popup.IsOpen);
        Assert.Equal(Red, field.Value);
        Assert.Equal(Red, atClose);
    }

    [Fact]
    public void Preview_EnterKeepsTheColor()
    {
        var (harness, field) = Create(Red, preview: true);
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();
        harness.Click(InSquare(field, 80, 80));
        ColorValue? chosen = field.Value;

        Tap(harness, Keys.Enter);

        Assert.False(field.Popup.IsOpen);
        Assert.Equal(chosen, field.Value);
        Assert.NotEqual(Red, field.Value);
    }

    [Fact]
    public void Preview_ADragThatEndsOutsideThePopup_LeavesItOpen()
    {
        var (harness, field) = Create(Red, preview: true);
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();

        harness.PressAndRelease(InSquare(field, 80, 80), Outside);

        Assert.True(field.Popup.IsOpen);
    }

    [Fact]
    public void Preview_AnUnsetFieldClosedWithoutAChoice_StaysUnset()
    {
        var (harness, field) = Create(null, preview: true);
        int changes = 0;
        field.ValueChanged += (_, _) => changes++;
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();
        Assert.True(field.Popup.IsOpen);

        harness.Click(Outside);

        Assert.Null(field.Value);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ThePopup_IsTallEnoughForEveryRowOfThePicker_AndStaysOnScreen()
    {
        var (harness, field) = Create(Red, preview: true);
        field.ShowAlpha = true;
        field.Popup.Picker.ShowIntensity = true;
        field.Popup.Picker.ShowTemperature = true;
        harness.Click(field.LayoutBounds.Center);
        harness.Settle();

        var window = field.Popup.PopupWindow;
        var content = window.ComputeContentSize(1, 1, 640, 2000);
        Assert.True(window.WindowHeight >= content.Height, $"{window.WindowHeight} < {content.Height}");
        Assert.InRange(window.Top, 0, 360 - window.WindowHeight);
    }

    private static void Tap(Harness harness, Keys key)
    {
        harness.Keys(key);
        harness.Settle();
        harness.Keys();
        harness.Settle();
    }

    private static Point InSquare(MGColorField field, int x, int y)
    {
        MGColorPicker picker = field.Popup.Picker;
        var corner = picker.LayoutBounds.Location + new Point(x, y);
        return picker.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, corner);
    }

    private static (Harness, MGColorField) Create(ColorValue? value, bool preview)
    {
        Harness harness = new();
        MGColorField field = new(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            PreviewWhileEditing = preview,
        };
        field.Model.AllowNull = true;
        field.Model.SetValueFromSource(value);
        harness.Window.SetContent(field);
        harness.Settle();
        return (harness, field);
    }
}
