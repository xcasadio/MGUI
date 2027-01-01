using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Text;

/// <summary>The caret after its text was laid out again: other lines, fewer characters, or no caret at all.</summary>
public class TextBoxCaretAfterRelayoutTests
{
    private const string LongText = "--level village --difficulty hard --seed 1234";

    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 1200, 600));
    private MGDesktop _desktop = null!;
    private MGTextBox _textBox = null!;
    private int _elapsed;

    [Fact]
    public void LeftArrow_AfterTheCodeShortenedTheText_StepsBackFromTheEnd()
    {
        NewBox(300, wrap: false);
        PlaceTheCaret(LongText, LongText.Length, leftSide: false);
        _textBox.SetText("--level a");
        Frames(3);

        Press(Keys.Left);

        Assert.Equal(8, _textBox.Caret.Position!.Value.IndexInOriginalText);
    }

    [Fact]
    public void LeftArrow_AfterTheCodeChangedTheLineBreaksBeforeTheCaret_MovesOneCharacter()
    {
        NewBox(300, wrap: false);
        PlaceTheCaret("one two\nthree", 10, leftSide: true);
        _textBox.SetText("o\n\n two\nthree");
        Frames(3);

        Press(Keys.Left);

        Assert.Equal(9, _textBox.Caret.Position!.Value.IndexInOriginalText);
    }

    [Theory]
    [InlineData("aaaa bbbb cccc dddd\n\ntwo", 21)]
    [InlineData("aaaa bbbb", 5)]
    public void ACaretAtTheStartOfAWord_FollowsItWhenTheLinesChange(string text, int index)
    {
        NewBox(300, wrap: true);
        PlaceTheCaret(text, index, leftSide: true);

        _textBox.PreferredWidth = 60;
        Frames(5);
        var shown = _textBox.Caret.Position!.Value.Bounds;

        _textBox.Caret.MoveToOriginalCharacterIndexOrEnd(index, true);
        Assert.Equal(_textBox.Caret.Position!.Value.Bounds, shown);
    }

    [Fact]
    public void ACaretAtTheEndOfAWrappedLine_StaysAtTheEndOfItWhenTheBoxMoves()
    {
        NewBox(60, wrap: true);
        PlaceTheCaret("aaaa bbbb", 0, leftSide: true);
        Press(Keys.End);
        var before = _textBox.Caret.Position!.Value.Bounds;

        _desktop.Windows[0].Left += 40;
        Frames(5);

        Assert.Equal(new Rectangle(before.X + 40, before.Y, before.Width, before.Height), _textBox.Caret.Position!.Value.Bounds);
    }

    [Fact]
    public void AShortTextSetByCodeInAReadOnlyBox_IsVisible()
    {
        NewBox(120, wrap: false);
        _textBox.EnableScrolling = true;
        PlaceTheCaret(LongText, LongText.Length, leftSide: false);

        _textBox.IsReadonly = true;
        _textBox.SetText("--level a");
        Frames(5);

        var block = _textBox.TextBlockComponent.Element.LayoutBounds;
        Assert.True(block.Left >= _textBox.LayoutBounds.Left, $"text {block} starts before the box {_textBox.LayoutBounds}");
    }

    private void NewBox(int width, bool wrap)
    {
        _desktop = new MGDesktop(_runtime);
        var window = new MGWindow(_desktop, 0, 0, 600, 400);
        var panel = new MGStackPanel(window, Orientation.Vertical);
        _textBox = new MGTextBox(window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            PreferredWidth = width,
            AcceptsReturn = true,
            WrapText = wrap,
        };
        panel.TryAddChild(_textBox);
        window.SetContent(panel);
        _desktop.Windows.Add(window);
    }

    private void PlaceTheCaret(string text, int index, bool leftSide)
    {
        _textBox.SetText(text);
        Frames(3);
        _textBox.RequestFocus();
        Frames(3);
        _textBox.Caret.MoveToOriginalCharacterIndexOrEnd(index, leftSide);
        Frames(10);
        Assert.Same(_textBox, _desktop.FocusedKeyboardHandler);
    }

    private void Press(params Keys[] keys)
    {
        Frame(new KeyboardState(keys));
        Frames(3);
    }

    private void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Frame(default);
        }
    }

    private void Frame(KeyboardState keyboard)
    {
        _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_elapsed), TimeSpan.FromMilliseconds(16), default, keyboard));
        _desktop.Update();
        _elapsed += 16;
    }
}
