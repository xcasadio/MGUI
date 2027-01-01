using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;

namespace MGUI.Core.UI.Containers.Grids;

/// <summary>The selection and grid line rules shared by <see cref="MGGrid"/> and <see cref="MGUniformGrid"/>.</summary>
internal static class GridSharing
{
    /// <summary>The handler that drives the selection of a grid with the left mouse button.<para/>
    /// Descendant: clicking an interactive element inside a cell (such as a button or checkbox that consumes the click) must still update
    /// the grid's selection. Deliberately not <see cref="HandledInputPolicy.Any"/>, which would also make the grid react to clicks aimed at
    /// a context menu or window drawn overtop of it.</summary>
    internal static MouseHandler CreateSelectionMouseHandler(MGElement grid, MouseTracker mouse, Action onPressed, Action<Point, bool> updateSelection)
    {
        var handler = mouse.CreateHandler(grid, null, HandledInputPolicy.Self | HandledInputPolicy.Descendant);
        handler.LMBPressedInside += (sender, e) =>
        {
            onPressed();
            updateSelection(grid.ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position), false);
        };
        handler.LMBReleasedInside += (sender, e) =>
            updateSelection(grid.ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position), true);
        return handler;
    }

    /// <summary>The cell of <paramref name="cellBounds"/> under <paramref name="position"/> (layout coordinates), within what the parent
    /// <see cref="MGScrollViewer"/> shows.</summary>
    internal static TCell? FindCell<TCell>(MGElement grid, Dictionary<TCell, Rectangle> cellBounds, Point position)
        where TCell : struct
    {
        var Viewport = grid.LayoutBounds; // Does this also need to be translated by grid.Origin?
        if (grid.TryFindParentOfType(out MGScrollViewer SV, false))
        {
            // Viewport formula for nested ScrollViewers — analysed and confirmed correct.
            // grid.Origin = UA.Offset = accumulated scroll-offset of ALL ancestor SVs.
            // SV.Origin   = UA.Offset = accumulated scroll-offset of SV's own ancestors.
            // Origin - SV.Origin = this SV's own scroll-offset only.
            // Translating SV.ContentViewport by that delta gives the correct visible range
            // in layout coordinates for any level of SV nesting.
            // Mouse events that reach the grid are already clipped by every ancestor SV,
            // so we only need to check against the immediate parent SV.
            // See: MGUI.Samples/Features/NestedScrollViewerTest for a live validation.
            Viewport = SV.ContentViewport.GetTranslated(grid.Origin - SV.Origin);
        }

        foreach (var KVP in cellBounds)
        {
            if (KVP.Value.ContainsInclusive(position) && Viewport.ContainsInclusive(position))
            {
                return KVP.Key;
            }
        }

        return null;
    }

    /// <summary>Whether a click falls on what is already selected. Each flag says that both the selection at the start of the press and
    /// the current one share that part with the clicked cell.</summary>
    internal static bool IsClickOnSelection(GridSelectionMode mode, bool sameRow, bool sameColumn, bool sameCell)
        => mode switch
        {
            GridSelectionMode.None => false,
            GridSelectionMode.Row => sameRow,
            GridSelectionMode.Column => sameColumn,
            GridSelectionMode.Cell => sameCell,
            _ => throw new NotImplementedException($"Unrecognized {nameof(GridSelectionMode)}: {mode}")
        };

    /// <summary>Whether a visible outer gridline has room to be drawn, which makes the grid pad its content.</summary>
    internal static bool HasOuterGridLineSpace(GridLinesVisibility visibility, int rowSpacing, int rowMargin, int columnSpacing, int columnMargin)
        => (rowSpacing > 0 && rowMargin < rowSpacing &&
            (visibility.HasFlag(GridLinesVisibility.TopEdge) || visibility.HasFlag(GridLinesVisibility.BottomEdge)))
        || (columnSpacing > 0 && columnMargin < columnSpacing &&
            (visibility.HasFlag(GridLinesVisibility.LeftEdge) || visibility.HasFlag(GridLinesVisibility.RightEdge)));

    /// <summary>Draws the visible gridlines in the order of <paramref name="intersection"/>. Pass static lambdas: this runs every frame.</summary>
    internal static void DrawGridLines<TGrid>(TGrid grid, ElementDrawArgs DA, Rectangle layoutBounds, GridLinesVisibility visibility,
        GridLineIntersection intersection, Action<TGrid, ElementDrawArgs, Rectangle> drawHorizontal, Action<TGrid, ElementDrawArgs, Rectangle> drawVertical)
    {
        var HasHorizontalGridLines = (visibility & GridLinesVisibility.AllHorizontal) != 0;
        var HasVerticalGridLines = (visibility & GridLinesVisibility.AllVertical) != 0;

        if (HasHorizontalGridLines && HasVerticalGridLines)
        {
            if (intersection == GridLineIntersection.HorizontalThenVertical)
            {
                drawHorizontal(grid, DA, layoutBounds);
                drawVertical(grid, DA, layoutBounds);
            }
            else if (intersection == GridLineIntersection.VerticalThenHorizontal)
            {
                drawVertical(grid, DA, layoutBounds);
                drawHorizontal(grid, DA, layoutBounds);
            }
            else
            {
                throw new NotImplementedException($"Unrecognized {nameof(GridLineIntersection)}: {intersection}");
            }
        }
        else if (HasHorizontalGridLines)
        {
            drawHorizontal(grid, DA, layoutBounds);
        }
        else if (HasVerticalGridLines)
        {
            drawVertical(grid, DA, layoutBounds);
        }
    }
}
