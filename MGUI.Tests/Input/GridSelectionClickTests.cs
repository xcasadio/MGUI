using MGUI.Core.UI;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Helpers;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Input;

/// <summary>The click rule of <see cref="MGGrid"/> and <see cref="MGUniformGrid"/>: a click selects the cell, a second click on the selection
/// removes it, a click elsewhere moves it.</summary>
public class GridSelectionClickTests
{
    private sealed class Host
    {
        private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 1280, 720));
        private int _elapsed;

        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }

        public Host()
        {
            Desktop = new(_runtime);
            Window = new(Desktop, 0, 0, 200, 150) { WindowStyle = WindowStyle.None, Padding = new Thickness(0) };
            Desktop.Windows.Add(Window);
        }

        public void Frame(Point position = default, bool pressed = false)
        {
            _elapsed += 1000;
            var left = pressed ? ButtonState.Pressed : ButtonState.Released;
            MouseState mouse = new(position.X, position.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
            _runtime.ApplyFrame(new(TimeSpan.FromMilliseconds(_elapsed), TimeSpan.FromMilliseconds(16), mouse, new KeyboardState()));
            Desktop.Update();
        }

        public void Click(MGElement grid, int row, int column)
        {
            Point position = new(grid.LayoutBounds.Left + column * 40 + 20, grid.LayoutBounds.Top + row * 30 + 15);
            Frame(position);
            Frame(position, true);
            Frame(position);
        }
    }

    [Theory]
    [InlineData(GridSelectionMode.Cell)]
    [InlineData(GridSelectionMode.Row)]
    [InlineData(GridSelectionMode.Column)]
    public void Grid_SelectsDeselectsAndMoves(GridSelectionMode mode)
    {
        Host host = new();
        MGGrid grid = NewGrid(host, mode);

        host.Click(grid, 1, 1);
        Assert.Same(grid.Rows[1], grid.CurrentSelection!.Value.Cell.Row);
        Assert.Same(grid.Columns[1], grid.CurrentSelection!.Value.Cell.Column);

        host.Click(grid, 1, 1);
        Assert.False(grid.HasSelection);

        host.Click(grid, 1, 1);
        host.Click(grid, 2, 2);
        Assert.Same(grid.Rows[2], grid.CurrentSelection!.Value.Cell.Row);
        Assert.Same(grid.Columns[2], grid.CurrentSelection!.Value.Cell.Column);
    }

    [Theory]
    [InlineData(GridSelectionMode.Cell)]
    [InlineData(GridSelectionMode.Row)]
    [InlineData(GridSelectionMode.Column)]
    public void UniformGrid_SelectsDeselectsAndMoves(GridSelectionMode mode)
    {
        Host host = new();
        MGUniformGrid grid = NewUniformGrid(host, mode);

        host.Click(grid, 1, 1);
        Assert.Equal(new GridCellIndex(1, 1), grid.CurrentSelection!.Value.Cell);

        host.Click(grid, 1, 1);
        Assert.False(grid.HasSelection);

        host.Click(grid, 1, 1);
        host.Click(grid, 2, 2);
        Assert.Equal(new GridCellIndex(2, 2), grid.CurrentSelection!.Value.Cell);
    }

    /// <summary>From cell (1,1), a second click elsewhere removes the selection when it falls on it (same row in row mode, same column in
    /// column mode) and moves it otherwise.</summary>
    [Theory]
    [InlineData(GridSelectionMode.Cell, 1, 2, true)]
    [InlineData(GridSelectionMode.Cell, 2, 1, true)]
    [InlineData(GridSelectionMode.Row, 1, 2, false)]
    [InlineData(GridSelectionMode.Row, 2, 1, true)]
    [InlineData(GridSelectionMode.Column, 1, 2, true)]
    [InlineData(GridSelectionMode.Column, 2, 1, false)]
    public void Grid_SecondClickOnTheSameRowOrColumn_FollowsTheMode(GridSelectionMode mode, int row, int column, bool selected)
    {
        Host host = new();
        MGGrid grid = NewGrid(host, mode);

        host.Click(grid, 1, 1);
        host.Click(grid, row, column);

        Assert.Equal(selected, grid.HasSelection);
        if (selected)
        {
            Assert.Same(grid.Rows[row], grid.CurrentSelection!.Value.Cell.Row);
            Assert.Same(grid.Columns[column], grid.CurrentSelection!.Value.Cell.Column);
        }
    }

    [Theory]
    [InlineData(GridSelectionMode.Cell, 1, 2, true)]
    [InlineData(GridSelectionMode.Cell, 2, 1, true)]
    [InlineData(GridSelectionMode.Row, 1, 2, false)]
    [InlineData(GridSelectionMode.Row, 2, 1, true)]
    [InlineData(GridSelectionMode.Column, 1, 2, true)]
    [InlineData(GridSelectionMode.Column, 2, 1, false)]
    public void UniformGrid_SecondClickOnTheSameRowOrColumn_FollowsTheMode(GridSelectionMode mode, int row, int column, bool selected)
    {
        Host host = new();
        MGUniformGrid grid = NewUniformGrid(host, mode);

        host.Click(grid, 1, 1);
        host.Click(grid, row, column);

        Assert.Equal(selected, grid.HasSelection);
        if (selected)
        {
            Assert.Equal(new GridCellIndex(row, column), grid.CurrentSelection!.Value.Cell);
        }
    }

    private static MGGrid NewGrid(Host host, GridSelectionMode mode)
    {
        MGGrid grid = new(host.Window) { SelectionMode = mode };
        for (int i = 0; i < 3; i++)
        {
            grid.AddRow(GridLength.CreatePixelLength(30));
            grid.AddColumn(GridLength.CreatePixelLength(40));
        }

        host.Window.SetContent(grid);
        host.Frame();
        return grid;
    }

    private static MGUniformGrid NewUniformGrid(Host host, GridSelectionMode mode)
    {
        MGUniformGrid grid = new(host.Window, 3, 3, new Size(40, 30)) { SelectionMode = mode };
        host.Window.SetContent(grid);
        host.Frame();
        return grid;
    }
}
