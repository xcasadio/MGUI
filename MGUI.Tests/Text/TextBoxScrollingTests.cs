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
