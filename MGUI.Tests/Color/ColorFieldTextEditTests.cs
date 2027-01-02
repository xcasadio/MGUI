using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Harness = MGUI.Tests.Controls.ForeignPressReleaseTests.Harness;

namespace MGUI.Tests.ColorPicker;

/// <summary>A color code typed in the field (<see cref="MGColorField.IsTextEditable"/>, ADR-0082).</summary>
public class ColorFieldTextEditTests
{
    private static readonly ColorValue HalfRed = new(1f, 0f, 0f, 0.5f);

    [Fact]
    public void ByDefault_AClickOnTheTextOpensThePicker()
    {
        var (harness, field) = Create(HalfRed, editable: false);

        harness.Click(TextPoint(field));
        harness.Settle();

        Assert.True(field.Popup.IsOpen);
        Assert.False(field.IsEditingText);
    }

    [Fact]
    public void AClickOnTheText_EditsIt_AndAClickOnTheSwatchOpensThePicker()
    {
        var (harness, field) = Create(HalfRed);

        harness.Click(TextPoint(field));
        harness.Settle();
        Assert.True(field.IsEditingText);
        Assert.False(field.Popup.IsOpen);
        Assert.Equal("#FF000080", field.TextEditor.Text);
        Assert.Same(field.TextEditor, harness.Desktop.FocusedKeyboardHandler);

        harness.Click(new Point(field.LayoutBounds.X + 12, field.LayoutBounds.Center.Y));
        harness.Settle();
        Assert.False(field.IsEditingText);
        Assert.True(field.Popup.IsOpen);
    }

    [Theory]
    [InlineData("#FF8C28", 255, 140, 40, 128)]
    [InlineData("ff8c28", 255, 140, 40, 128)]
    [InlineData(" #FF8C28FF ", 255, 140, 40, 255)]
    [InlineData("F80", 255, 136, 0, 128)]
    [InlineData("#F80C", 255, 136, 0, 204)]
    [InlineData("rgb(255, 140, 40)", 255, 140, 40, 128)]
    [InlineData("rgba(255, 140, 40, 64)", 255, 140, 40, 64)]
    [InlineData("Vector3(0, 1, 0)", 0, 255, 0, 128)]
    [InlineData("Vector4(0, 1, 0, 1)", 0, 255, 0, 255)]
    public void Enter_AppliesTheTypedCode_Once(string text, int r, int g, int b, int a)
    {
        var (harness, field) = Create(HalfRed);
        int changes = 0;
        field.ValueChanged += (_, _) => changes++;
        Type(harness, field, text);

        Tap(harness, Keys.Enter);

        Assert.False(field.IsEditingText);
        Assert.False(field.Popup.IsOpen);
        Assert.Equal(new Color(r, g, b, a), field.Value.Value.ToXnaColor());
        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#FF8C2")]
    [InlineData("orange")]
    [InlineData("#GG0000")]
    [InlineData("Vector3(2, 0, 0)")]
    [InlineData("Vector3(NaN, 0, 0)")]
    [InlineData("Vector3(-1, 0, 0)")]
    [InlineData("Vector4(0, 0, 0, -0.5)")]
    [InlineData("rgb(-1, 0, 0)")]
    public void ARefusedCode_StaysInTheBoxInRed_AndChangesNothing(string text)
    {
        var (harness, field) = Create(HalfRed);
        Type(harness, field, text);

        Tap(harness, Keys.Enter);

        Assert.True(field.IsEditingText);
        Assert.True(field.HasTextError);
        Assert.Equal(HalfRed, field.Value);

        Tap(harness, Keys.Escape);
        Assert.False(field.IsEditingText);
        Assert.Equal(HalfRed, field.Value);
    }

    [Fact]
    public void Escape_DropsTheTypedCode_AndLeavingTheBoxAppliesIt()
    {
        var (harness, field) = Create(HalfRed);
        Type(harness, field, "#00FF00");
        Tap(harness, Keys.Escape);
        Assert.Equal(HalfRed, field.Value);

        Type(harness, field, "#00FF00");
        harness.Click(new Point(350, 250));
        harness.Settle();
        //  An empty part of the window leaves the keyboard where it is, as with any text box.
        Assert.True(field.IsEditingText);
        Assert.Equal(field.TextEditor.GetType().Name, harness.Desktop.FocusedKeyboardHandler?.GetType().Name);
        harness.Desktop.ClearKeyboardFocus();
        harness.Settle();

        Assert.False(field.IsEditingText);
        Assert.Equal(new Color(0, 255, 0, 128), field.Value.Value.ToXnaColor());
    }

    [Fact]
    public void AHexCode_KeepsTheIntensityOfAColorAboveOne()
    {
        var (harness, field) = Create(new ColorValue(4f, 2f, 0f, 1f));
        Type(harness, field, "#0080FF");

        Tap(harness, Keys.Enter);

        ColorValue value = field.Value.Value;
        Assert.Equal(0f, value.R, 3);
        Assert.Equal(4f * 128f / 255f, value.G, 3);
        Assert.Equal(4f, value.B, 3);
    }

    [Fact]
    public void AnInfiniteChannel_IsRefused_InAColorAboveOne()
    {
        var start = new ColorValue(4f, 2f, 0f, 1f);
        var (harness, field) = Create(start);
        Type(harness, field, "Vector3(Infinity, 0, 0)");

        Tap(harness, Keys.Enter);

        Assert.True(field.HasTextError);
        Assert.Equal(start, field.Value);
    }

    [Fact]
    public void AmongDifferentColors_ACodeTakesNothingOfTheLastColorShown()
    {
        var (harness, field) = Create(new ColorValue(4f, 0f, 0f, 0.5f));
        field.IsMixed = true;
        harness.Settle();
        Type(harness, field, "#00FF00");

        Tap(harness, Keys.Enter);

        Assert.Equal(new ColorValue(0f, 1f, 0f, 1f), field.Value);
    }

    [Fact]
    public void ACodeLeftUnchanged_ChangesNothing()
    {
        var (harness, field) = Create(new ColorValue(0.123f, 0.5f, 0.9f, 1f));
        ColorValue? before = field.Value;
        harness.Click(TextPoint(field));
        harness.Settle();

        Tap(harness, Keys.Enter);

        Assert.Equal(before, field.Value);
    }

    [Fact]
    public void TheCodeIsCopied_AndAPastedOneReplacesIt()
    {
        var (harness, field) = Create(HalfRed);
        harness.Click(TextPoint(field));
        harness.Settle();
        var clipboard = new MemoryClipboard();
        field.TextEditor.Clipboard = clipboard;

        Tap(harness, Keys.LeftControl, Keys.C);
        Assert.Equal("#FF000080", clipboard.Text);

        clipboard.Text = "#00FF00FF";
        Tap(harness, Keys.LeftControl, Keys.V);
        Tap(harness, Keys.Enter);

        Assert.Equal(new Color(0, 255, 0, 255), field.Value.Value.ToXnaColor());
    }

    private sealed class MemoryClipboard : StringClipboard
    {
        public override string Text { get; set; } = string.Empty;
    }

    private static (Harness, MGColorField) Create(ColorValue value, bool editable = true)
    {
        Harness harness = new();
        MGColorField field = new(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            ShowTextInput = true,
            ShowAlpha = true,
            IsTextEditable = editable,
        };
        field.Model.SetValueFromSource(value);
        harness.Window.SetContent(field);
        harness.Settle();
        return (harness, field);
    }

    private static Point TextPoint(MGColorField field) => new(field.LayoutBounds.X + 60, field.LayoutBounds.Center.Y);

    private static void Type(Harness harness, MGColorField field, string text)
    {
        harness.Click(TextPoint(field));
        harness.Settle();
        Assert.True(field.IsEditingText);
        field.TextEditor.SetText(text);
        harness.Settle();
    }

    private static void Tap(Harness harness, params Keys[] keys)
    {
        harness.Keys(keys);
        harness.Settle();
        harness.Keys();
        harness.Settle();
    }
}
