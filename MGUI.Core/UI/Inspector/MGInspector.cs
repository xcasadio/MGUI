using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Styling;
using MGUI.Shared.Helpers;
using MonoGame.Extended;

namespace MGUI.Core.UI.Inspector;

/// <summary>An inspector in the manner of the Unreal Details panel and the Unity Inspector (ADR-0042): collapsible categories and groups,
/// indented properties, one label column shared by every row with a draggable splitter, a value editor per property and a reset column.
/// <para/>The content is an <see cref="InspectorTree"/>; the host builds a new tree for each selection and calls <see cref="RefreshValues"/>
/// when values may have changed. Rows are created when they first become visible and kept until the tree changes; rows outside the
/// viewport are neither updated, drawn nor hit-tested.</summary>
public class MGInspector : MGSingleContentHost
{
    public const int DefaultLabelColumnWidth = 160;

    private readonly InspectorRowsPanel _RowsPanel;
    private readonly List<InspectorNode> _VisibleNodes = new();
    private readonly List<InspectorRow> _VisibleRows = new();
    private readonly Dictionary<InspectorNode, InspectorRow> _Rows = new();

    private readonly Dictionary<InspectorValueEditorFactory, Stack<IInspectorValueEditor>> _EditorPool = new();
    private readonly Dictionary<IInspectorValueEditor, InspectorValueEditorFactory> _EditorFactories = new();

    private InspectorTree _Tree = InspectorTree.Empty;
    private bool _IsReplacingRows;
    private (string NodeId, IInspectorValueEditor Editor)? _ReservedFocusedEditor;
    private string _SearchText = string.Empty;
    private InspectorEditorRegistry _EditorRegistry = InspectorEditorRegistry.CreateDefault();
    private IInspectorExpansionStore _ExpansionStore = new InMemoryInspectorExpansionStore();
    private int _LabelColumnWidth = DefaultLabelColumnWidth;
    private int _EffectiveLabelColumnWidth = DefaultLabelColumnWidth;
    private float _MinimumLabelColumnFraction = 0.2f;
    private float _MaximumLabelColumnFraction = 0.8f;
    private int _IndentWidth = 12;
    private InspectorSplitterHandle _DraggedSplitter;
    private bool _AreColumnsOutdated;

    public MGScrollViewer ScrollViewer { get; }

    /// <summary>The search field above the rows, hidden unless <see cref="IsSearchBoxVisible"/>.</summary>
    public MGTextBox SearchBox { get; }

    public MGInspector(MGWindow window)
        : base(window, MGElementType.Custom)
    {
        using (BeginInitializing())
        {
            ScrollViewer = new MGScrollViewer(window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };

            _RowsPanel = new InspectorRowsPanel(this, window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                CanChangeContent = false,
            };

            using (ScrollViewer.AllowChangingContentTemporarily())
            {
                ScrollViewer.SetContent(_RowsPanel);
            }

            SearchBox = new MGTextBox(window, 256)
            {
                AcceptsReturn = false,
                AcceptsTab = false,
                MinLines = 1,
                MaxLines = 1,
                WrapText = false,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                PlaceholderText = "Search",
                Visibility = Visibility.Collapsed,
            };
            SearchBox.SetMargin(new Thickness(0, 0, 0, 4), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            SearchBox.TextChanged += (_, e) => SearchText = e.NewValue;

            var layout = new MGDockPanel(window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            layout.TryAddChild(SearchBox, Dock.Top);
            layout.TryAddChild(ScrollViewer, Dock.Top);
            layout.CanChangeContent = false;

            using (AllowChangingContentTemporarily())
            {
                SetContent(layout);
            }

            CanChangeContent = false;
            OnLayoutBoundsChanged += (_, e) =>
            {
                // Raised inside the layout pass, where a row that changes shape would not be laid out again: the ancestors mark
                // themselves valid when the pass returns. The rows are applied at the next update.
                if (e.NewValue.Width != e.PreviousValue.Width)
                {
                    _AreColumnsOutdated = true;
                }
            };
        }
    }

    /// <summary>Which editor each property gets. Filled with the defaults; the host registers its own editors before setting <see cref="Tree"/>.
    /// Setting another registry rebuilds the rows.</summary>
    public InspectorEditorRegistry EditorRegistry
    {
        get => _EditorRegistry;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_EditorRegistry, value))
            {
                return;
            }

            if (_IsReplacingRows)
            {
                throw new InvalidOperationException($"{nameof(EditorRegistry)} cannot change while the inspector replaces its rows.");
            }

            ReplaceRows(() =>
            {
                _EditorPool.Clear();
                _EditorFactories.Clear();
                _EditorRegistry = value;
            });
        }
    }

    /// <summary>Shows the search field above the rows. Hidden by default.</summary>
    public bool IsSearchBoxVisible
    {
        get => SearchBox.Visibility == Visibility.Visible;
        set => SearchBox.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Filters the rows: the nodes whose display name contains this text (case ignored), with their ancestors and, for a
    /// category or group, its content. The expansion state is ignored while the text is not empty and kept for when it is cleared.
    /// Typing in <see cref="SearchBox"/> sets it; setting it does not change the search field.</summary>
    public string SearchText
    {
        get => _SearchText;
        set
        {
            value ??= string.Empty;
            if (string.Equals(_SearchText, value, StringComparison.Ordinal))
            {
                return;
            }

            _SearchText = value;
            RebuildVisibleRows();
        }
    }

    /// <summary>True while <see cref="SearchText"/> filters the rows.</summary>
    public bool IsFiltering => _SearchText.Length > 0;

    /// <summary>The nodes shown. Setting a new tree drops the rows of the previous one; the expansion store is kept.</summary>
    public InspectorTree Tree
    {
        get => _Tree;
        set
        {
            value ??= InspectorTree.Empty;
            if (ReferenceEquals(_Tree, value))
            {
                return;
            }

            if (_IsReplacingRows)
            {
                // Set by the host while the pending edits of the previous tree are committed: the tree being set supersedes it.
                return;
            }

            ReplaceRows(() => _Tree = value);
            NotifyPropertyChanged(nameof(Tree));
        }
    }

    /// <summary>Where the expanded state of the nodes is read and written. Never null; defaults to an in-memory store.</summary>
    public IInspectorExpansionStore ExpansionStore
    {
        get => _ExpansionStore;
        set
        {
            value ??= new InMemoryInspectorExpansionStore();
            if (!ReferenceEquals(_ExpansionStore, value))
            {
                _ExpansionStore = value;
                RebuildVisibleRows();
                NotifyPropertyChanged(nameof(ExpansionStore));
            }
        }
    }

    /// <summary>The requested width of the label column, in pixels, before clamping (see <see cref="EffectiveLabelColumnWidth"/>).</summary>
    public int LabelColumnWidth
    {
        get => _LabelColumnWidth;
        set
        {
            value = Math.Max(0, value);
            if (_LabelColumnWidth != value)
            {
                _LabelColumnWidth = value;
                NotifyPropertyChanged(nameof(LabelColumnWidth));
                LabelColumnWidthChanged?.Invoke(this, EventArgs.Empty);
                UpdateEffectiveLabelColumnWidth();
            }
        }
    }

    /// <summary>Raised when <see cref="LabelColumnWidth"/> changes, for instance when the user drags the splitter, so the host can save it.</summary>
    public event EventHandler LabelColumnWidthChanged;

    /// <summary>Lower bound of the label column, as a fraction of the inspector width.</summary>
    public float MinimumLabelColumnFraction
    {
        get => _MinimumLabelColumnFraction;
        set
        {
            value = Math.Clamp(value, 0f, 1f);
            if (_MinimumLabelColumnFraction != value)
            {
                _MinimumLabelColumnFraction = value;
                UpdateEffectiveLabelColumnWidth();
            }
        }
    }

    /// <summary>Upper bound of the label column, as a fraction of the inspector width.</summary>
    public float MaximumLabelColumnFraction
    {
        get => _MaximumLabelColumnFraction;
        set
        {
            value = Math.Clamp(value, 0f, 1f);
            if (_MaximumLabelColumnFraction != value)
            {
                _MaximumLabelColumnFraction = value;
                UpdateEffectiveLabelColumnWidth();
            }
        }
    }

    /// <summary>The width of the label column actually used: <see cref="LabelColumnWidth"/> clamped between the two fractions of the
    /// inspector width (unclamped while the inspector has no width yet).</summary>
    public int EffectiveLabelColumnWidth => _EffectiveLabelColumnWidth;

    /// <summary>Horizontal offset per depth level, in pixels.</summary>
    public int IndentWidth
    {
        get => _IndentWidth;
        set
        {
            value = Math.Max(0, value);
            if (_IndentWidth != value)
            {
                _IndentWidth = value;
                ApplyColumnsToRows();
            }
        }
    }

    internal const int ArrowSlotWidth = 14;
    internal const int SplitterWidth = 6;
    internal const int ResetColumnWidth = 20;

    /// <summary>The nodes currently listed (ancestors expanded), in display order.</summary>
    public IReadOnlyList<InspectorNode> VisibleNodes => _VisibleNodes;

    public bool IsExpanded(InspectorNode node) => InspectorTree.IsExpanded(node, _ExpansionStore);

    /// <summary>Expands or collapses <paramref name="node"/> and stores the state.</summary>
    public void SetExpanded(InspectorNode node, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!node.IsExpandable || IsExpanded(node) == isExpanded)
        {
            return;
        }

        _ExpansionStore.SetIsExpanded(node.Id, isExpanded);
        RebuildVisibleRows();
    }

    /// <summary>Commits the text the user is typing in a row, if any, as Enter would. A host calls it before it changes or reloads the
    /// object the tree reads, so the text goes to the object it was typed for. Does nothing while the rows are being replaced.</summary>
    public void CommitPendingEdit()
    {
        if (_IsReplacingRows)
        {
            return;
        }

        // A commit may make the host replace the rows; the new rows have nothing pending.
        for (var index = 0; index < _VisibleRows.Count; index++)
        {
            _VisibleRows[index].Editor?.CommitPendingEdit();
        }
    }

    /// <summary>Reads the values of the rows inside the viewport and updates those that changed: enabled state, reset button, editor.
    /// Allocates nothing when no value changed (provided the editors and the properties do not).</summary>
    public void RefreshValues()
    {
        var viewport = ScrollViewer.ContentViewport;
        for (var index = 0; index < _VisibleRows.Count; index++)
        {
            var row = _VisibleRows[index];
            if (IsInViewport(row.Root, viewport))
            {
                row.Refresh(false);
            }
        }
    }

    internal bool TryGetRow(InspectorNode node, out InspectorRow row) => _Rows.TryGetValue(node, out row);

    internal IReadOnlyList<InspectorRow> VisibleRows => _VisibleRows;

    /// <summary>An editor for <paramref name="node"/>: one released earlier by a row with the same factory, else a new one.
    /// Editors are reused from one tree to the next, so selecting another object of the same type creates no editor.</summary>
    internal IInspectorValueEditor CreateValueEditor(InspectorNode node)
    {
        var factory = _EditorRegistry.Resolve(node.Property);
        if (_ReservedFocusedEditor is { } reservation
            && node.Id == reservation.NodeId
            && _EditorFactories.TryGetValue(reservation.Editor, out var reservedFactory) && reservedFactory == factory)
        {
            _ReservedFocusedEditor = null;
            return reservation.Editor;
        }

        if (_EditorPool.TryGetValue(factory, out var pool) && pool.Count > 0)
        {
            return pool.Pop();
        }

        var editor = factory(SelfOrParentWindow) ?? throw new InvalidOperationException($"The editor factory for {node.Property.ValueType?.Name} returned null.");
        _EditorFactories[editor] = factory;
        return editor;
    }

    internal void ReleaseValueEditor(IInspectorValueEditor editor)
    {
        editor.Unbind();
        if (!ReferenceEquals(editor, _ReservedFocusedEditor?.Editor))
        {
            ReturnValueEditorToPool(editor);
        }
    }

    private void ReturnValueEditorToPool(IInspectorValueEditor editor)
    {
        if (_EditorFactories.TryGetValue(editor, out var factory))
        {
            if (!_EditorPool.TryGetValue(factory, out var pool))
            {
                pool = new Stack<IInspectorValueEditor>();
                _EditorPool.Add(factory, pool);
            }

            pool.Push(editor);
        }
    }

    /// <summary>Forgets the pooled editors whose type belongs to an unloadable assembly, or is generic over a type of one: the new rows did not
    /// reuse them, and keeping them would keep a plugin loaded for as long as the inspector lives. The desktop lets go of them too: their popup is
    /// closed and the keyboard focus they hold is cleared. The editors that stay in the pool keep the focus.</summary>
    private void DropUnloadableEditorsFromPool()
    {
        List<IInspectorValueEditor> dropped = null;
        foreach (var (factory, pool) in _EditorPool)
        {
            if (pool.Count > 0 && pool.Peek().GetType().IsCollectible)
            {
                foreach (var editor in pool)
                {
                    _EditorFactories.Remove(editor);
                }

                (dropped ??= new()).AddRange(pool);
                _EditorPool.Remove(factory);
            }
        }

        // After the loop: closing a popup or clearing the focus calls handlers of the host.
        for (var index = 0; index < dropped?.Count; index++)
        {
            (dropped[index] as IInspectorPopupOwner)?.ClosePopup();
            GetDesktop().ForgetKeyboardFocusWithin(dropped[index].Element);
        }
    }

    /// <summary>Number of editors kept for reuse. For tests.</summary>
    internal int PooledEditorCount
    {
        get
        {
            var count = 0;
            foreach (var pool in _EditorPool.Values)
            {
                count += pool.Count;
            }

            return count;
        }
    }

    /// <summary>Whether the arrow of <paramref name="node"/> shows it expanded: always while filtering.</summary>
    internal bool IsShownExpanded(InspectorNode node) => IsFiltering || IsExpanded(node);

    internal void ToggleExpanded(InspectorNode node)
    {
        // While filtering every match is shown: a click would change the stored state without visible effect.
        if (!IsFiltering)
        {
            SetExpanded(node, !IsExpanded(node));
        }
    }

    internal void DragLabelColumnTo(int width) => LabelColumnWidth = width;

    /// <summary>While a splitter is dragged no row changes shape, so the splitter stays under the mouse; the shapes are applied at
    /// the release (ADR-0074).</summary>
    internal void SetDraggedSplitter(InspectorSplitterHandle splitter) => _DraggedSplitter = splitter;

    internal void EndSplitterDrag()
    {
        ForgetDraggedSplitter();
        ApplyColumnsToRows();
    }

    private void ForgetDraggedSplitter()
    {
        _DraggedSplitter?.EndDrag();
        _DraggedSplitter = null;
    }

    private void RebuildVisibleRows()
    {
        if (IsFiltering)
        {
            _Tree.CollectMatching(_VisibleNodes, _SearchText);
        }
        else
        {
            _Tree.CollectVisible(_VisibleNodes, _ExpansionStore);
        }

        _VisibleRows.Clear();
        // A splitter that leaves with its row never reports the end of its drag.
        ForgetDraggedSplitter();

        using (_RowsPanel.AllowChangingContentTemporarily())
        {
            _RowsPanel.TryRemoveAll();
            for (var index = 0; index < _VisibleNodes.Count; index++)
            {
                var node = _VisibleNodes[index];
                if (!_Rows.TryGetValue(node, out var row))
                {
                    row = new InspectorRow(this, node);
                    try
                    {
                        row.ApplyTheme(GetTheme().PropertyGrid);
                        row.ApplyColumns(true);
                        row.Refresh(true);
                    }
                    catch
                    {
                        // A getter of the host threw: no row list knows this row yet, so nothing else would release its editor.
                        if (row.Editor != null)
                        {
                            // It may be the reserved editor: in the pool, it must not carry the focus to another property.
                            GetDesktop().ForgetKeyboardFocusWithin(row.Editor.Element);
                        }

                        row.Release();
                        throw;
                    }

                    _Rows.Add(node, row);
                }

                row.SyncExpandedState();
                _VisibleRows.Add(row);
                _RowsPanel.TryAddChild(row.Root);
            }
        }
    }

    /// <summary>Commits what the user is typing (it may call the host), then drops the rows, applies <paramref name="change"/> and builds the
    /// new rows. A tree set by the host meanwhile is ignored; nothing else calls the host while the rows are released.</summary>
    private void ReplaceRows(Action change)
    {
        _IsReplacingRows = true;
        var desktop = GetDesktop();
        MGElement reservedFocus = null;
        try
        {
            for (var index = 0; index < _VisibleRows.Count; index++)
            {
                _VisibleRows[index].Editor?.CommitPendingEdit();
            }

            if (desktop.IsFocusedInspectorPropertyFieldIdle)
            {
                var focused = desktop.FocusedKeyboardHandler;
                var row = FindFocusedPropertyRow(focused);
                if (row != null)
                {
                    // A pooled editor must not carry live keyboard focus to a different property.
                    reservedFocus = focused;
                    _ReservedFocusedEditor = (row.Node.Id, row.Editor);
                }
            }

            ReleaseRows();
            _RowsPanel.ForgetVisibleChildren();
            change();
            RebuildVisibleRows();
        }
        finally
        {
            if (_ReservedFocusedEditor is { } unmatched)
            {
                _ReservedFocusedEditor = null;
                if (ReferenceEquals(desktop.FocusedKeyboardHandler, reservedFocus))
                {
                    desktop.ClearFocusedKeyboardHandler();
                }

                ReturnValueEditorToPool(unmatched.Editor);
            }

            DropUnloadableEditorsFromPool();
            _IsReplacingRows = false;
        }
    }

    private InspectorRow FindFocusedPropertyRow(MGElement focused)
    {
        for (var element = focused; element != null && !ReferenceEquals(element, this); element = element.Parent)
        {
            foreach (var row in _VisibleRows)
            {
                if (ReferenceEquals(row.Editor?.Element, element))
                {
                    return row;
                }
            }
        }

        return null;
    }

    private void ReleaseRows()
    {
        foreach (var row in _Rows.Values)
        {
            row.Release();
        }

        _Rows.Clear();
        _VisibleRows.Clear();
    }

    /// <summary>The column width between the two fractions of the inspector width; unchanged while the inspector has no width.</summary>
    private int ClampLabelColumnWidth(int width)
    {
        var inspectorWidth = LayoutBounds.Width;
        if (inspectorWidth <= 0)
        {
            return width;
        }

        var minimum = (int)(inspectorWidth * _MinimumLabelColumnFraction);
        var maximum = Math.Max(minimum, (int)(inspectorWidth * _MaximumLabelColumnFraction));
        return Math.Clamp(width, minimum, maximum);
    }

    /// <summary>Sets the column to the longest name of the rows that keep their name beside the value: every expanded and filtered
    /// row, scrolled into view or not. Does nothing when no row has such a name (ADR-0075).</summary>
    internal void FitLabelColumnToNames()
    {
        var longest = 0;
        for (var index = 0; index < _VisibleRows.Count; index++)
        {
            var row = _VisibleRows[index];
            //  A row that needs two levels even at the column of its own name shows that name above the value.
            if (row.TryGetNameColumnWidth(out var width) && width > longest && !row.NeedsTwoLevels(ClampLabelColumnWidth(width)))
            {
                longest = width;
            }
        }

        if (longest > 0)
        {
            LabelColumnWidth = longest;
        }
    }

    /// <summary>True when the width changed and the rows were applied.</summary>
    private bool UpdateEffectiveLabelColumnWidth()
    {
        var effective = ClampLabelColumnWidth(_LabelColumnWidth);
        if (effective == _EffectiveLabelColumnWidth)
        {
            return false;
        }

        _EffectiveLabelColumnWidth = effective;
        ApplyColumnsToRows();
        return true;
    }

    private void ApplyColumnsToRows()
    {
        foreach (var row in _Rows.Values)
        {
            row.ApplyColumns(_DraggedSplitter == null);
        }
    }

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        //  A row scrolled out of the view is not updated: its splitter never sees the release.
        if (_DraggedSplitter != null && GetDesktop().InputTracker.Mouse.CurrentState.LeftButton != ButtonState.Pressed)
        {
            EndSplitterDrag();
        }

        if (_AreColumnsOutdated)
        {
            _AreColumnsOutdated = false;
            if (!UpdateEffectiveLabelColumnWidth())
            {
                ApplyColumnsToRows();
            }
        }
    }

    protected internal override UIInvalidationKind GetThemeInvalidation(MGTheme previousTheme, MGTheme currentTheme)
        => UIInvalidationKind.Draw | UIThemeValueInvalidation.LayoutAffecting;

    protected internal override void OnThemeChanged(MGTheme previousTheme, MGTheme currentTheme)
    {
        base.OnThemeChanged(previousTheme, currentTheme);
        var settings = (currentTheme ?? GetTheme()).PropertyGrid;
        foreach (var row in _Rows.Values)
        {
            row.ApplyTheme(settings);
        }

        // The borders and the font of the theme change the room an editor has and needs. The rows get the new font after this call.
        _AreColumnsOutdated = true;
    }

    internal bool IsInViewport(MGElement element, Rectangle viewport)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0)
        {
            return true;
        }

        var bounds = GetViewportBounds(element);
        return bounds.Width > 0 && bounds.Height > 0 && bounds.Intersects(viewport);
    }

    private static Rectangle GetViewportBounds(MGElement element)
    {
        var parent = element.Parent;
        return parent == null
            ? element.ActualLayoutBounds
            : parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds);
    }

    /// <summary>The rows panel: like <see cref="MGStackPanel"/>, but children outside the viewport are skipped by the update and the visual tree
    /// (hence drawing and hit-testing), as in <see cref="MGPropertyGrid"/>.</summary>
    private sealed class InspectorRowsPanel : MGStackPanel
    {
        private readonly MGInspector _Owner;
        private List<MGElement> _VisibleChildren = new();

        public InspectorRowsPanel(MGInspector owner, MGWindow window)
            : base(window, Orientation.Vertical)
        {
            _Owner = owner;
        }

        /// <summary>Lets go of the rows of the previous tree, which the list would keep for as long as the viewport stays empty. A new list: an update
        /// that replaces the tree may still be enumerating the old one.</summary>
        public void ForgetVisibleChildren() => _VisibleChildren = new();

        internal override IReadOnlyList<MGElement> GetNavigationChildren() => base.GetVisualTreeChildren(true, true);

        public override IReadOnlyList<MGElement> GetVisualTreeChildren(bool IncludeInactive, bool IncludeActive)
        {
            var viewport = _Owner.ScrollViewer.ContentViewport;
            if (!IncludeActive || viewport.Width <= 0 || viewport.Height <= 0)
            {
                return base.GetVisualTreeChildren(IncludeInactive, IncludeActive);
            }

            _VisibleChildren.Clear();
            for (var index = 0; index < Children.Count; index++)
            {
                var child = Children[index];
                if (_Owner.IsInViewport(child, viewport))
                {
                    _VisibleChildren.Add(child);
                }
            }

            return _VisibleChildren;
        }

        protected override void UpdateContents(ElementUpdateArgs UA)
        {
            var viewport = _Owner.ScrollViewer.ContentViewport;
            if (viewport.Width <= 0 || viewport.Height <= 0)
            {
                base.UpdateContents(UA);
                return;
            }

            var children = GetVisualTreeChildren(false, true);
            for (var index = children.Count - 1; index >= 0; index--)
            {
                children[index].Update(UA);
            }
        }
    }
}
