using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Text;

/// <summary>Keys typed in a text box whose text was changed without them: by code, or by a redo.</summary>
public class TextBoxEditingAfterCodeChangeTests
{
    private const string LongText = "--level village --difficulty hard --seed 1234";

    private sealed class MemoryClipboard : StringClipboard
    {
        public override string Text { get; set; } = string.Empty;
    }

    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 1200, 600));
    private readonly MemoryClipboard _clipboard = new();
    private MGDesktop _desktop = null!;
    private MGTextBox _textBox = null!;
    private int _elapsed;

    [Fact]
    public void Paste_AfterTheCodeShortenedTheText_AddsAtTheEnd()
    {
        FocusABoxWithTheCaretAtTheEndOf(LongText);
        _textBox.SetText("--level a");
        Frames(3);
        _clipboard.Text = "!";

        Press(Keys.LeftControl, Keys.V);

        Assert.Equal("--level a!", _textBox.Text);
    }

    [Fact]
    public void Cut_OfASelectionThatTheCodeLeftPastTheText_DoesNotThrow()
    {
        FocusABoxWithTheCaretAtTheEndOf(LongText);
        _textBox.CurrentSelection = new(4, 30);
        _textBox.SetText("--level a");
        Frames(3);

        Press(Keys.LeftControl, Keys.X);

        Assert.Equal("--le", _textBox.Text);
    }

    [Fact]
    public void Paste_OverASelectionThatTheCodeLeftPastTheText_ReplacesWhatIsLeftOfIt()
    {
        FocusABoxWithTheCaretAtTheEndOf(LongText);
        _textBox.CurrentSelection = new(4, 30);
        _textBox.SetText("--level a");
        Frames(3);
        _clipboard.Text = "!";

        Press(Keys.LeftControl, Keys.V);

        Assert.Equal("--le!", _textBox.Text);
    }

    [Fact]
    public void RedoThenBackspace_RemovesTheCharacterThatWasRedone()
    {
        FocusABoxWithTheCaretAtTheEndOf("Cube");
        _clipboard.Text = "x";
        Press(Keys.LeftControl, Keys.V);
        Press(Keys.LeftControl, Keys.Z);
        Assert.Equal("Cube", _textBox.Text);

        Press(Keys.LeftControl, Keys.Y);
        Assert.Equal("Cubex", _textBox.Text);
        Press(Keys.Back);

        Assert.Equal("Cube", _textBox.Text);
    }

    [Fact]
    public void ALayoutThatChangesNothing_DoesNotPlaceTheCaretAgain()
    {
        FocusABoxWithTheCaretAtTheEndOf("Cube");
        var marked = _textBox.Caret.Position!.Value with { Bounds = new Rectangle(1, 2, 3, 4) };
        _textBox.Caret.Position = marked;

        //  The box is laid out again, and its text with it, at the same place.
        _textBox.MinWidth = 1;
        Frames(3);

        Assert.Equal(marked.Bounds, _textBox.Caret.Position!.Value.Bounds);
    }

    private MGTextBlock _other = null!;

    private void FocusABoxWithTheCaretAtTheEndOf(string text)
    {
        _desktop = new MGDesktop(_runtime);
        var window = new MGWindow(_desktop, 0, 0, 600, 400);
        var panel = new MGStackPanel(window, Orientation.Vertical);
        _textBox = new MGTextBox(window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            PreferredWidth = 120,
            AcceptsReturn = false,
            WrapText = false,
        };
        _textBox.Clipboard = _clipboard;
        _other = new MGTextBlock(window, "other");
        panel.TryAddChild(_textBox);
        panel.TryAddChild(_other);
        window.SetContent(panel);
        _desktop.Windows.Add(window);
        _textBox.SetText(text);
        Frames(3);
        _textBox.RequestFocus();
        Frames(3);
        _textBox.Caret.MoveToOriginalCharacterIndexOrEnd(text.Length, false);
        Frames(3);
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
