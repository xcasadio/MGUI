using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Text;

/// <summary>A scrolling text box keeps its caret, and so its text, in view, frame after frame.</summary>
public class TextBoxScrollingTests
{
    private const string LongText = "--level village --difficulty hard --seed 1234";

    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 1200, 600));
    private int _elapsed;

    [Fact]
    public void TheCaretAtTheEndOfALongText_StaysInsideTheBox()
    {
        var (desktop, textBox) = NewBox();
        textBox.SetText(LongText);
        Frames(desktop, 3);

        textBox.Caret.MoveToOriginalCharacterIndexOrEnd(LongText.Length, false);
        Frames(desktop, 10);

        AssertCaretInside(textBox);
    }

    [Fact]
    public void TheCaretBackAtTheStart_ShowsTheStartOfTheText()
    {
        var (desktop, textBox) = NewBox();
        textBox.SetText(LongText);
        Frames(desktop, 3);
        textBox.Caret.MoveToOriginalCharacterIndexOrEnd(LongText.Length, false);
        Frames(desktop, 10);

        textBox.Caret.MoveToOriginalCharacterIndexOrRight(0, true);
        Frames(desktop, 10);

        AssertCaretInside(textBox);
        Assert.True(textBox.TextBlockComponent.Element.LayoutBounds.Left >= textBox.LayoutBounds.Left);
    }

    [Fact]
    public void AShortTextSetByCode_IsVisibleAfterALongOne()
    {
        var (desktop, textBox) = NewBox();
        TypeAtTheEnd(desktop, textBox, LongText);

        textBox.SetText("--level a");
        Frames(desktop, 5);

        AssertTextStartsInside(textBox);
        AssertCaretInside(textBox);
    }

    [Fact]
    public void AWidenedBox_ShowsTheStartOfTheTextWhenItHasRoom()
    {
        var (desktop, textBox) = NewBox();
        TypeAtTheEnd(desktop, textBox, LongText);

        textBox.PreferredWidth = 500;
        Frames(desktop, 5);

        AssertTextStartsInside(textBox);
        AssertCaretInside(textBox);
    }

    [Fact]
    public void TheCaretBackAtTheStart_PutsTheTextWhereItStarted()
    {
        var (desktop, textBox) = NewBox();
        textBox.SetText(LongText);
        Frames(desktop, 3);
        int left = textBox.TextBlockComponent.Element.LayoutBounds.Left;
        textBox.Caret.MoveToOriginalCharacterIndexOrEnd(LongText.Length, false);
        Frames(desktop, 10);

        textBox.Caret.MoveToOriginalCharacterIndexOrRight(0, true);
        Frames(desktop, 10);

        Assert.Equal(left, textBox.TextBlockComponent.Element.LayoutBounds.Left);
    }

    [Theory]
    [InlineData(false, 5)]
    [InlineData(false, 44)]
    [InlineData(true, 5)]
    [InlineData(true, 44)]
    public void TheCaret_FollowsItsWindow(bool scrolling, int index)
    {
        var (desktop, textBox) = NewBox();
        textBox.EnableScrolling = scrolling;
        textBox.SetText(LongText);
        Frames(desktop, 3);
        textBox.Caret.MoveToOriginalCharacterIndexOrEnd(index, true);
        Frames(desktop, 10);
        var before = textBox.Caret.Position!.Value.Bounds;

        desktop.Windows[0].Left += 100;
        desktop.Windows[0].Top += 40;
        Frames(desktop, 5);

        var after = textBox.Caret.Position!.Value.Bounds;
        Assert.Equal(new Rectangle(before.X + 100, before.Y + 40, before.Width, before.Height), after);
    }

    [Fact]
    public void ATextSetByCode_DoesNotMoveTheCaretToAnotherCharacter()
    {
        var (desktop, textBox) = NewBox();
        TypeAtTheEnd(desktop, textBox, LongText);
        int index = textBox.Caret.Position!.Value.IndexInOriginalText;

        textBox.SetText("--level a");
        Frames(desktop, 5);

        Assert.Equal(index, textBox.Caret.Position!.Value.IndexInOriginalText);
    }

    [Fact]
    public void RedoThenBackspace_RemovesTheCharacterThatWasRedone()
    {
        var (desktop, textBox) = NewBox();
        TypeAtTheEnd(desktop, textBox, "Cube");
        textBox.SetText("Cubex");
        Frames(desktop, 5);
        textBox.Caret.MoveToOriginalCharacterIndexOrEnd(5, false);
        Frames(desktop, 5);
        var redone = textBox.Caret.Position!.Value;
        textBox.SetText("Cube");
        Frames(desktop, 5);

        //  What a redo does: the text, then the caret kept with it, before any layout.
        textBox.SetText("Cubex");
        textBox.Caret.Position = redone;
        textBox.UpdateSelf(default);
        Frames(desktop, 5);

        Assert.Equal(5, textBox.Caret.Position!.Value.IndexInOriginalText);
    }

    private void TypeAtTheEnd(MGDesktop desktop, MGTextBox textBox, string text)
    {
        textBox.SetText(text);
        Frames(desktop, 3);
        textBox.Caret.MoveToOriginalCharacterIndexOrEnd(text.Length, false);
        Frames(desktop, 10);
    }

    private static void AssertTextStartsInside(MGTextBox textBox)
    {
        var block = textBox.TextBlockComponent.Element.LayoutBounds;
        Assert.True(block.Left >= textBox.LayoutBounds.Left, $"text {block} starts before the box {textBox.LayoutBounds}");
    }

    private (MGDesktop Desktop, MGTextBox TextBox) NewBox()
    {
        var desktop = new MGDesktop(_runtime);
        var window = new MGWindow(desktop, 0, 0, 600, 400);
        var textBox = new MGTextBox(window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            PreferredWidth = 120,
            AcceptsReturn = false,
            WrapText = false,
            EnableScrolling = true,
        };
        window.SetContent(textBox);
        desktop.Windows.Add(window);
        Frames(desktop, 3);
        return (desktop, textBox);
    }

    private static void AssertCaretInside(MGTextBox textBox)
    {
        var caret = textBox.Caret.Position!.Value.Bounds;
        Assert.True(caret.Left >= textBox.LayoutBounds.Left && caret.Right <= textBox.LayoutBounds.Right,
            $"caret {caret} outside box {textBox.LayoutBounds}");
    }

    private void Frames(MGDesktop desktop, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_elapsed), TimeSpan.FromMilliseconds(16), default, default));
            desktop.Update();
            _elapsed += 16;
        }
    }
}
