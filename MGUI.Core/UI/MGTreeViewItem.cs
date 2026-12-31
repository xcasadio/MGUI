using System.Collections.ObjectModel;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Styling;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using MGUI.Shared.Helpers;

namespace MGUI.Core.UI;

/// <summary>
/// Represents an individual node in a <see cref="MGTreeView"/> that can contain child nodes.
/// </summary>
public class MGTreeViewItem : MGSingleContentHost
{
    private sealed class TreeViewExpanderToggleButton : MGToggleButton
    {
        public TreeViewExpanderToggleButton(MGWindow window, bool isChecked)
            : base(window, isChecked)
        {
            ApplyNeutralChrome();
        }

        public void ApplyNeutralChrome()
        {
            // ADR-0005/S2: called both from the constructor and from OnThemeChanged below — classified Theme for
            // both call sites (no ToggleButton template exists today; a future one would win over this chrome).
            SetBorderThicknessTagged(new(0), UIValueResolutionSource.Theme(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            SetBorderBrushTagged(MGUniformBorderBrush.Transparent, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
            SetBackgroundAll(SolidFillBrushes.Transparent, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
            // ADR-0005/S5: tagged directly (not through the CheckedBackgroundBrush proxy, which the R5 facade
            // sweep would attribute LocalValue) so this stays Theme, consistent with the rest of this chrome.
            SetBackgroundSlot(UIValueSlot.Selected, SolidFillBrushes.Transparent, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
            SetPadding(new(0), UIValueResolutionSource.Theme(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            // The expander column's width is the reserved, exact width computed by UpdateExpanderButtonWidth (below), not a
            // margin: a leaf and a sibling with children must start their header text at the same X.
            SetMargin(new(0), UIValueResolutionSource.Theme(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            // MGToggleButton's own constructor sets MinWidth = 16 (a plain, untagged local value): left as-is, it would clamp
            // PreferredWidth (set by UpdateExpanderButtonWidth) from ever going below 16, defeating an ExpanderButtonSize < 16.
            MinWidth = 0;
            SetMinHeight(10, UIValueResolutionSource.Theme(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            HorizontalContentAlignment = HorizontalAlignment.Center;
            VerticalContentAlignment = VerticalAlignment.Center;
        }

        protected internal override void OnThemeChanged(MGTheme PreviousTheme, MGTheme CurrentTheme)
        {
            base.OnThemeChanged(PreviousTheme, CurrentTheme);
            ApplyNeutralChrome();
        }
    }

    /// <summary>True for the private button of the triangle, which a layout may shift like the other parts of a row.</summary>
    internal static bool IsExpanderButtonType(Type type) => type == typeof(TreeViewExpanderToggleButton);

    internal static bool ShouldToggleExpansionOnHeaderClick(bool hasItems, int clickCount)
        => hasItems && clickCount == 1;

    internal static bool ShouldRaiseItemDoubleClicked(bool hasItems, int clickCount)
        => hasItems && MouseTracker.IsDoubleClickCount(clickCount);

    internal static bool ShouldRaiseItemDoubleClicked(bool hasItems, int clickCount, bool sequenceStartedOnHeaderBody, bool clickedExpander)
        => hasItems && MouseTracker.IsDoubleClickCount(clickCount) && sequenceStartedOnHeaderBody && !clickedExpander;

    private object _Header;
    private int _Level;
    private MGTreeViewItem _ParentItem;
    private bool _IsExpanded;
    private readonly ObservableCollection<MGTreeViewItem> _Items;
    internal MGTreeView _OwnerTreeView;
    private object _HeaderTemplate;
    private long? _LastHeaderBodySequenceId;
    private bool _HasStoredSelectionVisualState;

    /// <summary>
    /// Gets the visual element that displays the header content.
    /// </summary>
    public MGElement HeaderContent { get; private set; }

    /// <summary>
    /// Gets or sets the content to display in the header of this tree view item.
    /// </summary>
    public object Header
    {
        get => _Header;
        set
        {
            if (_Header != value)
            {
                _Header = value;
                UpdateHeaderContent();
                NotifyPropertyChanged(nameof(Header));
            }
        }
    }

    /// <summary>
    /// Updates the HeaderContent based on the current Header value.
    /// </summary>
    private void UpdateHeaderContent()
    {
        if (_Header is string text)
        {
            HeaderContent = MGControlTemplateCatalog.CreateDefaultTreeViewItemHeaderContent(SelfOrParentWindow, text);
        }
        else if (_Header is MGElement element)
        {
            HeaderContent = element;
        }
        else if (_Header != null)
        {
            HeaderContent = MGControlTemplateCatalog.CreateDefaultTreeViewItemHeaderContent(SelfOrParentWindow, _Header);
        }
        else
        {
            HeaderContent = MGControlTemplateCatalog.CreateDefaultTreeViewItemHeaderContent(SelfOrParentWindow, null);
        }

        using (HeaderContainer.AllowChangingContentTemporarily())
            HeaderContainer.SetContent(HeaderContent);
    }

    /// <summary>
    /// Gets or sets the depth level of this item in the tree hierarchy (0 for root items).
    /// </summary>
    public int Level
    {
        get => _Level;
        set
        {
            if (_Level != value)
            {
                _Level = value;
                NotifyPropertyChanged(nameof(Level));
            }
        }
    }

    /// <summary>
    /// Gets or sets the parent item of this tree view item. Null if this is a root item.
    /// </summary>
    public MGTreeViewItem ParentItem
    {
        get => _ParentItem;
        internal set => _ParentItem = value;
    }

    /// <summary>
    /// Gets or sets whether this item is expanded to show its children.
    /// </summary>
    public bool IsExpanded
    {
        get => _IsExpanded;
        set
        {
            if (_IsExpanded != value)
            {
                _IsExpanded = value;
                SetExpanderButtonState(value);
                UpdateChildrenVisibility();
                NotifyPropertyChanged(nameof(IsExpanded));
            }
        }
    }

    /// <summary>
    /// Gets the collection of child items.
    /// </summary>
    public IReadOnlyList<MGTreeViewItem> Items => _Items;

    /// <summary>
    /// Gets whether this item has any child items.
    /// </summary>
    public bool HasItems => Items?.Count > 0;

    /// <summary>
    /// Gets the <see cref="MGTreeView"/> that owns this item.
    /// </summary>
    public MGTreeView OwnerTreeView => _OwnerTreeView;

    /// <summary>
    /// Gets or sets the template used to display the header content (placeholder for future template support).
    /// </summary>
    public object HeaderTemplate
    {
        get => _HeaderTemplate;
        set
        {
            if (_HeaderTemplate != value)
            {
                _HeaderTemplate = value;
                NotifyPropertyChanged(nameof(HeaderTemplate));
            }
        }
    }

    /// <summary>
    /// Occurs when this item is expanded to show its children.
    /// </summary>
    public event EventHandler Expanded;

    /// <summary>
    /// Occurs when this item is collapsed to hide its children.
    /// </summary>
    public event EventHandler Collapsed;

    private MGBorder IndentationBorder { get; set; }
    private TreeViewExpanderToggleButton ExpanderButton { get; set; }
    private MGBorder HeaderContainer { get; set; }
    internal MGStackPanel ChildrenPanel { get; private set; }
    private MGDockPanel HeaderPanel { get; set; }

    private void ApplyExpanderButtonVisuals()
    {
        if (ExpanderButton == null)
        {
            return;
        }

        ExpanderButton.ApplyNeutralChrome();
    }

    public MGTreeViewItem(MGWindow Window) : base(Window, MGElementType.TreeViewItem)
    {
        using (BeginInitializing())
        {
            _Items = new ObservableCollection<MGTreeViewItem>();
            _Items.CollectionChanged += Items_CollectionChanged;

            var mainPanel = new MGStackPanel(Window, Orientation.Vertical);
            HeaderPanel = new MGDockPanel(Window);
            IndentationBorder = new MGBorder(Window);
            IndentationBorder.SetBorderThickness(new(0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            HeaderPanel.TryAddChild(IndentationBorder, Dock.Left);
            ExpanderButton = new TreeViewExpanderToggleButton(Window, false);
            ApplyExpanderButtonVisuals();
            ExpanderButton.OnCheckStateChanged += OnExpanderButtonCheckStateChanged;
            HeaderPanel.TryAddChild(ExpanderButton, Dock.Left);
            HeaderContainer = new MGBorder(Window);
            HeaderContainer.SetBorderThickness(new(0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            HeaderPanel.TryAddChild(HeaderContainer, Dock.Left);
            ChildrenPanel = new MGStackPanel(Window, Orientation.Vertical);
            // Hidden (not Collapsed): the expander column keeps reserving its width on a leaf, so its header text
            // lines up with a sibling that has children and shows the triangle.
            ExpanderButton.Visibility = Visibility.Hidden;
            UpdateExpanderButtonWidth();
            ChildrenPanel.Visibility = Visibility.Collapsed;
            ChildrenPanel.CanChangeContent = false;
            HeaderPanel.MouseHandler.LMBClickedInside += OnHeaderPanelClick;
            HeaderPanel.MouseHandler.LMBDoubleClickedInside += OnHeaderPanelDoubleClick;
            HeaderPanel.MouseHandler.RMBReleasedInside += OnHeaderPanelRightClick;
            mainPanel.TryAddChild(HeaderPanel);
            mainPanel.TryAddChild(ChildrenPanel);
            SetContent(mainPanel);
        }
    }

    protected internal override void OnThemeChanged(MGTheme PreviousTheme, MGTheme CurrentTheme)
    {
        base.OnThemeChanged(PreviousTheme, CurrentTheme);
        ApplyExpanderButtonVisuals();
        RefreshSelectionVisual();
    }

    private void Items_CollectionChanged(object sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        using (ChildrenPanel.AllowChangingContentTemporarily())
        {
            switch (e.Action)
            {
                case System.Collections.Specialized.NotifyCollectionChangedAction.Add:
                    if (e.NewItems != null)
                    {
                        var index = e.NewStartingIndex;
                        foreach (MGTreeViewItem item in e.NewItems)
                        {
                            ChildrenPanel.TryInsertChild(index++, item);
                            if (OwnerTreeView != null)
                            {
                                OwnerTreeView.RegisterItemRecursive(item);
                            }
                        }
                    }

                    break;
                case System.Collections.Specialized.NotifyCollectionChangedAction.Remove:
                    if (e.OldItems != null)
                    {
                        foreach (MGTreeViewItem item in e.OldItems)
                        {
                            ChildrenPanel.TryRemoveChild(item);
                        }
                    }

                    break;
                case System.Collections.Specialized.NotifyCollectionChangedAction.Reset:
                    ChildrenPanel.TryRemoveAll();
                    break;
            }
        }

        UpdateExpanderVisibility();
        OwnerTreeView?.InvalidateVisibleItems();
    }

    internal void UpdateIndentation()
    {
        var indent = Level * (OwnerTreeView?.IndentSize ?? MGControlTemplateCatalog.DefaultTreeViewIndentSize);
        if (IndentationBorder.PreferredWidth != indent)
        {
            IndentationBorder.PreferredWidth = indent;
        }

        foreach (var child in Items)
        {
            child.Level = Level + 1;
            child.UpdateIndentation();
        }
    }

    /// <summary>
    /// Resizes the expander column to <see cref="MGTreeView.ExpanderButtonSize"/> (falling back to
    /// <see cref="MGControlTemplateCatalog.DefaultTreeViewExpanderButtonSize"/> when there is no owner tree, or when the
    /// owner's value is less than or equal to 0), so a leaf's reserved column is exactly as wide as an expandable sibling's triangle column.
    /// </summary>
    internal void UpdateExpanderButtonWidth()
    {
        var configured = OwnerTreeView?.ExpanderButtonSize;
        var width = configured is > 0 ? configured.Value : MGControlTemplateCatalog.DefaultTreeViewExpanderButtonSize;
        if (ExpanderButton.PreferredWidth != width)
        {
            ExpanderButton.PreferredWidth = width;
        }
    }

    private void UpdateExpanderVisibility()
    {
        if (HasItems)
        {
            ExpanderButton.Visibility = Visibility.Visible;
            SetExpanderButtonState(IsExpanded);
        }
        else
        {
            // Hidden (not Collapsed): the column stays reserved so the header text does not shift when the last child is removed.
            ExpanderButton.Visibility = Visibility.Hidden;
        }
    }

    private void UpdateChildrenVisibility()
    {
        var newVisibility = IsExpanded ? Visibility.Visible : Visibility.Collapsed;
        ChildrenPanel.Visibility = newVisibility;
        OwnerTreeView?.InvalidateVisibleItems();

        LayoutChanged(this, true);
    }

    private void SetExpanderButtonState(bool isExpanded)
    {
        if (ExpanderButton == null)
        {
            return;
        }

        ExpanderButton.OnCheckStateChanged -= OnExpanderButtonCheckStateChanged;
        ExpanderButton.IsChecked = isExpanded;
        ExpanderButton.OnCheckStateChanged += OnExpanderButtonCheckStateChanged;
    }

    private void OnExpanderButtonCheckStateChanged(object sender, EventArgs<bool> e)
    {
        if (e.NewValue)
        {
            Expand();
        }
        else
        {
            Collapse();
        }
    }

    /// <summary>
    /// Expands this item to show its children.
    /// </summary>
    public void Expand()
    {
        IsExpanded = true;
        SetExpanderButtonState(true);
        Expanded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Collapses this item to hide its children.
    /// </summary>
    public void Collapse()
    {
        IsExpanded = false;
        SetExpanderButtonState(false);
        Collapsed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Toggles the expansion state of this item.
    /// </summary>
    public void ToggleExpansion()
    {
        if (IsExpanded)
        {
            Collapse();
        }
        else
        {
            Expand();
        }
    }

    /// <summary>
    /// Expands this item and all of its descendant items recursively.
    /// </summary>
    public void ExpandAll()
    {
        Expand();
        foreach (var child in Items)
        {
            child.ExpandAll();
        }
    }

    /// <summary>
    /// Collapses this item and all of its descendant items recursively.
    /// </summary>
    public void CollapseAll()
    {
        Collapse();
        foreach (var child in Items)
        {
            child.CollapseAll();
        }
    }

    /// <summary>
    /// Determines whether this item is an ancestor of the specified item.
    /// </summary>
    /// <param name="item">The item to check.</param>
    /// <returns>True if this item is an ancestor of the specified item; otherwise, false.</returns>
    public bool IsAncestorOf(MGTreeViewItem item)
    {
        if (item == null)
        {
            return false;
        }

        var current = item.ParentItem;
        while (current != null)
        {
            if (current == this)
            {
                return true;
            }

            current = current.ParentItem;
        }

        return false;
    }

    /// <summary>
    /// Adds a child item to this tree view item.
    /// </summary>
    /// <param name="item">The item to add as a child.</param>
    /// <exception cref="ArgumentNullException">Thrown when item is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when attempting to add this item as its own child or when creating a circular reference.</exception>
    public void AddItem(MGTreeViewItem item) => InsertItem(item?.ParentItem == this ? _Items.Count - 1 : _Items.Count, item);

    /// <summary>
    /// Inserts a child item under this item at <paramref name="index"/>. An item that already has a parent leaves it first, so an index of
    /// this item's own children counts without the moved child.
    /// </summary>
    /// <param name="index">The position among the children, from 0 to the number of children the item is inserted among.</param>
    /// <param name="item">The item to add as a child.</param>
    /// <exception cref="ArgumentNullException">Thrown when item is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the index is outside the children. Nothing is changed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when attempting to add this item as its own child or when creating a circular reference.</exception>
    public void InsertItem(int index, MGTreeViewItem item)
    {
        if (item == null)
        {
            throw new ArgumentNullException(nameof(item));
        }

        if (item == this)
        {
            throw new InvalidOperationException("Cannot add item as its own child");
        }

        if (item.IsAncestorOf(this))
        {
            throw new InvalidOperationException("Cannot create circular reference in tree");
        }

        var childCount = item.ParentItem == this ? _Items.Count - 1 : _Items.Count;
        if (index < 0 || index > childCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (item.ParentItem != null)
        {
            item.ParentItem.RemoveItem(item);
        }

        _Items.Insert(index, item);
        item.ParentItem = this;
        item.Level = Level + 1;
        item._OwnerTreeView = OwnerTreeView;
        item.UpdateIndentation();
        item.UpdateExpanderButtonWidth();
        if (OwnerTreeView != null)
        {
            OwnerTreeView.RegisterItemRecursive(item);
        }
    }

    /// <summary>
    /// Removes a child item from this tree view item.
    /// </summary>
    /// <param name="item">The item to remove.</param>
    public void RemoveItem(MGTreeViewItem item)
    {
        _Items.Remove(item);
        if (item != null)
        {
            item.ParentItem = null;
            item._OwnerTreeView = null;
        }
    }

    /// <summary>
    /// Removes all child items from this tree view item.
    /// </summary>
    public void ClearItems()
    {
        foreach (var item in _Items.ToList())
        {
            RemoveItem(item);
        }
    }

    /// <summary>
    /// Gets all visible descendant items (children and their visible descendants) of this item.
    /// </summary>
    /// <returns>An enumerable of visible descendant items.</returns>
    public IEnumerable<MGTreeViewItem> GetVisibleDescendants()
    {
        if (!IsExpanded)
        {
            yield break;
        }

        foreach (var child in Items)
        {
            yield return child;
            foreach (var descendant in child.GetVisibleDescendants())
            {
                yield return descendant;
            }
        }
    }

    private bool _isExtraSelected;

    /// <summary>
    /// Paints this item like the selected one without being the <see cref="MGTreeView.SelectedItem"/> of its tree, for a host
    /// that holds several objects selected. The tree never changes it: the host sets it and clears it.
    /// </summary>
    public bool IsExtraSelected
    {
        get => _isExtraSelected;
        set
        {
            if (_isExtraSelected != value)
            {
                _isExtraSelected = value;
                RefreshSelectionVisual();
                NotifyPropertyChanged(nameof(IsExtraSelected));
            }
        }
    }

    /// <summary>
    /// Sets the selection state of this item.
    /// </summary>
    /// <param name="selected">True to select this item; false to deselect it.</param>
    internal void SetSelected(bool selected)
    {
        if (IsSelected == selected)
        {
            return;
        }

        IsSelected = selected;
        RefreshSelectionVisual();
    }

    internal void RefreshSelectionVisual()
    {
        if ((IsSelected || IsExtraSelected) && OwnerTreeView != null)
        {
            if (!_HasStoredSelectionVisualState)
            {
                // ADR-0005/S5+S6: the background AND the text foreground of the elements below are no longer
                // saved/restored by hand -- each is written here as a VisualState contribution, and deselection
                // below simply clears that contribution (ClearPilotSource), which restores the store's
                // next-highest winner (the same instance as before selection) with no need to track it manually.
                _HasStoredSelectionVisualState = true;
            }

            // ADR-0005/S5 deviation from the literal brief text (reported): the brief specified passing
            // OwnerTreeView.SelectionBackgroundBrush directly here (uncopied) to both HeaderPanel and HeaderContainer.
            // SetBackground now subscribes to its container's PropertyChanged, so two elements sharing the SAME
            // TreeView-owned instance -- itself long-lived across every item ever selected -- would accumulate one
            // subscriber per (item, slot) forever, rooting every item that was ever selected (the same GC-rooting
            // hazard proven by ClosedWindow_IsNotRootedByDesktopResourcesThemeSubscription for Theme.Window.CloseButtonBackground).
            // Copying here, like the expander branch below already does, avoids it without changing the visible behavior.
            HeaderPanel.SetBackground(OwnerTreeView.SelectionBackgroundBrush?.Copy(), UIValueResolutionSource.VisualState(UIInvalidationKind.Draw));
            HeaderContainer.SetBackground(OwnerTreeView.SelectionBackgroundBrush?.Copy(), UIValueResolutionSource.VisualState(UIInvalidationKind.Draw));
            if (ExpanderButton != null)
            {
                var expanderSelectionBackground = OwnerTreeView.SelectionBackgroundBrush?.Copy();
                expanderSelectionBackground?.SetAll(expanderSelectionBackground.NormalValue);
                ExpanderButton.SetBackground(expanderSelectionBackground, UIValueResolutionSource.VisualState(UIInvalidationKind.Draw));
            }

            HeaderContainer.SetDefaultTextForeground(new VisualStateSetting<Color?>(OwnerTreeView.SelectionForeground), UIValueResolutionSource.VisualState(UIInvalidationKind.Draw));
        }
        else if (_HasStoredSelectionVisualState)
        {
            HeaderPanel.ClearPilotSource(UIPilotProperty.Background, UIValueSlot.Whole, UIValueSourceKind.VisualState);
            HeaderContainer.ClearPilotSource(UIPilotProperty.Background, UIValueSlot.Whole, UIValueSourceKind.VisualState);
            if (ExpanderButton != null)
            {
                ExpanderButton.ClearPilotSource(UIPilotProperty.Background, UIValueSlot.Whole, UIValueSourceKind.VisualState);
            }

            HeaderContainer.ClearPilotSource(UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole, UIValueSourceKind.VisualState);

            _HasStoredSelectionVisualState = false;
        }
    }

    /// <summary>
    /// Handles the click event on the header panel.
    /// </summary>
    private void OnHeaderPanelClick(object sender, Shared.Input.Mouse.BaseMouseClickedEventArgs e)
    {
        var layoutPos = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        var clickedExpander = ExpanderButton != null && ExpanderButton.Visibility == Visibility.Visible && ExpanderButton.LayoutBounds.ContainsInclusive(layoutPos);
        TrackHeaderBodySequence(e, clickedExpander);
        if (clickedExpander)
        {
            return;
        }

        OwnerTreeView?.NotifyItemSelected(this);
        // Transfer keyboard focus to the parent TreeView on click
        OwnerTreeView?.Focus();
        if (ShouldToggleExpansionOnHeaderClick(HasItems, e.ClickCount))
        {
            ToggleExpansion();
        }
    }

    private void OnHeaderPanelDoubleClick(object sender, Shared.Input.Mouse.BaseMouseClickedEventArgs e)
    {
        var layoutPos = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        var clickedExpander = ExpanderButton != null && ExpanderButton.Visibility == Visibility.Visible && ExpanderButton.LayoutBounds.ContainsInclusive(layoutPos);
        if (clickedExpander)
        {
            return;
        }

        OwnerTreeView?.NotifyItemSelected(this);
        OwnerTreeView?.Focus();
        var sequenceStartedOnHeaderBody = e.Sequence != null && _LastHeaderBodySequenceId == e.Sequence.Id;
        if (ShouldRaiseItemDoubleClicked(HasItems, e.ClickCount, sequenceStartedOnHeaderBody, clickedExpander))
        {
            OwnerTreeView?.RaiseItemDoubleClicked(this);
        }
    }

    private void TrackHeaderBodySequence(Shared.Input.Mouse.BaseMouseClickedEventArgs e, bool clickedExpander)
    {
        if (e.ClickCount != 1 || e.Sequence == null)
        {
            return;
        }

        if (!clickedExpander)
        {
            _LastHeaderBodySequenceId = e.Sequence.Id;
        }
    }

    /// <summary>
    /// Handles the right-click event on the header panel.
    /// </summary>
    private void OnHeaderPanelRightClick(object sender, Shared.Input.Mouse.BaseMouseReleasedEventArgs e)
    {
        OwnerTreeView?.RaiseItemRightClicked(this);
    }

    protected override void UpdateContents(ElementUpdateArgs UA)
    {
        // A TreeView selection is local to the clicked item. Descendants should not inherit the
        // generic Selected visual state from their selected ancestors, otherwise expanding a selected
        // branch can repaint the entire subtree with unintended selected-state visuals.
        base.UpdateContents(UA with { IsSelected = false });
    }

    /// <summary>
    /// Draws the tree view item, including the expander arrow if the item has children.
    /// </summary>
    public override void Draw(ElementDrawArgs DA)
    {
        base.Draw(DA);
        if (!HasItems)
        {
            return;
        }

        var expanderBounds = ExpanderButton.LayoutBounds;
        var center = expanderBounds.Center;
        var size = 5;
        var arrowBounds = !IsExpanded
            ? new Rectangle(center.X - size / 2, center.Y - size, size, size * 2)
            : new Rectangle(center.X - size, center.Y - size / 2, size * 2, size);

        var arrowColor = OwnerTreeView?.GetTheme()?.TreeViewExpanderArrowColor ?? Color.Black;
        arrowColor *= DA.Opacity;
        UISymbolDrawing.DrawFilledTriangleArrow(DA.DT, DA.Offset.ToVector2(), arrowBounds,
            !IsExpanded ? UITriangleArrowDirection.Right : UITriangleArrowDirection.Down, arrowColor);
    }
}