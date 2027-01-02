using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Brushes.BorderBrushes;
using Thickness = MonoGame.Extended.Thickness;
using System.Collections.Generic;
using MGUI.Shared.Helpers;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Linq;
using Orientation = MGUI.Core.UI.Orientation;

namespace MGUI.Tests.Controls;

/// <summary>
/// A press that starts somewhere else and is released over a control must not act on it: releasing a splitter drag over a slider must not
/// write its value.
/// </summary>
public class ForeignPressReleaseTests
{
    /// <summary>A point of the window that no control of these tests covers.</summary>
    private static readonly Point Elsewhere = new(380, 280);

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void Slider_ReleaseOfAForeignPress_WritesNothing(Orientation orientation)
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10, false, null, null, orientation));

        harness.PressAndRelease(Elsewhere, PointOfTrack(slider, 0.75f));

        Assert.Equal(10, slider.Value);
    }

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void Slider_ClickOnTheTrack_WritesTheValue(Orientation orientation)
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10, false, null, null, orientation));

        harness.Click(PointOfTrack(slider, 0.75f));

        Assert.InRange(slider.Value, 60, 90);
    }

    [Fact]
    public void Slider_PressOnTheTrackReleasedFurtherAlongIt_WritesTheReleasedValue()
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10));

        harness.PressAndRelease(PointOfTrack(slider, 0.4f), PointOfTrack(slider, 0.75f));

        Assert.InRange(slider.Value, 60, 90);
    }

    [Fact]
    public void Slider_ThumbDraggedOutsideAndReleasedThere_FollowsTheDrag()
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10));
        Point thumb = PointOfTrack(slider, 0.1f);

        harness.PressAndRelease(thumb, new Point(Elsewhere.X, Elsewhere.Y));

        Assert.Equal(100, slider.Value);
    }

    [Fact]
    public void ComboBox_ReleaseOfAForeignPress_DoesNotOpenIt()
    {
        var (harness, combo) = Create(window => CreateComboBox(window));

        harness.PressAndRelease(Elsewhere, combo.LayoutBounds.Center);

        Assert.False(combo.IsDropdownOpen);
    }

    [Fact]
    public void ComboBox_ClickOpensIt_AndAClickOnAnItemSelectsIt()
    {
        var (harness, combo) = Create(window => CreateComboBox(window));
        harness.Click(combo.LayoutBounds.Center);
        Assert.True(combo.IsDropdownOpen);
        harness.Settle();

        harness.Click(CenterOf(combo.DropdownStackPanel.Children[2]));

        Assert.Equal("c", combo.SelectedItem);
        Assert.False(combo.IsDropdownOpen);
    }

    [Fact]
    public void ComboBox_ReleaseOfAForeignPressOverAnOpenItem_SelectsNothing()
    {
        var (harness, combo) = Create(window => CreateComboBox(window));
        harness.Click(combo.LayoutBounds.Center);
        harness.Settle();
        string before = combo.SelectedItem;

        harness.PressAndRelease(Elsewhere, CenterOf(combo.DropdownStackPanel.Children[2]));

        Assert.Equal(before, combo.SelectedItem);
    }

    [Fact]
    public void ComboBox_PressOnAnItemReleasedOnAnother_SelectsTheReleasedOne()
    {
        var (harness, combo) = Create(window => CreateComboBox(window));
        harness.Click(combo.LayoutBounds.Center);
        harness.Settle();

        harness.PressAndRelease(CenterOf(combo.DropdownStackPanel.Children[1]), CenterOf(combo.DropdownStackPanel.Children[2]));

        Assert.Equal("c", combo.SelectedItem);
    }

    [Fact]
    public void ColorField_ReleaseOfAForeignPressOverItsResetButton_KeepsTheColor()
    {
        var (harness, field) = Create(window => CreateColorField(window));
        int opened = 0;
        field.PopupOpened += (_, _) => opened++;

        harness.PressAndRelease(Elsewhere, ResetButtonOf(field));
        harness.PressAndRelease(Elsewhere, field.LayoutBounds.Center);

        Assert.Equal(Red, field.Value);
        Assert.Equal(0, opened);
    }

    [Fact]
    public void ColorField_ClickOnItsResetButtonResets_AndAClickOnTheFieldOpensThePopup()
    {
        var (harness, field) = Create(window => CreateColorField(window));
        int opened = 0;
        field.PopupOpened += (_, _) => opened++;

        harness.Click(ResetButtonOf(field));
        Assert.Equal(Blue, field.Value);
        Assert.Equal(0, opened);

        harness.Click(field.LayoutBounds.Center);
        Assert.Equal(1, opened);
    }

    [Fact]
    public void Slider_ThatGrowsUnderThePressPointDuringTheDrag_WritesNothing()
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10));
        Point press = new(300, slider.LayoutBounds.Center.Y);

        //  A splitter dragged left then brought back: the control now covers where the button went down.
        harness.PressAndRelease(press, new Point(150, press.Y), () => { slider.PreferredWidth = 380; harness.Settle(); });

        Assert.Equal(10, slider.Value);
    }

    [Fact]
    public void ComboBox_ThatGrowsUnderThePressPointDuringTheDrag_StaysClosed()
    {
        var (harness, combo) = Create(window => CreateComboBox(window));
        Point press = new(300, combo.LayoutBounds.Center.Y);

        harness.PressAndRelease(press, new Point(100, press.Y), () => { combo.PreferredWidth = 380; harness.Settle(); });

        Assert.False(combo.IsDropdownOpen);
    }

    [Fact]
    public void Slider_PressedOnThePartHiddenByAScroll_WritesNothing()
    {
        Harness harness = new();
        MGStackPanel page = new(harness.Window, Orientation.Vertical);
        page.TryAddChild(new MGTextBlock(harness.Window, "Header") { PreferredHeight = 60 });
        MGSlider slider = new(harness.Window, 0, 100, 10, false, null, null, Orientation.Vertical) { PreferredHeight = 400, PreferredWidth = 40 };
        MGScrollViewer viewer = new(harness.Window) { PreferredHeight = 150 };
        viewer.SetContent(slider);
        page.TryAddChild(viewer);
        harness.Window.SetContent(page);
        harness.Settle();
        viewer.VerticalOffset = 100;
        harness.Settle();
        int visibleTop = viewer.LayoutBounds.Top;

        //  Above the scroll viewer, where the slider is scrolled out of view.
        harness.PressAndRelease(new Point(20, visibleTop - 30), new Point(20, visibleTop + 60));

        Assert.Equal(10, slider.Value);
    }

    [Fact]
    public void ListBox_ControlAndShiftClicks_KeepExtendingTheSelection()
    {
        var (harness, list) = Create(window => CreateListBox(window));
        list.SelectionMode = ListBoxSelectionMode.Multiple;
        harness.Click(CenterOf(list.ListBoxItems[0].ContentPresenter));

        harness.Keys(Microsoft.Xna.Framework.Input.Keys.LeftControl);
        harness.Click(CenterOf(list.ListBoxItems[2].ContentPresenter));
        Assert.Equal(new[] { "a", "c" }, list.SelectedItems.Select(x => x.Data).OrderBy(x => x));

        harness.Keys();
        harness.Click(CenterOf(list.ListBoxItems[0].ContentPresenter));
        harness.Keys(Microsoft.Xna.Framework.Input.Keys.LeftShift);
        harness.Click(CenterOf(list.ListBoxItems[2].ContentPresenter));
        Assert.Equal(new[] { "a", "b", "c" }, list.SelectedItems.Select(x => x.Data).OrderBy(x => x));
    }

    [Fact]
    public void ComboBox_ReleaseOnAnItemOfAPressOnTheHeaderOfAScrolledList_SelectsNothing()
    {
        var (harness, combo) = Create(window =>
        {
            MGComboBox<string> box = new(window) { PreferredWidth = 160, MaxDropdownHeight = 120 };
            box.SetItemsSource(Enumerable.Range(0, 30).Select(x => $"i{x}").ToList());
            box.DropdownHeader = new MGTextBlock(window, "Header") { PreferredHeight = 30 };
            return box;
        });
        harness.Click(combo.LayoutBounds.Center);
        harness.Settle();
        MGScrollViewer viewer = combo.DropdownStackPanel.Parent as MGScrollViewer;
        Assert.NotNull(viewer);
        viewer.VerticalOffset = 100;
        harness.Settle();
        string before = combo.SelectedItem;
        Point header = CenterOf(combo.DropdownHeader);
        Point item = viewer.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, viewer.LayoutBounds.Center);

        harness.PressAndRelease(header, item);

        Assert.Equal(before, combo.SelectedItem);
    }

    private static readonly ColorValue Red = new(1f, 0f, 0f, 1f);
    private static readonly ColorValue Blue = new(0f, 0f, 1f, 1f);

    private static MGComboBox<string> CreateComboBox(MGWindow window)
    {
        MGComboBox<string> combo = new(window) { PreferredWidth = 160 };
        combo.SetItemsSource(new List<string> { "a", "b", "c" });
        return combo;
    }

    private static MGColorField CreateColorField(MGWindow window) => new(window) { DefaultValue = Blue, Value = Red };

    private static Point ResetButtonOf(MGColorField field)
        => new(field.LayoutBounds.Right - field.InnerPadding - field.ResetButtonWidth / 2, field.LayoutBounds.Center.Y);

    private static Point CenterOf(MGElement element)
        => element.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, element.LayoutBounds.Center);

    [Fact]
    public void ColorPaletteView_ReleaseOfAForeignPress_SelectsNothing()
    {
        var (harness, view) = Create(window => CreatePaletteView(window));

        harness.PressAndRelease(Elsewhere, SwatchOf(view, 1));

        Assert.Null(view.SelectedSwatch);
    }

    [Fact]
    public void ColorPaletteView_ClickSelects_AndAPressReleasedOnAnotherSwatchSelectsThatOne()
    {
        var (harness, view) = Create(window => CreatePaletteView(window));

        harness.Click(SwatchOf(view, 1));
        Assert.Same(view.Palette.Swatches[1], view.SelectedSwatch);

        harness.PressAndRelease(SwatchOf(view, 0), SwatchOf(view, 2));
        Assert.Same(view.Palette.Swatches[2], view.SelectedSwatch);
    }

    [Fact]
    public void ProgressButton_ReleaseOfAForeignPress_DoesNothing()
    {
        var (harness, button) = Create(window => CreateProgressButton(window));

        harness.PressAndRelease(Elsewhere, button.LayoutBounds.Center);

        Assert.True(button.IsPaused);
    }

    [Fact]
    public void ProgressButton_ClickResumes()
    {
        var (harness, button) = Create(window => CreateProgressButton(window));

        harness.Click(button.LayoutBounds.Center);

        Assert.False(button.IsPaused);
    }

    [Fact]
    public void ListBox_ReleaseOfAForeignPress_SelectsNothing()
    {
        var (harness, list) = Create(window => CreateListBox(window));

        harness.PressAndRelease(Elsewhere, CenterOf(list.ListBoxItems[1].ContentPresenter));

        Assert.Empty(list.SelectedItems ?? new List<MGListBoxItem<string>>().AsReadOnly());
    }

    [Fact]
    public void ListBox_ClickSelects_AndAPressReleasedOnAnotherItemSelectsThatOne()
    {
        var (harness, list) = Create(window => CreateListBox(window));

        harness.Click(CenterOf(list.ListBoxItems[1].ContentPresenter));
        Assert.Equal("b", Assert.Single(list.SelectedItems).Data);

        harness.PressAndRelease(CenterOf(list.ListBoxItems[0].ContentPresenter), CenterOf(list.ListBoxItems[2].ContentPresenter));
        Assert.Equal("c", Assert.Single(list.SelectedItems).Data);
    }

    private static MGColorPaletteView CreatePaletteView(MGWindow window)
    {
        MGColorPalette palette = new("Test");
        palette.AddSwatch("Red", Red);
        palette.AddSwatch("Blue", Blue);
        palette.AddSwatch("Red again", Red);
        return new(window, palette);
    }

    private static Point SwatchOf(MGColorPaletteView view, int index)
        => MGColorPaletteView.GetSwatchBounds(view.LayoutBounds, index, view.Columns, view.SwatchSize, view.Spacing, view.BorderThickness).Center;

    private static MGProgressButton CreateProgressButton(MGWindow window)
        => new(window, new Thickness(1), MGUniformBorderBrush.Black)
        {
            PreferredWidth = 120,
            PreferredHeight = 30,
            IsPaused = true,
            ActionWhenPaused = ProgressButtonActionType.Resume,
        };

    private static MGListBox<string> CreateListBox(MGWindow window)
    {
        MGListBox<string> list = new(window) { PreferredWidth = 160, PreferredHeight = 150 };
        list.SetItemsSource(new List<string> { "a", "b", "c" });
        return list;
    }

    private static Point PointOfTrack(MGSlider slider, float ratio)
    {
        var bounds = slider.LayoutBounds;
        return slider.Orientation == Orientation.Horizontal
            ? new Point(bounds.Left + (int)(bounds.Width * ratio), bounds.Center.Y)
            : new Point(bounds.Center.X, bounds.Top + (int)(bounds.Height * ratio));
    }

    private static (Harness, T) Create<T>(Func<MGWindow, T> createControl) where T : MGElement
    {
        Harness harness = new();
        T control = createControl(harness.Window);
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        if (control is MGSlider slider)
        {
            slider.PreferredWidth = slider.Orientation == Orientation.Horizontal ? 200 : 40;
            slider.PreferredHeight = slider.Orientation == Orientation.Horizontal ? 30 : 200;
        }

        harness.Window.SetContent(control);
        harness.Settle();
        return (harness, control);
    }

    internal sealed class Harness
    {
        private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 640, 360));
        private int _elapsedMs;
        private Point _mouse = new(-50, -50);
        private KeyboardState _keyboard;
        private ButtonState _leftButton = ButtonState.Released;

        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }

        public Harness()
        {
            Desktop = new MGDesktop(_runtime);
            Window = new MGWindow(Desktop, 0, 0, 400, 300) { WindowStyle = WindowStyle.None };
            Desktop.Windows.Add(Window);
        }

        public void Settle()
        {
            Frame();
            Frame();
            Desktop.Draw();
            Frame();
        }

        public void Click(Point position) => PressAndRelease(position, position);

        public void Keys(params Microsoft.Xna.Framework.Input.Keys[] keys) => _keyboard = new KeyboardState(keys);

        public void PressAndRelease(Point press, Point release, Action whilePressed = null)
        {
            Mouse(press, ButtonState.Released);
            Mouse(press, ButtonState.Pressed);
            //  A first small move starts the drag while the mouse is still over what was pressed.
            Mouse(new Point(press.X + Math.Clamp(release.X - press.X, -6, 6), press.Y + Math.Clamp(release.Y - press.Y, -6, 6)), ButtonState.Pressed);
            whilePressed?.Invoke();
            Mouse(release, ButtonState.Pressed);
            Mouse(release, ButtonState.Released);
        }

        private void Mouse(Point position, ButtonState leftButton)
        {
            _mouse = position;
            _leftButton = leftButton;
            Frame();
            Frame();
        }

        private void Frame()
        {
            _elapsedMs += 16;
            _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_elapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(_mouse.X, _mouse.Y, 0, _leftButton, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                _keyboard));
            Desktop.Update();
        }
    }
}
