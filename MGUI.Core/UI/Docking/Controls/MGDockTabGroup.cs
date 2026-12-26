using System.Collections.Specialized;
using System.ComponentModel;
using MGUI.Core.UI.Brushes.FillBrushes;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Core.UI.Styling;

namespace MGUI.Core.UI.Docking.Controls;

/// <summary>
/// Container that displays a horizontal strip of tabs and the content of the active panel.
/// Bound to a DockTabGroupNode model.
/// </summary>
public class MGDockTabGroup : MGContentHost
{
    public const string AccentPartName = "PART_Accent";
    public const string DropdownIconPartName = "PART_DropdownIcon";
    public const string WindowStateIconPartName = "PART_WindowStateIcon";
    public const string HeadersPanelPartName = "PART_HeadersPanel";

    private DockTabGroupNode _groupNode;
    /// <summary>
    /// The tab group node model this control is bound to.
    /// </summary>
    public DockTabGroupNode GroupNode
    {
        get => _groupNode;
        set
        {
            if (_groupNode != value)
            {
                // Unsubscribe from old node
                if (_groupNode != null)
                {
                    _groupNode.Panels.CollectionChanged -= OnPanelsCollectionChanged;
                    _groupNode.PropertyChanged -= OnGroupNodePropertyChanged;
                }

                _groupNode = value;

                // Subscribe to new node
                if (_groupNode != null)
                {
                    _groupNode.Panels.CollectionChanged += OnPanelsCollectionChanged;
                    _groupNode.PropertyChanged += OnGroupNodePropertyChanged;
                }

                RebuildTabHeaders();
                UpdateActiveContent();
                NotifyPropertyChanged(nameof(GroupNode));
            }
        }
    }

    private MGStackPanel _tabHeadersPanel;
    private MGElement _activeContentContainer;
    private readonly Dictionary<string, MGDockTabItem> _tabItems = new Dictionary<string, MGDockTabItem>();

    // ── Overflow / scroll state ────────────────────────────────────────
    private int _tabScrollIndex = 0;
    private bool _isOverflowing = false;
    private int _visibleTabCount = 0;

    // Compact strip buttons created in the constructor
    private MGBorder _dropdownBtn;   // "..." overflow menu — visible only when tabs are hidden
    private MGBorder _maximizeBtn;   // maximize / restore toggle — always visible
    private MGRectangle _accentElement;
    private MGComponent<MGRectangle> _accentComponent;
    private MGEllipsisIcon _dropdownIconElement;
    private MGComponent<MGEllipsisIcon> _dropdownIconComponent;
    private MGWindowStateIcon _windowStateIconElement;
    private MGComponent<MGWindowStateIcon> _windowStateIconComponent;

    private const int DropdownBtnWidth = 24;
    private const int MaximizeBtnWidth = 24;

    private bool _isMaximized;
    /// <summary>
    /// When true the tab group is currently filling the whole docking host.
    /// The header shows a restore icon (⊡) instead of maximize (□).
    /// </summary>
    public bool IsMaximized
    {
        get => _isMaximized;
        set
        {
            if (_isMaximized != value)
            {
                _isMaximized = value;
                UpdateMaximizeButtonLabel();
                NotifyPropertyChanged(nameof(IsMaximized));
            }
        }
    }

    /// <summary>Fired when the user clicks the maximize button while the group is in normal state.</summary>
    public event EventHandler<DockTabGroupNode> MaximizeRequested;

    /// <summary>Fired when the user clicks the restore button while the group is maximized.</summary>
    public event EventHandler<DockTabGroupNode> RestoreRequested;

    private bool _isActiveGroup;
    /// <summary>
    /// Tracks whether this group contains the currently active (last-focused) panel.
    /// Set by <see cref="MGDockHost"/> whenever <see cref="MGDockHost.ActiveDockable"/> changes.
    /// </summary>
    public bool IsActiveGroup
    {
        get => _isActiveGroup;
        set
        {
            if (_isActiveGroup != value)
            {
                _isActiveGroup = value;
                NotifyPropertyChanged(nameof(IsActiveGroup));
            }
        }
    }

    private Color _iconColor;
    /// <summary>
    /// Color of the overflow and window-state icons of the header strip.<para/>
    /// Default value: <see cref="MGThemeDockingSettings.TabGroupIconColor"/>
    /// </summary>
    public Color IconColor
    {
        get => _iconColor;
        set
        {
            if (_iconColor != value)
            {
                _iconColor = value;
                SyncHeaderVisuals();
                NotifyPropertyChanged(nameof(IconColor));
            }
        }
    }

    private Color _compactButtonHoverColor;
    /// <summary>
    /// Hover overlay of the overflow and maximize/restore buttons of the header strip.<para/>
    /// Default value: <see cref="MGThemeDockingSettings.TabGroupButtonHoverColor"/>
    /// </summary>
    public Color CompactButtonHoverColor
    {
        get => _compactButtonHoverColor;
        set
        {
            if (_compactButtonHoverColor != value)
            {
                _compactButtonHoverColor = value;
                ApplyCompactButtonHoverColor(_dropdownBtn);
                ApplyCompactButtonHoverColor(_maximizeBtn);
                NotifyPropertyChanged(nameof(CompactButtonHoverColor));
            }
        }
    }

    private void ApplyCompactButtonHoverColor(MGBorder button)
        => button?.SetBackgroundFocusedColor(CompactButtonHoverColor, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));

    private int _tabHeaderHeight = 30;
    /// <summary>
    /// Height of the tab header area in pixels.
    /// </summary>
    public int TabHeaderHeight
    {
        get => _tabHeaderHeight;
        set
        {
            if (_tabHeaderHeight != value)
            {
                var previous = _tabHeaderHeight;
                _tabHeaderHeight = value;
                //  The tab items follow the strip height (backlog task 14): both default to the theme's Docking.TabHeaderHeight, and a value set on the
                //  group by the application must reach the items it already built (RebuildTabHeaders gives it to the ones built later). An item whose
                //  height the application set on its own no longer follows the group.
                foreach (var tabItem in _tabItems.Values)
                {
                    if (tabItem.TabHeight == previous)
                    {
                        tabItem.TabHeight = value;
                    }
                }

                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(TabHeaderHeight));
            }
        }
    }

    /// <summary>
    /// The layout bounds of the tab headers area.
    /// Updated during layout pass.
    /// </summary>
    public Rectangle TabHeadersBounds { get; private set; }

    /// <summary>
    /// Reference back to the <see cref="MGDockHost"/> that owns this tab group.
    /// Non-null only when this tab group lives inside a <see cref="MGFloatingDockWindow"/>
    /// (where the window is not a visual ancestor of the host).
    /// For tab groups that are direct children of the host's visual tree this is null
    /// because <see cref="MGDockTabItem"/> can find the host via its ancestor chain.
    /// </summary>
    public MGDockHost OwnerDockHost
    {
        get => _ownerDockHost;
        set
        {
            _ownerDockHost = value;
            // Propagate to already-created tab items so OnDragStart can find the host.
            foreach (var ti in _tabItems.Values)
            {
                ti.OwnerDockHost = value;
            }
        }
    }
    private MGDockHost _ownerDockHost;

    /// <summary>
    /// Reference back to the <see cref="MGFloatingDockWindow"/> that contains this tab group,
    /// or null when the tab group is part of the docked (non-floating) layout.
    /// </summary>
    public MGFloatingDockWindow OwnerFloatingWindow
    {
        get => _ownerFloatingWindow;
        set
        {
            _ownerFloatingWindow = value;
            // Propagate to already-created tab items.
            foreach (var ti in _tabItems.Values)
            {
                ti.OwnerFloatingWindow = value;
            }
        }
    }
    private MGFloatingDockWindow _ownerFloatingWindow;

    /// <summary>
    /// Event raised when the active panel changes.
    /// </summary>
    public event EventHandler<DockPanelNode> ActivePanelChanged;

    /// <summary>
    /// Event raised when a panel close is requested.
    /// </summary>
    public event EventHandler<DockPanelNode> PanelCloseRequested;

    /// <summary>
    /// Event raised when the user requests to float (detach) a panel via the context menu.
    /// </summary>
    public event EventHandler<DockPanelNode> PanelFloatRequested;

    /// <summary>
    /// Event raised when the user requests to dock a floated panel back into the docked layout via
    /// the context menu. Only raised for tab items whose <see cref="MGDockTabItem.OwnerFloatingWindow"/>
    /// is set, i.e. this tab group lives inside a <see cref="MGFloatingDockWindow"/>.
    /// </summary>
    public event EventHandler<DockPanelNode> PanelDockRequested;

    /// <summary>
    /// Event raised when the user clicks the pin button or selects Auto-Hide/Pin from a tab's context menu.
    /// </summary>
    public event EventHandler<DockPanelNode> PanelPinToggleRequested;

    /// <summary>
    /// Detaches this visual from its model node, unsubscribing all event handlers.
    /// Must be called before the visual is discarded (e.g. during RebuildVisualTree) to
    /// prevent the model from holding permanent references to orphaned tab group visuals.
    /// After calling Detach() this instance should not be used.
    /// </summary>
    public void Detach()
    {
        GroupNode = null; // setter removes CollectionChanged + PropertyChanged subscriptions
    }

    /// <summary>Updates the maximize / restore button label to match <see cref="IsMaximized"/>.</summary>
    private void UpdateMaximizeButtonLabel()
    {
        SyncHeaderVisuals();
    }

    /// <summary>
    /// Computes the maximize/restore button's rectangle from this group's OWN
    /// <see cref="MGElement.LayoutBounds"/>, using the same right-flush arithmetic as
    /// <see cref="UpdateContentLayout"/>. Must not read <c>_maximizeBtn.LayoutBounds</c>: components
    /// are arranged before <see cref="UpdateContentLayout"/> positions the button, so that would
    /// read the previous pass's bounds.
    /// </summary>
    private Rectangle GetMaximizeButtonBounds()
        => new Rectangle(LayoutBounds.Right - MaximizeBtnWidth, LayoutBounds.Y, MaximizeBtnWidth, TabHeaderHeight);

    /// <summary>
    /// Computes the overflow dropdown button's rectangle from this group's OWN
    /// <see cref="MGElement.LayoutBounds"/>. The dropdown always sits immediately left of the
    /// maximize button — this holds regardless of the tab strip's overflow state (the tab strip's
    /// width is squeezed to make room, so the dropdown's own position never depends on it); see
    /// remarks on <see cref="GetMaximizeButtonBounds"/> for why sibling <c>LayoutBounds</c> must
    /// not be used. Actual visibility is driven separately by <see cref="SyncHeaderVisuals"/>.
    /// </summary>
    private Rectangle GetDropdownButtonBounds()
    {
        var maximizeBounds = GetMaximizeButtonBounds();
        return new Rectangle(maximizeBounds.X - DropdownBtnWidth, LayoutBounds.Y, DropdownBtnWidth, TabHeaderHeight);
    }

    /// <summary>Centres a square icon of <paramref name="iconSize"/> pixels within <paramref name="bounds"/>.</summary>
    private static Rectangle CenterIcon(Rectangle bounds, int iconSize)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return Rectangle.Empty;
        }

        return new Rectangle(
            bounds.X + (bounds.Width - iconSize) / 2,
            bounds.Y + (bounds.Height - iconSize) / 2,
            iconSize,
            iconSize);
    }

    private Rectangle GetWindowStateIconBounds()
    {
        if (_maximizeBtn == null)
        {
            return Rectangle.Empty;
        }

        return CenterIcon(GetMaximizeButtonBounds(), 14);
    }

    private void SyncHeaderVisuals()
    {
        if (_accentElement != null)
        {
            var accentColor = GetTheme()?.Docking?.TabActiveAccentColor ?? Color.Transparent;
            var showAccent = IsActiveGroup && accentColor.A > 0;
            _accentElement.Visibility = showAccent ? Visibility.Visible : Visibility.Collapsed;
            _accentElement.Width = LayoutBounds.Width;
            _accentElement.Height = 2;
            _accentElement.Fill = accentColor.AsFillBrush();
        }

        if (_dropdownIconElement != null)
        {
            _dropdownIconElement.Visibility = _dropdownBtn?.Visibility ?? Visibility.Collapsed;
            _dropdownIconElement.Color = IconColor;
        }

        if (_windowStateIconElement != null)
        {
            _windowStateIconElement.Color = IconColor;
            _windowStateIconElement.IsRestoredState = _isMaximized;
        }
    }

    /// <summary>
    /// Creates a new MGDockTabGroup.
    /// </summary>
    /// <param name="window">The parent window.</param>
    /// <param name="groupNode">The tab group node model.</param>
    public MGDockTabGroup(MGWindow window, DockTabGroupNode groupNode = null) : base(window, MGElementType.Custom)
    {
        using (BeginInitializing())
        {
            // The headers panel, the accent and the two icons come from the control template, see AttachControlTemplateStructure.
            DefaultControlTemplateName = MGControlTemplateCatalog.DockTabGroupTemplateName;

            // Create empty content container
            _activeContentContainer = CreateEmptyContent();
            _activeContentContainer.SetParent(this);
            InvokeContentAdded(_activeContentContainer);

            // Set group node (will trigger rebuild)
            if (groupNode != null)
            {
                GroupNode = groupNode;
            }

            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;

            // ── Overflow dropdown (visible only when some tabs are hidden) ─────
            _dropdownBtn = CreateCompactButton(window, "", CompactButtonHoverColor, () => ShowDropdown());
            _dropdownBtn.Visibility = Visibility.Collapsed;
            _dropdownBtn.SetParent(this);
            InvokeContentAdded(_dropdownBtn);

            // Maximize / restore toggle — its icon is the PART_WindowStateIcon component
            _maximizeBtn = CreateCompactButton(window, "", CompactButtonHoverColor, () =>
            {
                if (_isMaximized)
                {
                    RestoreRequested?.Invoke(this, GroupNode);
                }
                else
                {
                    MaximizeRequested?.Invoke(this, GroupNode);
                }
            });
            _maximizeBtn.SetParent(this);
            InvokeContentAdded(_maximizeBtn);

            SyncHeaderVisuals();
        }
    }

    protected internal override IEnumerable<MGControlTemplatePartRequirement> GetRequiredControlTemplateParts()
    {
        yield return new(HeadersPanelPartName, typeof(MGStackPanel));
        yield return new(AccentPartName, typeof(MGRectangle));
        yield return new(DropdownIconPartName, typeof(MGEllipsisIcon));
        yield return new(WindowStateIconPartName, typeof(MGWindowStateIcon));
    }

    /// <summary>Binds the four parts created by the control template (<c>Dock.TabGroup.Default</c>): the headers panel becomes the child holding the
    /// tab items, the accent and the two icons become components. The overflow and maximize/restore buttons are not template parts, since the frozen
    /// vocabulary of ADR-0002 has no role for them: this group creates them, handles their clicks and gives them <see cref="CompactButtonHoverColor"/>.
    /// A structure replaced by another template releases the parts it replaces, and the tab items are rebuilt in the new headers panel.</summary>
    protected internal override void AttachControlTemplateStructure(MGControlTemplateStructure Structure)
    {
        var headersPanel = (MGStackPanel)Structure.Parts[HeadersPanelPartName];
        var headersPanelChanged = !ReferenceEquals(_tabHeadersPanel, headersPanel);
        if (headersPanelChanged && _tabHeadersPanel != null)
        {
            _tabHeadersPanel.TryRemoveAll();
            _tabHeadersPanel.SetParent(null);
            InvokeContentRemoved(_tabHeadersPanel);
        }

        _tabHeadersPanel = headersPanel;
        _accentElement = (MGRectangle)Structure.Parts[AccentPartName];
        _dropdownIconElement = (MGEllipsisIcon)Structure.Parts[DropdownIconPartName];
        _windowStateIconElement = (MGWindowStateIcon)Structure.Parts[WindowStateIconPartName];

        _accentElement.ManagedParent = this;
        _accentElement.IsHitTestVisible = false;
        _dropdownIconElement.ManagedParent = this;
        _windowStateIconElement.ManagedParent = this;

        EnsureComponentBinding(() => _accentComponent, value => _accentComponent = value, _accentElement,
            element => new(element, false, false, false, false, false, false, false,
                (availableBounds, componentSize) => new Rectangle(LayoutBounds.X, LayoutBounds.Y, LayoutBounds.Width, 2)));
        EnsureComponentBinding(() => _dropdownIconComponent, value => _dropdownIconComponent = value, _dropdownIconElement,
            element => new(element, ComponentUpdatePriority.AfterContents, ComponentDrawPriority.AfterContents,
                false, false, false, false, false, false, false,
                (availableBounds, componentSize) => _dropdownBtn == null ? Rectangle.Empty : GetDropdownButtonBounds()));
        EnsureComponentBinding(() => _windowStateIconComponent, value => _windowStateIconComponent = value, _windowStateIconElement,
            element => new(element, ComponentUpdatePriority.AfterContents, ComponentDrawPriority.AfterContents,
                false, false, false, false, false, false, false,
                (availableBounds, componentSize) => GetWindowStateIconBounds()));

        if (headersPanelChanged)
        {
            _tabHeadersPanel.SetParent(this);
            InvokeContentAdded(_tabHeadersPanel);
            if (GroupNode != null)
            {
                RebuildTabHeaders();
            }

            InvalidateVtcCache();
            LayoutChanged(this, true);
        }

        SyncHeaderVisuals();
    }

    /// <summary>
    /// Creates a small borderless button with a text glyph for the tab header strip.
    /// </summary>
    private static MGBorder CreateCompactButton(MGWindow window, string glyph, Color hoverColor, Action onClick)
    {
        var body = new MGBorder(window, new XAML.Thickness(0).ToThickness(), (IFillBrush)null)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment   = VerticalAlignment.Stretch
        };

        // Use the visual-state brush system for hover / press highlighting
        body.SetBackground(new VisualStateFillBrush(
            (IFillBrush)null,
            hoverColor,
            PressedModifierType.Darken,
            0.10f), UIValueResolutionSource.Default(UIInvalidationKind.Draw));

        var label = new MGTextBlock(window, glyph)
        {
            FontSize             = 14,
            HorizontalAlignment  = HorizontalAlignment.Center,
            VerticalAlignment    = VerticalAlignment.Center,
            IsHitTestVisible     = false,
        };
        label.SetPadding(new XAML.Thickness(4, 2, 4, 2).ToThickness(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));

        body.MouseHandler.LMBReleasedInside += (_, e) =>
        {
            if (!e.IsHandled)
            {
                onClick();
                e.SetHandledBy(body, false);
            }
        };

        body.SetContent(label);
        return body;
    }

    /// <summary>
    /// Rebuilds all tab headers from the current panels in the group node.
    /// </summary>
    private void RebuildTabHeaders()
    {
        // Detach existing tabs from their panel (MGDockTabItem.Detach unsubscribes from
        // DockPanelNode.PropertyChanged) before dropping them, so a discarded tab item stops
        // mirroring a panel's title once it is no longer shown.
        foreach (var tabItem in _tabItems.Values)
        {
            tabItem.Detach();
        }

        _tabItems.Clear();
        if (_tabHeadersPanel == null)
        {
            // No control template supplied the headers panel.
            return;
        }

        _tabHeadersPanel.TryRemoveAll();

        if (GroupNode == null || GroupNode.IsEmpty)
        {
            return;
        }

        // Create tab item for each panel (all are added; overflow logic controls visibility)
        foreach (var panel in GroupNode.Panels)
        {
            var tabItem = new MGDockTabItem(ParentWindow, panel)
            {
                IsActive            = (panel.Id == GroupNode.ActivePanelId),
                OwnerDockHost       = OwnerDockHost,
                OwnerFloatingWindow = OwnerFloatingWindow,
                TabHeight           = TabHeaderHeight,
            };

            // Subscribe to tab click
            tabItem.TabClicked += (sender, clickedPanel) =>
            {
                if (GroupNode != null && clickedPanel != null)
                {
                    GroupNode.SetActivePanel(clickedPanel.Id);
                }
            };

            // Subscribe to close request
            tabItem.CloseRequested += (sender, panelToClose) =>
            {
                PanelCloseRequested?.Invoke(this, panelToClose);
            };

            // Subscribe to float request
            tabItem.FloatRequested += (sender, panelToFloat) =>
            {
                PanelFloatRequested?.Invoke(this, panelToFloat);
            };

            // Subscribe to dock request (floated tab asking to return to the docked layout)
            tabItem.DockRequested += (sender, panelToDock) =>
            {
                PanelDockRequested?.Invoke(this, panelToDock);
            };

            // Subscribe to pin/unpin toggle
            tabItem.PinToggleRequested += (sender, panelToToggle) =>
            {
                PanelPinToggleRequested?.Invoke(this, panelToToggle);
            };

            // Context-menu extra events
            tabItem.CloseOthersRequested += (sender, panelToKeep) => OnCloseOthers(panelToKeep);
            tabItem.CloseAllRequested    += (sender, _)           => OnCloseAll();

            _tabHeadersPanel.TryAddChild(tabItem);
            _tabItems[panel.Id] = tabItem;
        }

        // Clamp scroll after panels changed
        ClampScrollIndex();

        // Force layout update for tab headers panel
        _tabHeadersPanel.InvalidateLayout();
    }

    /// <summary>Handles "Close Others" from a tab context-menu.</summary>
    private void OnCloseOthers(DockPanelNode panelToKeep)
    {
        if (GroupNode == null)
        {
            return;
        }

        var toClose = GroupNode.Panels
            .Where(p => p.Id != panelToKeep.Id && p.CanClose)
            .ToList(); // snapshot

        foreach (var p in toClose)
        {
            PanelCloseRequested?.Invoke(this, p);
        }
    }

    /// <summary>Handles "Close All" from a tab context-menu.</summary>
    private void OnCloseAll()
    {
        if (GroupNode == null)
        {
            return;
        }

        var toClose = GroupNode.Panels
            .Where(p => p.CanClose)
            .ToList(); // snapshot

        foreach (var p in toClose)
        {
            PanelCloseRequested?.Invoke(this, p);
        }
    }

    /// <summary>
    /// Updates the active content based on the group node's active panel.
    /// </summary>
    private void UpdateActiveContent()
    {
        // Remove old content. The removal is announced unconditionally (ADR-0015 decision 2, P4):
        // SetParent never clears the previous holder's field, so a content already stolen by
        // another tab group (e.g. a floating window's, whose Parent is no longer this) still has
        // to be unindexed here, or the window that used to hold it keeps a phantom entry. Only the
        // SetParent(null) call itself keeps the Parent == this guard, to avoid deparenting content
        // that another group has already taken.
        var previousContent = _activeContentContainer;
        if (previousContent != null)
        {
            if (previousContent.Parent == this)
            {
                previousContent.SetParent(null);
            }
            InvokeContentRemoved(previousContent);
        }

        if (GroupNode == null || GroupNode.IsEmpty)
        {
            _activeContentContainer = CreateEmptyContent();
            _activeContentContainer.SetParent(this);
            InvokeContentAdded(_activeContentContainer);
            LayoutChanged(this, true);
            return;
        }

        // Get active panel
        var activePanel = GroupNode.ActivePanel;
        if (activePanel == null)
        {
            _activeContentContainer = CreateEmptyContent();
            _activeContentContainer.SetParent(this);
            InvokeContentAdded(_activeContentContainer);
            LayoutChanged(this, true);
            return;
        }

        // Get or create panel content
        var content = activePanel.GetOrCreateContent();

        if (content == null)
        {
            _activeContentContainer = CreatePlaceholderContent(activePanel.Title);
        }
        else
        {
            _activeContentContainer = content;
        }

        _activeContentContainer.SetParent(this);
        InvokeContentAdded(_activeContentContainer);
        InvalidateVtcCache();
        LayoutChanged(this, true);

        // Notify
        ActivePanelChanged?.Invoke(this, activePanel);
    }

    /// <summary>
    /// Updates the active state of tab items to match the current active panel.
    /// </summary>
    private void UpdateTabActiveStates()
    {
        if (GroupNode == null)
        {
            return;
        }

        foreach (var kvp in _tabItems)
        {
            kvp.Value.IsActive = (kvp.Key == GroupNode.ActivePanelId);
        }
    }

    /// <summary>
    /// Creates an empty content placeholder.
    /// </summary>
    private MGElement CreateEmptyContent()
    {
        var emptyContent = new MGTextBlock(ParentWindow, "Empty Tab Group\n\nNo panels to display.")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        emptyContent.SetPadding(new XAML.Thickness(20).ToThickness(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        return emptyContent;
    }

    /// <summary>
    /// Creates a placeholder content element.
    /// </summary>
    private MGElement CreatePlaceholderContent(string title)
    {
        var placeholderContent = new MGTextBlock(ParentWindow, $"Panel: {title}\n\n(No content factory defined)")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AllowsInlineFormatting = false,
        };
        placeholderContent.SetPadding(new XAML.Thickness(20).ToThickness(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        return placeholderContent;
    }

    private void OnPanelsCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        // Rebuild tabs when collection changes
        RebuildTabHeaders();
        UpdateActiveContent();
    }

    private void OnGroupNodePropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DockTabGroupNode.ActivePanelId) ||
            e.PropertyName == nameof(DockTabGroupNode.ActivePanel))
        {
            UpdateTabActiveStates();
            UpdateActiveContent(); // triggers LayoutChanged -> layout pass enforces active-tab-visible
        }
    }

    public override IEnumerable<MGElement> GetChildren()
    {
        // header-strip elements (tab panel + control buttons)
        if (_tabHeadersPanel != null)
        {
            yield return _tabHeadersPanel;
        }

        if (_dropdownBtn != null)
        {
            yield return _dropdownBtn;
        }

        if (_maximizeBtn != null)
        {
            yield return _maximizeBtn;
        }

        if (_activeContentContainer != null)
        {
            yield return _activeContentContainer;
        }
    }

    internal override void AddChildrenTo(List<MGElement> buffer)
    {
        //  The children GetChildren() yields, in the same order, without the iterator it allocates.
        if (_tabHeadersPanel != null)
        {
            buffer.Add(_tabHeadersPanel);
        }

        if (_dropdownBtn != null)
        {
            buffer.Add(_dropdownBtn);
        }

        if (_maximizeBtn != null)
        {
            buffer.Add(_maximizeBtn);
        }

        if (_activeContentContainer != null)
        {
            buffer.Add(_activeContentContainer);
        }
    }

    protected override Thickness UpdateContentMeasurement(Size AvailableSize)
    {
        // ── Header row: tabs + optional scroll buttons + dropdown + maximize ──────
        var headerWidth  = AvailableSize.Width;
        var headerHeight = TabHeaderHeight;

        // Measure tab-strip (collapsed tabs contribute 0 width)
        if (_tabHeadersPanel != null)
        {
            _tabHeadersPanel.UpdateMeasurement(
                new Size(headerWidth, headerHeight),
                out _, out _, out _, out _);
        }

        // Measure content
        var contentSize = new Thickness(0);
        if (_activeContentContainer != null)
        {
            var contentAvailableSize = new Size(headerWidth, Math.Max(0, AvailableSize.Height - headerHeight));
            _activeContentContainer.UpdateMeasurement(contentAvailableSize, out _, out contentSize, out _, out _);
        }

        var maxWidth   = Math.Max(headerWidth, contentSize.Width);
        var totalHeight = headerHeight + contentSize.Height;
        return new Thickness(maxWidth, totalHeight, 0, 0);
    }

    protected override void UpdateContentLayout(Rectangle Bounds)
    {
        if (_tabHeadersPanel == null)
        {
            return;
        }

        var panelCount = GroupNode?.Panels.Count ?? 0;

        // ── Determine overflow ────────────────────────────────────────────
        // Always reserve room for the maximize button on the right edge.
        // The dropdown ("...") button is only shown when overflow occurs.
        var headerAvailableWidth = Bounds.Width - MaximizeBtnWidth;

        // Estimate total tabs width using the per-tab minimum (conservative).
        // On subsequent frames tab LayoutBounds are valid; use the larger value.
        var totalEstimated = 0;
        if (_tabItems.Count > 0)
        {
            foreach (var tab in _tabItems.Values)
            {
                // Use LastMeasuredWidth (desired width from the measurement pass) rather than
                // LayoutBounds.Width (allocated width).  LayoutBounds.Width is clamped by the
                // stack panel when it distributes space, so it under-reports the space actually
                // needed and can prevent overflow from ever being detected.
                totalEstimated += tab.LastMeasuredWidth;
            }
        }

        var newOverflowing = totalEstimated > headerAvailableWidth;

        // Width available for the tab strip itself (shrink further if dropdown is shown)
        var tabStripWidth = headerAvailableWidth - (newOverflowing ? DropdownBtnWidth : 0);
        tabStripWidth = Math.Max(0, tabStripWidth);

        // How many tabs fit inside tabStripWidth?
        int newVisibleCount;
        if (!newOverflowing)
        {
            newVisibleCount = panelCount;
        }
        else
        {
            newVisibleCount = 0;
            var accumulated = 0;
            var panels = GroupNode?.Panels;
            if (panels != null)
            {
                for (var i = _tabScrollIndex; i < panels.Count; i++)
                {
                    if (!_tabItems.TryGetValue(panels[i].Id, out var tab))
                    {
                        continue;
                    }

                    var w = tab.LastMeasuredWidth;
                    if (accumulated + w > tabStripWidth && newVisibleCount > 0)
                    {
                        break;
                    }

                    accumulated += w;
                    newVisibleCount++;
                }
            }
            newVisibleCount = Math.Max(1, newVisibleCount);

            // ── INVARIANT: the active tab header is ALWAYS visible ────────────────────
            // Adjust _tabScrollIndex (using the fresh newVisibleCount, not the stale
            // _visibleTabCount) so that the active panel is within the visible window.
            var activeTabIndex = -1;
            if (GroupNode?.ActivePanelId != null && GroupNode.Panels != null)
            {
                for (var i = 0; i < GroupNode.Panels.Count; i++)
                {
                    if (GroupNode.Panels[i].Id == GroupNode.ActivePanelId)
                    {
                        activeTabIndex = i;
                        break;
                    }
                }
            }

            if (activeTabIndex >= 0)
            {
                if (activeTabIndex < _tabScrollIndex)
                {
                    _tabScrollIndex = activeTabIndex;
                }
                else if (activeTabIndex >= _tabScrollIndex + newVisibleCount)
                {
                    _tabScrollIndex = activeTabIndex - newVisibleCount + 1;
                }
            }

            ClampScrollIndex(panelCount, newVisibleCount);
        }

        // Apply visibility to each tab item
        if (GroupNode?.Panels != null)
        {
            for (var i = 0; i < GroupNode.Panels.Count; i++)
            {
                if (_tabItems.TryGetValue(GroupNode.Panels[i].Id, out var tab))
                {
                    var show = !newOverflowing || (i >= _tabScrollIndex && i < _tabScrollIndex + newVisibleCount);
                    tab.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        _isOverflowing    = newOverflowing;
        _visibleTabCount  = newVisibleCount;

        // ── Layout header row ─────────────────────────────────────────────
        // Order (left → right):  [tabs] [... dropdown (if overflow)] [maximize]
        var x = Bounds.X;

        // Tab strip
        _tabHeadersPanel.UpdateLayout(new Rectangle(x, Bounds.Y, tabStripWidth, TabHeaderHeight));
        x += tabStripWidth;

        // Dropdown button — only visible when overflow
        if (_dropdownBtn != null)
        {
            _dropdownBtn.Visibility = newOverflowing ? Visibility.Visible : Visibility.Collapsed;
            if (newOverflowing)
            {
                _dropdownBtn.UpdateLayout(GetDropdownButtonBounds());
                x += DropdownBtnWidth;
            }
        }

        // Maximize button — always visible, rightmost
        if (_maximizeBtn != null)
        {
            _maximizeBtn.UpdateLayout(GetMaximizeButtonBounds());
        }

        SyncHeaderVisuals();

        TabHeadersBounds = new Rectangle(Bounds.X, Bounds.Y, Bounds.Width, TabHeaderHeight);

        // ── Layout content area ───────────────────────────────────────────
        if (_activeContentContainer != null)
        {
            var contentBounds = new Rectangle(
                Bounds.X,
                Bounds.Y + TabHeaderHeight,
                Bounds.Width,
                Math.Max(0, Bounds.Height - TabHeaderHeight));
            _activeContentContainer.UpdateLayout(contentBounds);
        }
    }

    // ── Scroll / dropdown helpers ─────────────────────────────────────────

    /// <summary>Scroll the visible tab window one step to the left.</summary>
    public void ScrollLeft()
    {
        if (_tabScrollIndex > 0)
        {
            _tabScrollIndex--;
            InvalidateLayout();
        }
    }

    /// <summary>Scroll the visible tab window one step to the right.</summary>
    public void ScrollRight()
    {
        var panelCount = GroupNode?.Panels.Count ?? 0;
        var maxIndex   = Math.Max(0, panelCount - _visibleTabCount);
        if (_tabScrollIndex < maxIndex)
        {
            _tabScrollIndex++;
            InvalidateLayout();
        }
    }

    /// <summary>Open a dropdown listing all panels so the user can jump to any tab.</summary>
    public void ShowDropdown()
    {
        if (GroupNode == null || GroupNode.IsEmpty)
        {
            return;
        }

        // Build a context menu containing one button per panel
        var menu = new MGContextMenu(ParentWindow, "");
        menu.CanContextMenuOpen = true;

        foreach (var panel in GroupNode.Panels)
        {
            var capturedPanel = panel;
            menu.AddButton(DockTitleText.CreateMenuLabel(menu, capturedPanel.Title), _ =>
            {
                // SetActivePanel -> PropertyChanged -> UpdateActiveContent -> LayoutChanged
                // The next layout pass enforces the active-tab-visible invariant.
                GroupNode.SetActivePanel(capturedPanel.Id);
            });
        }

        // Open the menu anchored below the dropdown button
        if (_dropdownBtn != null)
        {
            var anchor = _dropdownBtn.LayoutBounds;
            ParentWindow.Desktop.TryOpenContextMenu(menu, new Rectangle(
                anchor.X, anchor.Bottom, anchor.Width, 1));
        }
    }

    private void ClampScrollIndex(int panelCount = -1, int visibleCount = -1)
    {
        if (panelCount < 0)
        {
            panelCount  = GroupNode?.Panels.Count ?? 0;
        }

        if (visibleCount < 0)
        {
            visibleCount = Math.Max(1, _visibleTabCount);
        }

        var maxIndex = Math.Max(0, panelCount - visibleCount);
        _tabScrollIndex = Math.Clamp(_tabScrollIndex, 0, maxIndex);
    }

    protected override void DrawContents(ElementDrawArgs DA)
    {
        //  The children GetChildren() yields, in the same order, without the iterator it allocates.
        DrawChild(_tabHeadersPanel, DA);
        DrawChild(_dropdownBtn, DA);
        DrawChild(_maximizeBtn, DA);
        DrawChild(_activeContentContainer, DA);
    }

    private static void DrawChild(MGElement child, ElementDrawArgs DA)
    {
        child?.Draw(DA);
    }

}
