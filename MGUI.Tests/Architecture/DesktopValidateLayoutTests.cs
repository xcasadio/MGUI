using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Fixture = MGUI.Tests.Architecture.DesktopFrameAllocationMeasurements.Fixture;
using Harness = MGUI.Tests.Architecture.DesktopFrameAllocationMeasurements.Harness;

namespace MGUI.Tests.Architecture;

/// <summary>
/// <see cref="MGDesktop.ValidateLayout"/> (ADR-0041): a host that changes elements after <see cref="MGDesktop.Update"/> lays them out before
/// <see cref="MGDesktop.Draw(IUIDrawTransaction, float)"/>, so the draw of the same frame sees them at their place.
/// </summary>
public class DesktopValidateLayoutTests
{
    private static readonly Point Outside = new(600, 340);

    /// <summary>A bare window at (0, 0) holding a canvas, with a 10 x 10 border on it at (20, 30), hidden, laid out by two frames.</summary>
    private static (Harness Harness, MGCanvas Canvas, MGBorder Border) CreateCanvasWindow()
    {
        Harness harness = Harness.Create(Fixture.BareWindow);
        MGCanvas canvas = new(harness.Window);
        MGBorder border = new(harness.Window) { PreferredWidth = 10, PreferredHeight = 10, CanvasLeft = 20, CanvasTop = 30, Visibility = Visibility.Hidden };
        Assert.True(canvas.TryAddChild(border, 20, 30));
        harness.Window.SetContent(canvas);
        harness.Frame(Outside, ButtonState.Released);
        harness.Frame(Outside, ButtonState.Released);
        return (harness, canvas, border);
    }

    [Fact]
    public void AnElementMovedAndShownAfterTheUpdate_IsLaidOutAtItsNewPlace()
    {
        (Harness harness, _, MGBorder border) = CreateCanvasWindow();
        harness.Update(Outside, ButtonState.Released);
        Rectangle before = border.LayoutBounds;

        border.CanvasLeft = 70;
        border.CanvasTop = 90;
        border.Visibility = Visibility.Visible;

        //  The premise: without the call, the draw that follows would use the bounds of the update.
        Assert.Equal(before, border.LayoutBounds);

        harness.GetDesktop().ValidateLayout();

        Assert.Equal(new Rectangle(before.Left + 50, before.Top + 60, 10, 10), border.LayoutBounds);
    }

    [Fact]
    public void AValidWindow_IsNotLaidOutAgain_AndAWindowLaidOutBeforeTheUpdate_IsNotLaidOutAgainByIt()
    {
        (Harness harness, _, MGBorder border) = CreateCanvasWindow();
        int layouts = 0;
        harness.Window.OnLayoutUpdated += (_, _) => layouts++;

        harness.Update(Outside, ButtonState.Released);
        harness.GetDesktop().ValidateLayout();
        Assert.Equal(0, layouts);

        border.CanvasLeft = 70;
        harness.GetDesktop().ValidateLayout();
        Assert.Equal(1, layouts);

        harness.Update(Outside, ButtonState.Released);
        Assert.Equal(1, layouts);
    }

    [Fact]
    public void AWindowLaidOutBetweenTwoUpdates_ComputesItsHoveredElementAgain_AtTheNextUpdate()
    {
        (Harness harness, _, MGBorder border) = CreateCanvasWindow();
        harness.Update(Outside, ButtonState.Released);

        harness.GetDesktop().ValidateLayout();
        Assert.False(harness.Window.LaidOutSinceLastUpdate);

        border.CanvasLeft = 70;
        harness.GetDesktop().ValidateLayout();
        Assert.True(harness.Window.LaidOutSinceLastUpdate);

        //  The update reads the mark in its test of the hovered element (MGWindow.BeginUpdateInternal), then clears it.
        harness.Update(Outside, ButtonState.Released);
        Assert.False(harness.Window.LaidOutSinceLastUpdate);
    }

    [Fact]
    public void ValidateLayout_WithNothingInvalid_AllocatesNothing()
    {
        Harness harness = Harness.Create(Fixture.Full);
        harness.Update(Outside, ButtonState.Released);
        MGDesktop desktop = harness.GetDesktop();

        Assert.Equal(0, DesktopFrameAllocationMeasurements.Measure(desktop.ValidateLayout));
    }
}
