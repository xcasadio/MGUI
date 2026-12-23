using Microsoft.Xna.Framework;
using MonoGame.Extended;
using MGUI.Shared.Helpers;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Styling;
using System.Diagnostics;

namespace MGUI.Core.UI;

public enum ContextMenuItemType
{
    Button,
    Toggle,
    RadioButton,
    Separator
}

public class MGSimpleContextMenuItem
{
    public string CommandId { get; set; }
    public string Text { get; set; }

    /// <summary>Can be null. Only used if <see cref="IsToggle"/> is false.</summary>
    public MGImage Icon { get; set; }
    /// <summary>If true, an instance of <see cref="MGContextMenuToggle"/> will be created to represent this item. Otherwise, creates an instance of <see cref="MGContextMenuButton"/></summary>
    public bool IsToggle { get; set; }
    /// <summary>Only used if <see cref="IsToggle"/> is true.</summary>
    public bool IsChecked { get; set; }
    /// <summary>Can be null. Represents a nested submenu that will appear when hovering over this item.</summary>
    public List<MGSimpleContextMenuItem> Submenu { get; set; }

    public Func<bool> ComputeIsVisible { get; set; }

    public MGContextMenuItem GeneratedItem { get; set; }

    public MGSimpleContextMenuItem(string CommandId, string Text)
        : this(CommandId, Text, false, false, null, null, null) { }

    public MGSimpleContextMenuItem(string CommandId, string Text, Func<bool> ComputeIsVisible)
        : this(CommandId, Text, false, false, null, ComputeIsVisible, null) { }

    public MGSimpleContextMenuItem(string CommandId, string Text, bool IsToggle, bool IsChecked, MGImage Icon, Func<bool> ComputeIsVisible)
        : this(CommandId, Text, IsToggle, IsChecked, Icon, ComputeIsVisible, null) { }

    public MGSimpleContextMenuItem(string CommandId, string Text, bool IsToggle, bool IsChecked, MGImage Icon, Func<bool> ComputeIsVisible, params MGSimpleContextMenuItem[] Submenu)
    {
        this.CommandId = CommandId;
        this.Text = Text;
        this.IsToggle = IsToggle;
        this.IsChecked = IsChecked;
        this.Icon = Icon;
        this.ComputeIsVisible = ComputeIsVisible;
        this.Submenu = Submenu?.ToList();
    }
}

public abstract class MGContextMenuItem : MGSingleContentHost
{
    public MGContextMenu Menu { get; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _CommandId;
    public string CommandId
    {
        get => _CommandId;
        set
        {
            if (_CommandId != value)
            {
                _CommandId = value;
                NotifyPropertyChanged(nameof(CommandId));
            }
        }
    }

    public ContextMenuItemType MenuItemType { get; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsButton => MenuItemType == ContextMenuItemType.Button;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsToggle => MenuItemType == ContextMenuItemType.Toggle;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsRadioButton => MenuItemType == ContextMenuItemType.RadioButton;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsSeparator => MenuItemType == ContextMenuItemType.Separator;

    /// <summary>True if this <see cref="MGContextMenuItem"/> can accept and handle mouse input.</summary>
    public bool HandlesInput => !IsSeparator;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Func<bool> _ComputeIsVisible;
    /// <summary>Can be null. This <see cref="Func{TResult}"/> will be evaluated each time the parent <see cref="Menu"/> is opened to refresh this element's <see cref="MGElement.Visibility"/>.<para/>
    /// True = <see cref="Visibility.Visible"/><br/>False = <see cref="Visibility.Collapsed"/></summary>
    public Func<bool> ComputeIsVisible
    {
        get => _ComputeIsVisible;
        set
        {
            if (_ComputeIsVisible != value)
            {
                _ComputeIsVisible = value;
                NotifyPropertyChanged(nameof(ComputeIsVisible));
            }
        }
    }

    protected MGContextMenuItem(MGContextMenu Menu, ContextMenuItemType MenuItemType)
        : base(Menu, MGElementType.ContextMenuItem)
    {
        this.Menu = Menu;
        this.MenuItemType = MenuItemType;
        CanChangeContent = false;
        _HeaderSizeVersion = Menu.HeaderSizeVersion;
        _ButtonWrapperVersion = Menu.ButtonWrapperVersion;
        FollowMenu();
    }

    #region Menu notifications
    //  An item follows its menu from its construction (so that an item created by the ItemsFactory receives the opening in progress) until it is removed from it, then again if
    //  it is added back: a menu that rebuilds its items does not keep the previous ones alive (ADR-0050).

    private bool _FollowsMenu;
    private int _HeaderSizeVersion;
    private int _ButtonWrapperVersion;

    /// <summary>Subscribes to the events of <see cref="Menu"/>, applies the changes missed since <see cref="UnfollowMenu"/> and evaluates <see cref="ComputeIsVisible"/>. Does nothing if already subscribed.</summary>
    internal void FollowMenu()
    {
        if (_FollowsMenu)
        {
            return;
        }

        _FollowsMenu = true;
        Menu.ContextMenuOpening += Menu_ContextMenuOpening;
        Menu.HeaderSizeChanged += Menu_HeaderSizeChanged;
        Menu.ButtonWrapperTemplateChanged += Menu_ButtonWrapperTemplateChanged;

        if (_HeaderSizeVersion != Menu.HeaderSizeVersion)
        {
            OnMenuHeaderSizeChanged();
        }

        if (_ButtonWrapperVersion != Menu.ButtonWrapperVersion)
        {
            OnMenuButtonWrapperTemplateChanged();
        }

        //  An item added back by a handler of ContextMenuOpening does not receive the opening in progress.
        RefreshComputedVisibility();
    }

    internal void UnfollowMenu()
    {
        if (!_FollowsMenu)
        {
            return;
        }

        _FollowsMenu = false;
        Menu.ContextMenuOpening -= Menu_ContextMenuOpening;
        Menu.HeaderSizeChanged -= Menu_HeaderSizeChanged;
        Menu.ButtonWrapperTemplateChanged -= Menu_ButtonWrapperTemplateChanged;
        _HeaderSizeVersion = Menu.HeaderSizeVersion;
        _ButtonWrapperVersion = Menu.ButtonWrapperVersion;
    }

    private void Menu_ContextMenuOpening(object sender, System.ComponentModel.CancelEventArgs e) => RefreshComputedVisibility();

    private void RefreshComputedVisibility()
    {
        if (ComputeIsVisible != null)
        {
            var IsVisible = ComputeIsVisible();
            Visibility = IsVisible ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void Menu_HeaderSizeChanged(object sender, EventArgs<Size> e) => OnMenuHeaderSizeChanged();
    private void Menu_ButtonWrapperTemplateChanged(object sender, EventArgs e) => OnMenuButtonWrapperTemplateChanged();

    private protected virtual void OnMenuHeaderSizeChanged() { }
    private protected virtual void OnMenuButtonWrapperTemplateChanged() { }
    #endregion Menu notifications
}

public abstract class MGWrappedContextMenuItem : MGContextMenuItem
{
    public const string ContentWrapperPartName = "PART_ContentWrapper";
    public const string HeaderPresenterPartName = "PART_HeaderPresenter";
    public const string SubmenuArrowPartName = "PART_SubmenuArrow";
    public const string ShortcutTextPartName = "PART_ShortcutText";

    protected MGContentPresenter HeaderPresenter { get; }
    private MGVisualStateProjection OwnerVisualStateProjection { get; set; }
    private MGVisualStateProjection ContentWrapperVisualStateProjection { get; set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGButton _ContentWrapper;
    /// <summary>The wrapper element that contains the <see cref="MenuItemContent"/>.<para/>
    /// This element is automatically created via <see cref="MGContextMenu.ButtonWrapperTemplate"/></summary>
    public MGButton ContentWrapper
    {
        get => _ContentWrapper;
        internal set
        {
            if (_ContentWrapper != value)
            {
                MGButton Previous = ContentWrapper;
                _ContentWrapper = value;

                //  Clear previous wrapper's content
                if (Previous != null)
                {
                    using (Previous.AllowChangingContentTemporarily())
                    {
                        Previous.SetContent(null as MGElement);
                    }
                }

                //  Set new wrapper's content
                if (ContentWrapper != null)
                {
                    RegisterTemplatePart(ContentWrapperPartName, ContentWrapper);
                    ContentWrapper.IsFocusable = false;
                    ContentWrapper.CanChangeContent = false;
                    using (ContentWrapper.AllowChangingContentTemporarily())
                    {
                        ContentWrapper.SetContent(Container);
                    }
                }

                //  Set this ContextMenuItem's content
                using (AllowChangingContentTemporarily())
                {
                    SetContent(ContentWrapper);
                }

                NotifyPropertyChanged(nameof(ContentWrapper));
                RefreshVisualStateProjection();
                OnContentWrapperChanged();
            }
        }
    }

    protected virtual void OnContentWrapperChanged() { }

    private protected override void OnMenuHeaderSizeChanged()
    {
        HeaderPresenter.PreferredWidth = Menu.HeaderSize.Width;
        HeaderPresenter.PreferredHeight = Menu.HeaderSize.Height;
    }

    private void OpenSubmenu()
    {
        if (Submenu?.IsContextMenuOpen == false)
        {
            Rectangle ScreenBounds = ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, LayoutBounds.GetExpanded(new Thickness(2, 0, 2, 0)));
            Submenu.TryOpenContextMenu(ScreenBounds);
        }
    }

    public override bool TryHandleNavigationAction(UINavigationAction action)
    {
        return action switch
        {
            UINavigationAction.Submit => ContentWrapper?.TryHandleNavigationAction(UINavigationAction.Submit) == true,
            UINavigationAction.MoveRight when Submenu != null => OpenSubmenuAndConsume(),
            UINavigationAction.MoveLeft when Menu.IsSubmenu => Menu.TryCloseContextMenu(),
            UINavigationAction.MoveLeft or UINavigationAction.MoveRight or UINavigationAction.Home or UINavigationAction.End => Menu.TryHandleNavigationAction(action),
            UINavigationAction.Cancel => Menu.TryCloseContextMenu(),
            _ => false
        };

        bool OpenSubmenuAndConsume()
        {
            OpenSubmenu();
            return true;
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGElement _MenuItemContent;
    /// <summary>The content to display inside this <see cref="MGContextMenuItem"/>.<para/>
    /// This content is automatically wrapped inside of an <see cref="MGButton"/> that is created via <see cref="MGContextMenu.ButtonWrapperTemplate"/>.<para/>
    /// See also: <see cref="ContentWrapper"/></summary>
    public MGElement MenuItemContent
    {
        get => _MenuItemContent;
        set
        {
            if (_MenuItemContent != value)
            {
                MGElement Previous = MenuItemContent;
                _MenuItemContent = value;

                using (Container.AllowChangingContentTemporarily())
                {
                    if (Previous != null)
                    {
                        Container.TryRemoveChild(Previous);
                    }

                    if (MenuItemContent != null)
                    {
                        Container.TryAddChild(MenuItemContent, Dock.Left);
                    }
                }

                RefreshVisualStateProjection();

                NotifyPropertyChanged(nameof(MenuItemContent));
            }
        }
    }

    protected MGDockPanel Container { get; }

    //  The container draws the submenu arrow of the item at its end of draw, where the item used to subscribe to the OnEndDraw of the container (a subscription makes every draw of the
    //  container build the event arguments): from the hook that runs just before OnEndDraw, so still before the handlers other code subscribed.
    private sealed class ItemContainer : MGDockPanel
    {
        private readonly MGWrappedContextMenuItem Item;

        public ItemContainer(MGWindow window, MGWrappedContextMenuItem item)
            : base(window)
        {
            Item = item;
        }

        internal override void EndDrawInternal(ElementDrawArgs DA)
        {
            base.EndDrawInternal(DA);
            Item.DrawSubmenuArrow(DA);
        }
    }

    private void DrawSubmenuArrow(ElementDrawArgs DA)
    {
        Rectangle ArrowElementFullBounds = SubmenuArrowElement.LayoutBounds;
        Rectangle ArrowPartBounds = ApplyAlignment(ArrowElementFullBounds, HorizontalAlignment.Center, VerticalAlignment.Center, new Size(SubmenuArrowWidth, SubmenuArrowHeight));
        UISymbolDrawing.DrawFilledTriangleArrow(DA.DT, DA.Offset.ToVector2(), ArrowPartBounds, UITriangleArrowDirection.Right,
            GetTheme().DropdownArrowColor * DA.Opacity);
    }

    /// <summary>The width of the dropdown arrow that appears on the right-edge of a <see cref="MGContextMenuItem"/> that has a nested <see cref="Submenu"/></summary>
    public const int SubmenuArrowWidth = 5;
    /// <summary>The height of the dropdown arrow that appears on the right-edge of a <see cref="MGContextMenuItem"/> that has a nested <see cref="Submenu"/></summary>
    public const int SubmenuArrowHeight = 8;

    /// <summary>The default empty width between the right edge of an <see cref="MGContextMenuItem"/> and the left edge of the dropdown arrow that appears when the <see cref="MGContextMenuItem"/> has a nested <see cref="Submenu"/></summary>
    public static int DefaultSubmenuArrowRightMargin = 8;

    /// <summary>Provides direct access to the dropdown arrow that appears on the right-edge of this <see cref="MGContextMenuItem"/> if there is a nested <see cref="Submenu"/>.</summary>
    public MGComponent<MGRectangle> SubmenuArrowComponent { get; }
    private MGRectangle SubmenuArrowElement { get; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGContextMenu _Submenu;
    /// <summary>If not null, represents a nested <see cref="MGContextMenu"/> that will open when hovering over this <see cref="MGContextMenuItem"/>.</summary>
    public MGContextMenu Submenu
    {
        get => _Submenu;
        set
        {
            if (_Submenu != value)
            {
                if (value != null && value.Host != Menu)
                {
                    throw new InvalidOperationException($"Cannot set {nameof(MGContextMenuItem)}.{nameof(Submenu)} to an {nameof(MGContextMenu)} whose parent is not the same as this.{nameof(Menu)}.");
                }

                if (Submenu != null)
                {
                    Submenu.ContextMenuOpened -= Submenu_Opened;
                    Submenu.ContextMenuClosed -= Submenu_Closed;
                }

                _Submenu = value;

                if (Submenu != null)
                {
                    Submenu.ContextMenuOpened += Submenu_Opened;
                    Submenu.ContextMenuClosed += Submenu_Closed;
                }

                var isSubmenuOpen = Submenu?.IsContextMenuOpen == true;
                ContentWrapper.SpoofIsHoveredWhileDrawingBackground = isSubmenuOpen;
                if (ContentWrapper.GetBorder() != null)
                {
                    ContentWrapper.GetBorder().SpoofIsHoveredWhileDrawingBackground = isSubmenuOpen;
                }
                SubmenuArrowElement.Visibility = Submenu == null ? Visibility.Collapsed : Visibility.Visible;
                ApplyProjectedHighlightState();

                NotifyPropertyChanged(nameof(Submenu));
            }
        }
    }

    private void Submenu_Opened(object sender, EventArgs e)
    {
        if (ContentWrapper != null)
        {
            ContentWrapper.SpoofIsHoveredWhileDrawingBackground = true;
            if (ContentWrapper.GetBorder() != null)
            {
                ContentWrapper.GetBorder().SpoofIsHoveredWhileDrawingBackground = true;
            }
        }

        ApplyProjectedHighlightState();
    }

    private void Submenu_Closed(object sender, EventArgs e)
    {
        if (ContentWrapper != null)
        {
            ContentWrapper.SpoofIsHoveredWhileDrawingBackground = false;
            if (ContentWrapper.GetBorder() != null)
            {
                ContentWrapper.GetBorder().SpoofIsHoveredWhileDrawingBackground = false;
            }
        }

        ApplyProjectedHighlightState();
    }

    #region ShortcutText
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGTextBlock _ShortcutTextBlock;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _ShortcutText;
    /// <summary>Optional shortcut key hint displayed to the right of the item label (e.g. "Ctrl+S").<para/>
    /// Set to null or empty to hide.</summary>
    public string ShortcutText
    {
        get => _ShortcutText;
        set
        {
            if (_ShortcutText != value)
            {
                _ShortcutText = value;
                if (_ShortcutTextBlock != null)
                {
                    _ShortcutTextBlock.Text = _ShortcutText ?? "";
                    _ShortcutTextBlock.Visibility = string.IsNullOrEmpty(_ShortcutText)
                        ? Visibility.Collapsed
                        : Visibility.Visible;
                }
                NotifyPropertyChanged(nameof(ShortcutText));
            }
        }
    }
    #endregion ShortcutText

    protected MGWrappedContextMenuItem(MGContextMenu Menu, ContextMenuItemType ItemType, MGButton ContentWrapper, MGElement MenuItemContent)
        : base(Menu, ItemType)
    {
        IsFocusable = true;
        Container = new ItemContainer(Menu, this);
        Container.ManagedParent = this;
        Container.CanChangeContent = false;
        Container.IsHitTestVisible = false;

        HeaderPresenter = new(Menu);
        RegisterTemplatePart(HeaderPresenterPartName, HeaderPresenter);
        HeaderPresenter.VerticalAlignment = VerticalAlignment.Center;
        HeaderPresenter.CanChangeContent = false;
        HeaderPresenter.PreferredWidth = Menu.HeaderSize.Width;
        HeaderPresenter.PreferredHeight = Menu.HeaderSize.Height;
        // ADR-0005: DefaultValue (not LocalValue) so that the ContextMenuItem template's Theme write of
        // ContextMenuItem.HeaderMargin always wins; HeaderPresenter is a template part (PART_HeaderPresenter),
        // so this construction-time value is only a placeholder until DefaultControlTemplateName applies below.
        HeaderPresenter.SetMargin(new(0, 0, 5, 0), UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        HeaderPresenter.SetBackground(new(null), UIValueResolutionSource.Default(UIInvalidationKind.Draw));
        HeaderPresenter.ManagedParent = this;
        InvokeContentAdded(HeaderPresenter);

        using (Container.AllowChangingContentTemporarily())
        {
            Container.TryAddChild(HeaderPresenter, Dock.Left);
        }

        // Shortcut text label — starts collapsed; visible once ShortcutText is assigned
        _ShortcutTextBlock = new MGTextBlock(Menu, "", Color.LightGray, Menu.GetTheme().FontSettings.ContextMenuFontSize);
        RegisterTemplatePart(ShortcutTextPartName, _ShortcutTextBlock);
        // ADR-0005: DefaultValue (not LocalValue) so that the ContextMenuItem template's Theme write of
        // ContextMenuItem.ShortcutMargin always wins; _ShortcutTextBlock is a template part (PART_ShortcutText),
        // so this construction-time value is only a placeholder until DefaultControlTemplateName applies below.
        _ShortcutTextBlock.SetMargin(new Thickness(18, 0, 0, 0), UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        _ShortcutTextBlock.VerticalAlignment = VerticalAlignment.Center;
        _ShortcutTextBlock.HorizontalAlignment = HorizontalAlignment.Right;
        _ShortcutTextBlock.Visibility = Visibility.Collapsed;
        _ShortcutTextBlock.ManagedParent = this;
        using (Container.AllowChangingContentTemporarily())
        {
            Container.TryAddChild(_ShortcutTextBlock, Dock.Right);
        }

        this.MenuItemContent = MenuItemContent;
        this.ContentWrapper = ContentWrapper;

        SubmenuArrowElement = new(Menu, SubmenuArrowWidth, SubmenuArrowHeight, Color.Transparent, 0, Color.Transparent);
        RegisterTemplatePart(SubmenuArrowPartName, SubmenuArrowElement);
        // ADR-0005: DefaultValue (not LocalValue) so that the ContextMenuItem template's Theme write of
        // ContextMenuItem.SubmenuArrowMargin always wins; SubmenuArrowElement is a template part (PART_SubmenuArrow),
        // so this construction-time value is only a placeholder until DefaultControlTemplateName applies below.
        SubmenuArrowElement.SetMargin(new(0, 5, DefaultSubmenuArrowRightMargin, 5), UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        SubmenuArrowElement.Visibility = Visibility.Collapsed;
        SubmenuArrowComponent = new(SubmenuArrowElement, true, true, false, false, false, false, false,
            (AvailableBounds, ComponentSize) => ApplyAlignment(AvailableBounds, HorizontalAlignment.Right, VerticalAlignment.Center, ComponentSize.Size));
        AddComponent(SubmenuArrowComponent);

        Submenu = null;

        void CloseSubmenuIfNotHovered()
        {
            if (Submenu?.IsContextMenuOpen == true && !Menu.IsHoveringSubmenu(5))
            {
                Submenu.TryCloseContextMenu();
            }
        }

        MouseHandler.Entered += (sender, e) => { OpenSubmenu(); };
        MouseHandler.MovedInside += (sender, e) => { OpenSubmenu(); };
        MouseHandler.Scrolled += (sender, e) => { CloseSubmenuIfNotHovered(); };
        MouseHandler.MovedOutside += (sender, e) => { CloseSubmenuIfNotHovered(); };

        DefaultControlTemplateName = MGControlTemplateCatalog.ContextMenuItemTemplateName;
    }

    private void RefreshVisualStateProjection()
    {
        OwnerVisualStateProjection?.Dispose();
        ContentWrapperVisualStateProjection?.Dispose();

        OwnerVisualStateProjection = new(this, (_, __) => ApplyProjectedHighlightState());
        if (ContentWrapper != null)
        {
            ContentWrapperVisualStateProjection = new(ContentWrapper, (_, __) => ApplyProjectedHighlightState());
        }
    }

    private void ApplyProjectedHighlightState()
    {
        VisualState ownerState = VisualState;
        VisualState wrapperState = ContentWrapper?.VisualState ?? default;
        var isHighlighted = ownerState.IsPressedOrHovered || wrapperState.IsPressedOrHovered
                                                          || ownerState.IsFocused || wrapperState.IsFocused || ownerState.IsSelected || Submenu?.IsContextMenuOpen == true;
        var isPressed = ownerState.IsPressed || wrapperState.IsPressed;

        if (ContentWrapper != null)
        {
            ContentWrapper.IsSelected = isHighlighted;
            ContentWrapper.SpoofIsHoveredWhileDrawingBackground = isHighlighted && !isPressed;
            ContentWrapper.SpoofIsPressedWhileDrawingBackground = isPressed;
            if (ContentWrapper.GetBorder() != null)
            {
                ContentWrapper.GetBorder().IsSelected = isHighlighted;
                ContentWrapper.GetBorder().SpoofIsHoveredWhileDrawingBackground = isHighlighted && !isPressed;
                ContentWrapper.GetBorder().SpoofIsPressedWhileDrawingBackground = isPressed;
            }
        }

        HeaderPresenter.IsSelected = isHighlighted;
        if (_ShortcutTextBlock != null)
        {
            _ShortcutTextBlock.IsSelected = isHighlighted;
        }

        if (MenuItemContent != null)
        {
            MenuItemContent.IsSelected = isHighlighted;
        }
    }
}

/// <summary>Instantiated via <see cref="MGContextMenu.AddButton(MGElement, Action{MGContextMenuButton})"/></summary>
public class MGContextMenuButton : MGWrappedContextMenuItem
{
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGImage _Icon;
    public MGImage Icon
    {
        get => _Icon;
        set
        {
            if (_Icon != value)
            {
                _Icon = value;

                using (HeaderPresenter.AllowChangingContentTemporarily())
                {
                    HeaderPresenter.SetContent(Icon);
                }

                NotifyPropertyChanged(nameof(Icon));
            }
        }
    }

    /// <summary>Invoked when this <see cref="MGContextMenuButton"/> is left-clicked.</summary>
    public event EventHandler<EventArgs> OnSelected;

    protected override void OnContentWrapperChanged()
    {
        ContentWrapper?.AddCommandHandler((Button, e) =>
        {
            OnSelected?.Invoke(this, e);
        });
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Action<MGContextMenuButton> _Action;
    public Action<MGContextMenuButton> Action
    {
        get => _Action;
        set
        {
            if (_Action != value)
            {
                _Action = value;
                NotifyPropertyChanged(nameof(Action));
            }
        }
    }

    private protected override void OnMenuButtonWrapperTemplateChanged() => ContentWrapper = Menu.ButtonWrapperTemplate(Menu);

    internal MGContextMenuButton(MGContextMenu Menu, MGElement Content, Action<MGContextMenuButton> Action = null)
        : base(Menu, ContextMenuItemType.Button, Menu.ButtonWrapperTemplate(Menu), Content)
    {
        OnSelected += (sender, e) => 
        { 
            this.Action?.Invoke(this); 
        };

        this.Action = Action;
    }
}

/// <summary>Instantiated via <see cref="MGContextMenu.AddCheckBox(string, bool)"/></summary>
public class MGContextMenuToggle : MGWrappedContextMenuItem
{
    private MGComponent<MGCheckStateIcon> ToggleIconComponent { get; }
    private MGCheckStateIcon ToggleIconElement { get; }

    private bool _IsChecked;
    public bool IsChecked
    {
        get => _IsChecked;
        set
        {
            if (_IsChecked != value)
            {
                _IsChecked = value;
                if (ToggleIconElement != null)
                {
                    ToggleIconElement.CheckState = value;
                }
                NotifyPropertyChanged(nameof(IsChecked));
                OnToggled?.Invoke(this, IsChecked);
            }
        }
    }

    public event EventHandler<bool> OnToggled;

    protected override void OnContentWrapperChanged()
    {
        ContentWrapper?.AddCommandHandler((Button, e) =>
        {
            IsChecked = !IsChecked;
        });
    }

    private protected override void OnMenuButtonWrapperTemplateChanged() => ContentWrapper = Menu.ButtonWrapperTemplate(Menu);

    internal MGContextMenuToggle(MGContextMenu Menu, MGElement Header, bool IsChecked)
        : base(Menu, ContextMenuItemType.Toggle, Menu.ButtonWrapperTemplate(Menu), Header)
    {
        ToggleIconElement = new(Menu) { ManagedParent = this };
        ToggleIconElement.MarkColor = Color.Black;
        ToggleIconElement.CheckedFillColor = Color.White * 0.3f;
        ToggleIconComponent = new(ToggleIconElement, false, false, false, false, false, false, false,
            (availableBounds, componentSize) => HeaderPresenter.LayoutBounds);
        AddComponent(ToggleIconComponent);

        this.IsChecked = IsChecked;
    }
}

/// <summary>Instantiated via <see cref="MGContextMenu.AddSeparator(int)"/></summary>
public class MGContextMenuSeparator : MGContextMenuItem
{
    private MGComponent<MGSeparator> SeparatorComponent { get; }
    public MGSeparator SeparatorElement { get; }
    public int Height
    {
        get => SeparatorElement.Size;
        set
        {
            if (SeparatorElement.Size != value)
            {
                SeparatorElement.Size = value;
                NotifyPropertyChanged(nameof(Height));
            }
        }
    }

    internal MGContextMenuSeparator(MGContextMenu Menu, int Height)
        : base(Menu, ContextMenuItemType.Separator)
    {
        SeparatorElement = new(Menu, Orientation.Horizontal, Height);
        SeparatorElement.SetMargin(new(0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));

        SeparatorComponent = new(SeparatorElement, false, false, true, true, false, false, true,
            (AvailableBounds, ComponentSize) => ApplyAlignment(AvailableBounds, HorizontalContentAlignment, VerticalContentAlignment, ComponentSize.Size));
        AddComponent(SeparatorComponent);

        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
    }
}

/// <summary>Instantiated via <see cref="MGContextMenu.AddRadioButton(string, string, bool)"/></summary>
public class MGContextMenuRadioButton : MGWrappedContextMenuItem
{
    private MGComponent<MGRadioBulletIcon> RadioIconComponent { get; }
    private MGRadioBulletIcon RadioIconElement { get; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsChecked;
    public bool IsChecked
    {
        get => _IsChecked;
        set
        {
            if (_IsChecked != value)
            {
                _IsChecked = value;
                if (RadioIconElement != null)
                {
                    RadioIconElement.IsChecked = value;
                }
                NotifyPropertyChanged(nameof(IsChecked));
                OnToggled?.Invoke(this, IsChecked);
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _GroupName;
    /// <summary>Identifies the radio group this item belongs to within the parent <see cref="MGContextMenu"/>.<para/>
    /// Only one item per group can have <see cref="IsChecked"/> == true at a time.</summary>
    public string GroupName
    {
        get => _GroupName;
        set
        {
            if (_GroupName != value)
            {
                string Previous = _GroupName;
                _GroupName = value;
                NotifyPropertyChanged(nameof(GroupName));
                Menu.OnRadioButtonGroupNameChanged(this, Previous, _GroupName);
            }
        }
    }

    /// <summary>Invoked when <see cref="IsChecked"/> changes.</summary>
    public event EventHandler<bool> OnToggled;

    protected override void OnContentWrapperChanged()
    {
        ContentWrapper?.AddCommandHandler((Button, e) =>
        {
            if (!IsChecked)
            {
                Menu.SetCheckedRadioItem(GroupName, this);
            }
        });
    }

    private protected override void OnMenuButtonWrapperTemplateChanged() => ContentWrapper = Menu.ButtonWrapperTemplate(Menu);

    internal MGContextMenuRadioButton(MGContextMenu Menu, MGElement Header, string GroupName, bool IsChecked)
        : base(Menu, ContextMenuItemType.RadioButton, Menu.ButtonWrapperTemplate(Menu), Header)
    {
        RadioIconElement = new(Menu) { ManagedParent = this };
        RadioIconElement.RingColor = Color.White * 0.7f;
        RadioIconElement.FillColor = Color.White;
        RadioIconComponent = new(RadioIconElement, false, false, false, false, false, false, false,
            (availableBounds, componentSize) => HeaderPresenter.LayoutBounds.GetCompressed(new Thickness(2)));
        AddComponent(RadioIconComponent);

        _GroupName = GroupName;
        Menu.RegisterRadioItem(this);
        this.IsChecked = IsChecked;
    }
}