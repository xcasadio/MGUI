using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Focus;

/// <summary>Tab and Shift+Tab walk a scrolled screen as they did before the arrows and the gamepad reached what scrolling hides
/// (ADR-0056). The expected walks were read on MGUI 74397df5, the old defect included. They start from the element that gets the automatic
/// focus, given here by code: since ADR-0062, a Tab that gives the focus does not move it as well.</summary>
public class NavigationTabAsBeforeTests
{
    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 800, 600));
    private readonly MGDesktop _desktop;
    private int _time;

    public NavigationTabAsBeforeTests() => _desktop = new MGDesktop(_runtime);

    [Theory]
    [InlineData(false, false, "1 2 3 4 5 0 1 2 3 4 5 0 1 2 3 4 5 0 1 2 3 4 5 0 1 2 3 4 5 0")]
    [InlineData(false, true, "5 4 3 2 1 0 5 4 3 2 1 0 5 4 3 2 1 0 5 4 3 2 1 0 5 4 3 2 1 0")]
    [InlineData(true, false, "1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 14 15 16 17 18 19 14 15 16 17 18")]
    [InlineData(true, true, "5 4 3 2 1 0 6 5 4 3 2 1 7 6 5 4 3 2 8 7 6 5 4 3 9 8 7 6 5 4")]
    public void Tab_WalksAList_AsBefore(bool inAContainer, bool backwards, string expected)
    {
        MGWindow window = new(_desktop, 0, 0, 300, 120) { WindowStyle = WindowStyle.None };
        MGScrollViewer viewer = new(window);
        MGStackPanel stack = new(window, Orientation.Vertical);
        List<MGElement> column = new();
        for (int i = 0; i < 20; i++)
        {
            MGButton button = new(window) { PreferredWidth = 100, PreferredHeight = 20, HorizontalAlignment = HorizontalAlignment.Left };
            stack.TryAddChild(button);
            column.Add(button);
        }

        if (inAContainer)
        {
            MGBorder border = new(window);
            border.SetContent(stack);
            viewer.SetContent(border);
        }
        else
        {
            viewer.SetContent(stack);
        }

        window.SetContent(viewer);
        Show(window);

        Assert.Equal(expected, Walk(column, backwards));
    }

    [Theory]
    [InlineData(260, false, "2 11 12 13 14 15 16 17 18 19 11 12 13 14 15 16 17 18 19 11 12 13 14 15 16 17 18 19 11 12")]
    [InlineData(260, true, "0 14 13 12 11 19 18 17 16 15 14 13 12 11 19 18 17 16 15 14 13 12 11 19 18 17 16 15 14 13")]
    [InlineData(180, false, "2 14 15 16 17 18 19 14 15 16 17 18 19 14 15 16 17 18 19 14 15 16 17 18 19 14 15 16 17 18")]
    [InlineData(180, true, "0 14 19 18 17 16 15 14 19 18 17 16 15 14 19 18 17 16 15 14 19 18 17 16 15 14 19 18 17 16")]
    public void Tab_WalksAnInspector_AsBefore(int height, bool backwards, string expected)
    {
        MGWindow window = new(_desktop, 0, 0, 400, height);
        MGInspector inspector = new(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        window.SetContent(inspector);
        InspectorBuilder builder = new();
        var category = builder.Category("Rows");
        for (int i = 0; i < 20; i++)
        {
            if (i % 2 == 0)
                category.Property($"Text{i}", new InspectorProperty<string>(() => "Value"));
            else
                category.Property($"Flag{i}", new InspectorProperty<bool>(() => true, _ => true));
        }

        inspector.Tree = builder.Build();
        Show(window);
        List<MGElement> editors = new();
        for (int i = 0; i < 20; i++)
        {
            Assert.True(inspector.Tree.TryFind($"Rows/{(i % 2 == 0 ? "Text" : "Flag")}{i}", out var node));
            Assert.True(inspector.TryGetRow(node, out var row));
            editors.Add(row.Root.TraverseVisualTree().Single(element => element is MGCheckBox or MGTextBox));
        }

        Assert.Equal(expected, Walk(editors, backwards));
    }

    /// <summary>The rows that have the focus after each of 30 presses, "-" for none.</summary>
    private string Walk(List<MGElement> column, bool backwards)
    {
        List<string> visited = new();
        _desktop.ResolveAutoFocusTarget(_desktop.Windows[0], true).Focus();
        for (int i = 0; i < 30; i++)
        {
            Frame(backwards ? new KeyboardState(Keys.LeftShift, Keys.Tab) : new KeyboardState(Keys.Tab));
            Frame(default);
            Frame(default);
            int index = column.IndexOf(_desktop.FocusedKeyboardHandler);
            visited.Add(index < 0 ? "-" : index.ToString());
        }

        return string.Join(" ", visited);
    }

    private void Show(MGWindow window)
    {
        _desktop.Windows.Add(window);
        Frame(default);
        Frame(default);
    }

    private void Frame(KeyboardState keyboard)
    {
        MouseState mouse = new(798, 598, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_time += 16), TimeSpan.FromMilliseconds(16), mouse, keyboard));
        _desktop.Update();
    }
}
