using System.ComponentModel;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Core.UI.Styling;
using MGUI.Shared.Helpers;

namespace MGUI.Core.UI.Docking.Controls;

/// <summary>
/// A floating (undocked) window that wraps a single <see cref="MGDockTabGroup"/>.
/// Created by <see cref="MGDockHost"/> when the user detaches a panel from the docked layout,
/// or when a drag is released outside the host bounds for a panel whose <see cref="DockPanelNode.CanFloat"/> is true.
/// The floating window is added as a <see cref="MGWindow.NestedWindows">NestedWindow</see>
/// of the host's parent window so it renders within the same viewport.
/// </summary>
public class MGFloatingDockWindow : MGWindow
{
    /// <summary>Floating dock windows never play an exit (ADR-0011 decision 6, Y7): on the re-dock path, <see cref="MGDockHost.CloseFloatingWindow"/>
    /// already re-parents this window's content into the docked layout before removing it, so there is nothing left to animate out, and
    /// <see cref="MGWindow.TryCloseWindow"/> removes it at once for the same reason.</summary>
    internal override bool SuppressWindowEnterExit => true;

    /// <summary>The <see cref="MGDockHost"/> that created and owns this floating window.</summary>
    public MGDockHost OwnerHost { get; }

    /// <summary>The tab group node model backing this floating window.</summary>
    public DockTabGroupNode GroupNode { get; }

    /// <summary>
    /// The <see cref="DockLayoutModel"/>'s floating-store entry this window reflects, or null when
    /// this window was created through the public constructor, outside any model (see
    /// <see cref="MGDockHost.FloatingWindows"/> / <see cref="MGDockHost.CreateFloatingWindow"/> callers
    /// that bypass the model, and <see cref="FloatingDockWindowActivationTests"/>).
    /// A non-null value is kept in sync by <c>MGDockHost.SyncFloatingWindows</c> and by this window's
    /// own position/size change handlers (see <see cref="OnFloatingWindowPositionChanged"/>,
    /// <see cref="OnFloatingWindowSizeChanged"/>).
    /// </summary>
    internal DockFloatingGroup FloatingGroup { get; }

    private MGDockTabGroup _tabGroup;
    /// <summary>The visual tab group control shown inside this window.</summary>
    public MGDockTabGroup TabGroup => _tabGroup;

    /// <summary>Saved window bounds captured just before a maximize operation so we can restore them later.</summary>
    private (int Left, int Top, int Width, int Height)? _preMaximizeBounds;

    /// <summary>The panel whose <see cref="DockPanelNode.Title"/> currently backs <see cref="MGWindow.TitleText"/> — the
    /// active panel, or <see cref="DockTabGroupNode.Panels"/>'s first panel when none is active. Tracked so
    /// <see cref="UpdateTitle"/> can unsubscribe from it before following a different panel (see <see cref="OnTitleSourcePanelPropertyChanged"/>).</summary>
    private DockPanelNode _titleSourcePanel;

    // ──────────────────────────────────────────────────────────────────────
    // Constructors
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new floating dock window for <paramref name="initialPanel"/>, outside any
    /// <see cref="DockLayoutModel"/>'s floating store. The caller is responsible for calling
    /// <see cref="MGWindow.AddNestedWindow"/> on the parent window afterwards.
    /// </summary>
    /// <param name="ownerHost">The docking host that owns this window.</param>
    /// <param name="initialPanel">The panel to show in this floating window.</param>
    /// <param name="left">Initial X position (screen-space).</param>
    /// <param name="top">Initial Y position (screen-space).</param>
    /// <param name="width">Initial width in pixels.</param>
    /// <param name="height">Initial height in pixels.</param>
    public MGFloatingDockWindow(
        MGDockHost ownerHost,
        DockPanelNode initialPanel,
        int left,
        int top,
        int width  = 320,
        int height = 260)
        : base(ownerHost.ParentWindow, left, top, width, height)
    {
        OwnerHost = ownerHost ?? throw new ArgumentNullException(nameof(ownerHost));
        if (initialPanel == null)
        {
            throw new ArgumentNullException(nameof(initialPanel));
        }

        FloatingGroup = null;

        GroupNode = new DockTabGroupNode();
        GroupNode.AddPanel(initialPanel, -1);

        InitializeCommon();
    }

    /// <summary>
    /// Creates a new floating dock window that reflects <paramref name="floatingGroup"/>, an entry
    /// of <see cref="DockLayoutModel.FloatingGroups"/>. The caller (<c>MGDockHost.SyncFloatingWindows</c>)
    /// is responsible for calling <see cref="MGWindow.AddNestedWindow"/> on the parent window afterwards.
    /// </summary>
    /// <param name="ownerHost">The docking host that owns this window.</param>
    /// <param name="floatingGroup">The model's floating group to reflect.</param>
    internal MGFloatingDockWindow(MGDockHost ownerHost, DockFloatingGroup floatingGroup)
        : base(ownerHost?.ParentWindow, floatingGroup?.Left ?? 0, floatingGroup?.Top ?? 0,
              floatingGroup?.Width ?? 320, floatingGroup?.Height ?? 260)
    {
        OwnerHost = ownerHost ?? throw new ArgumentNullException(nameof(ownerHost));
        FloatingGroup = floatingGroup ?? throw new ArgumentNullException(nameof(floatingGroup));

        GroupNode = floatingGroup.Group;

        InitializeCommon();
    }

    /// <summary>
    /// Shared body of both constructors: window chrome, the tab group visual and its event wiring.
    /// IMPORTANT: <see cref="GroupNode"/> must already be set before this runs.
    /// </summary>
    private void InitializeCommon()
    {
        // Window chrome
        IsDraggable      = true;
        IsUserResizable  = true;
        IsTitleBarVisible = true;

        // Build the tab group visual.
        // IMPORTANT: OwnerDockHost / OwnerFloatingWindow must be set BEFORE GroupNode so that
        // RebuildTabHeaders (triggered by GroupNode assignment) creates tab items that
        // already know their owner host and can start a drag operation.
        _tabGroup = new MGDockTabGroup(this)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment   = VerticalAlignment.Stretch,
            OwnerDockHost       = OwnerHost,
            OwnerFloatingWindow = this
        };
        _tabGroup.GroupNode = GroupNode;   // triggers RebuildTabHeaders with owner refs already set

        _tabGroup.PanelCloseRequested += OnPanelCloseRequested;
        _tabGroup.PanelDockRequested  += OnPanelDockRequested;

        // Maximize / restore the floating window to fill the desktop viewport
        _tabGroup.MaximizeRequested += (_, _) => MaximizeWindow();
        _tabGroup.RestoreRequested  += (_, _) => RestoreWindow();

        // Update title bar when the active tab changes
        UpdateTitle();
        GroupNode.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DockTabGroupNode.ActivePanel) ||
                args.PropertyName == nameof(DockTabGroupNode.ActivePanelId))
            {
                UpdateTitle();
            }
        };

        // Keep a model-backed floating group's bounds (P9) up to date, except while maximized:
        // the pre-maximize bounds stay in the model, and restoring writes them back.
        OnWindowPositionChanged += OnFloatingWindowPositionChanged;
        OnWindowSizeChanged     += OnFloatingWindowSizeChanged;

        // Z-order: bring to front when the user clicks anywhere on this window.
        // Migrated to the generic MGWindow.ActivatesOnClick mechanism (default true) so the modal guard
        // applies uniformly; see Docs/input-window-activation-design.md section 3.a.

        SetContent(_tabGroup);
    }

    // ──────────────────────────────────────────────────────────────────────
    // Public helpers
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Adds a panel to this floating window's tab group.
    /// </summary>
    public void AddPanel(DockPanelNode panel, int index = -1)
    {
        if (panel == null)
        {
            throw new ArgumentNullException(nameof(panel));
        }

        GroupNode.AddPanel(panel, index);
        UpdateTitle();
    }

    /// <summary>
    /// Removes a panel from this floating window's tab group by ID.
    /// Returns true if the panel was found and removed.
    /// </summary>
    public bool RemovePanel(string panelId)
    {
        if (string.IsNullOrEmpty(panelId))
        {
            return false;
        }

        var panel = GroupNode.Panels.FirstOrDefault(p => p.Id == panelId);
        if (panel == null)
        {
            return false;
        }

        GroupNode.RemovePanelById(panelId);
        UpdateTitle();
        return true;
    }

    /// <summary>
    /// Brings this floating window to the top of the z-order relative to sibling nested windows.
    /// </summary>
    public void BringToFront()
    {
        ParentWindow?.BringToFront(this);
    }

    /// <summary>
    /// Maximises this floating window to cover the full desktop viewport, saving the
    /// previous bounds so they can be restored later.
    /// </summary>
    private void MaximizeWindow()
    {
        if (_tabGroup.IsMaximized)
        {
            return;
        }

        _preMaximizeBounds = (Left, Top, WindowWidth, WindowHeight);
        var screen = GetDesktop().ValidScreenBounds;
        Left          = screen.X;
        Top           = screen.Y;
        WindowWidth   = screen.Width;
        WindowHeight  = screen.Height;
        _tabGroup.IsMaximized = true;
        IsDraggable           = false;
        IsUserResizable       = false;
    }

    /// <summary>
    /// Restores this floating window to the bounds it had before <see cref="MaximizeWindow"/> was called.
    /// </summary>
    private void RestoreWindow()
    {
        if (!_tabGroup.IsMaximized)
        {
            return;
        }

        if (_preMaximizeBounds.HasValue)
        {
            var (l, t, w, h)  = _preMaximizeBounds.Value;
            Left              = l;
            Top               = t;
            WindowWidth       = w;
            WindowHeight      = h;
            _preMaximizeBounds = null;
        }
        _tabGroup.IsMaximized = false;
        IsDraggable           = true;
        IsUserResizable       = true;
    }

    // ──────────────────────────────────────────────────────────────────────
    // Private
    // ──────────────────────────────────────────────────────────────────────

    private void OnPanelCloseRequested(object sender, DockPanelNode panel)
    {
        if (panel == null)
        {
            return;
        }

        if (OwnerHost.RaisePanelClosingVetoed(panel))
        {
            return;
        }

        ClosePanelWithoutVeto(panel);
    }

    /// <summary>
    /// Closes one of this window's panels as a user tab close does once <see cref="MGDockHost.PanelClosing"/> let it
    /// through; shared by that path and <see cref="MGDockHost.ClosePanel"/> (ADR-0018). Closes the window when it empties.
    /// </summary>
    internal void ClosePanelWithoutVeto(DockPanelNode panel)
    {
        if (FloatingGroup != null)
        {
            // Model-backed: go through the model so the place is (not yet, T4) remembered
            // consistently with every other close path, and the window is synced by
            // MGDockHost.SyncFloatingWindows once the model's floating group is gone.
            OwnerHost.CloseFloatingPanel(panel);
            return;
        }

        GroupNode.RemovePanelById(panel.Id);
        OwnerHost.NotifyFloatingPanelClosed(panel);

        if (GroupNode.IsEmpty)
        {
            // Remove ourselves from the owner host's tracking and the nested window list
            OwnerHost.CloseFloatingWindow(this);
        }
        else
        {
            UpdateTitle();
        }
    }

    /// <summary>
    /// Handles "Dock" from a tab's context menu: asks the owning host to re-dock the panel back
    /// into the docked layout (see <see cref="MGDockHost.RedockPanel"/>).
    /// </summary>
    private void OnPanelDockRequested(object sender, DockPanelNode panel)
    {
        if (panel == null)
        {
            return;
        }

        OwnerHost.RedockPanel(panel, this);
    }

    /// <summary>Writes this window's new position back to <see cref="FloatingGroup"/> (P9), unless it is currently maximized.</summary>
    private void OnFloatingWindowPositionChanged(object sender, EventArgs<(int Left, int Top)> e)
    {
        if (FloatingGroup != null && !_tabGroup.IsMaximized)
        {
            FloatingGroup.Left = e.NewValue.Left;
            FloatingGroup.Top  = e.NewValue.Top;
        }
    }

    /// <summary>Writes this window's new size back to <see cref="FloatingGroup"/> (P9), unless it is currently maximized.</summary>
    private void OnFloatingWindowSizeChanged(object sender, EventArgs<(int Width, int Height)> e)
    {
        if (FloatingGroup != null && !_tabGroup.IsMaximized)
        {
            FloatingGroup.Width  = e.NewValue.Width;
            FloatingGroup.Height = e.NewValue.Height;
        }
    }

    private void UpdateTitle()
    {
        var active = GroupNode.ActivePanel ?? (GroupNode.Panels.Count > 0 ? GroupNode.Panels[0] : null);

        if (!ReferenceEquals(_titleSourcePanel, active))
        {
            if (_titleSourcePanel != null)
            {
                _titleSourcePanel.PropertyChanged -= OnTitleSourcePanelPropertyChanged;
            }

            _titleSourcePanel = active;

            if (_titleSourcePanel != null)
            {
                _titleSourcePanel.PropertyChanged += OnTitleSourcePanelPropertyChanged;
            }
        }

        TitleText = active?.Title ?? string.Empty;
    }

    /// <summary>The title bar of a floating window shows a panel's title, which is data: it is drawn as written, never
    /// read as markup (ADR-0057).</summary>
    protected internal override void AttachControlTemplateStructure(MGControlTemplateStructure Structure)
    {
        base.AttachControlTemplateStructure(Structure);
        if (TitleBarTextBlockElement != null)
        {
            TitleBarTextBlockElement.AllowsInlineFormatting = false;
        }
    }

    /// <summary>Keeps <see cref="MGWindow.TitleText"/> following <see cref="_titleSourcePanel"/>'s <see cref="DockPanelNode.Title"/>
    /// with no hover or relayout needed. <see cref="UpdateTitle"/> moves this subscription whenever the active (or fallback) panel
    /// changes, and drops it once no panel remains (see its <c>ReferenceEquals(_titleSourcePanel, active)</c> guard).</summary>
    private void OnTitleSourcePanelPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DockPanelNode.Title))
        {
            TitleText = _titleSourcePanel?.Title ?? string.Empty;
        }
    }
}
