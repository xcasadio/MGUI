using Microsoft.Xna.Framework;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Styling;
using MGUI.Shared.Helpers;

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
    private InspectorEditorRegistry _EditorRegistry = InspectorEditorRegistry.CreateDefault();
    private IInspectorExpansionStore _ExpansionStore = new InMemoryInspectorExpansionStore();
    private int _LabelColumnWidth = DefaultLabelColumnWidth;
    private int _EffectiveLabelColumnWidth = DefaultLabelColumnWidth;
    private float _MinimumLabelColumnFraction = 0.2f;
    private float _MaximumLabelColumnFraction = 0.8f;
    private int _IndentWidth = 12;

    public MGScrollViewer ScrollViewer { get; }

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

            using (AllowChangingContentTemporarily())
            {
                SetContent(ScrollViewer);
            }

            CanChangeContent = false;
            OnLayoutBoundsChanged += (_, _) => UpdateEffectiveLabelColumnWidth();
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

            ReleaseRows();
            _EditorPool.Clear();
            _EditorFactories.Clear();
            _EditorRegistry = value;
            RebuildVisibleRows();
        }
    }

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

            ReleaseRows();
            _Tree = value;
            RebuildVisibleRows();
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
                ApplyLabelColumnWidthToRows();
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

    /// <summary>An editor for <paramref name="property"/>: one released earlier by a row with the same factory, else a new one.
    /// Editors are reused from one tree to the next, so selecting another object of the same type creates no editor.</summary>
    internal IInspectorValueEditor CreateValueEditor(IInspectorProperty property)
    {
        var factory = _EditorRegistry.Resolve(property);
        if (_EditorPool.TryGetValue(factory, out var pool) && pool.Count > 0)
        {
            return pool.Pop();
        }

        var editor = factory(SelfOrParentWindow) ?? throw new InvalidOperationException($"The editor factory for {property.ValueType?.Name} returned null.");
        _EditorFactories[editor] = factory;
        return editor;
    }

    internal void ReleaseValueEditor(IInspectorValueEditor editor)
    {
        editor.Unbind();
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

    internal void ToggleExpanded(InspectorNode node) => SetExpanded(node, !IsExpanded(node));

    internal void DragLabelColumnTo(int width) => LabelColumnWidth = width;

    private void RebuildVisibleRows()
    {
        _Tree.CollectVisible(_VisibleNodes, _ExpansionStore);
        _VisibleRows.Clear();

        using (_RowsPanel.AllowChangingContentTemporarily())
        {
            _RowsPanel.TryRemoveAll();
            for (var index = 0; index < _VisibleNodes.Count; index++)
            {
                var node = _VisibleNodes[index];
                if (!_Rows.TryGetValue(node, out var row))
                {
                    row = new InspectorRow(this, node);
                    row.ApplyTheme(GetTheme().PropertyGrid);
                    row.ApplyLabelColumnWidth(_EffectiveLabelColumnWidth, _IndentWidth);
                    row.Refresh(true);
                    _Rows.Add(node, row);
                }

                row.SyncExpandedState();
                _VisibleRows.Add(row);
                _RowsPanel.TryAddChild(row.Root);
            }
        }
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

    private void UpdateEffectiveLabelColumnWidth()
    {
        var width = LayoutBounds.Width;
        var effective = _LabelColumnWidth;
        if (width > 0)
        {
            var minimum = (int)(width * _MinimumLabelColumnFraction);
            var maximum = Math.Max(minimum, (int)(width * _MaximumLabelColumnFraction));
            effective = Math.Clamp(effective, minimum, maximum);
        }

        if (effective != _EffectiveLabelColumnWidth)
        {
            _EffectiveLabelColumnWidth = effective;
            ApplyLabelColumnWidthToRows();
        }
    }

    private void ApplyLabelColumnWidthToRows()
    {
        foreach (var row in _Rows.Values)
        {
            row.ApplyLabelColumnWidth(_EffectiveLabelColumnWidth, _IndentWidth);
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
        private readonly List<MGElement> _VisibleChildren = new();

        public InspectorRowsPanel(MGInspector owner, MGWindow window)
            : base(window, Orientation.Vertical)
        {
            _Owner = owner;
        }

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
