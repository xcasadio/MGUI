using Microsoft.Xna.Framework;
using MGUI.Shared.Helpers;
using MonoGame.Extended;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input;
using MGUI.Shared.Input.GamePad;
using MGUI.Shared.Rendering;
using MGUI.Shared.Assets;
using MGUI.Core.UI.Brushes;
using MGUI.Core.UI.DragDrop;
using Microsoft.Xna.Framework.Input;
using System.Diagnostics;
using MGUI.Shared.Text.Engines;
using MGUI.Core.UI.Navigation;
using MGUI.Core.UI.Responsive;
using MGUI.Core.UI.Styling;
using MGUI.Core.Tooling;
using MGUI.Shared.Input.Semantic;

namespace MGUI.Core.UI;

/// <summary>Represents a Rectanglular screen bounds that you can add or remove <see cref="MGWindow"/>s to/from, 
/// and handles mutual exclusion with things like input handling or ensuring there is only 1 <see cref="MGToolTip"/> or <see cref="MGContextMenu"/> on the user interface at a time.</summary>
public class MGDesktop : ViewModelBase, IMouseHandlerHost, IKeyboardHandlerHost, IContextMenuHost
{
    private sealed record ModalStackEntry(MGWindow Owner, MGWindow Modal);

    public IUIDesktopRuntime Runtime { get; }
    public UIView View { get; private set; }
    public UIViewState State { get; }
    public UIFocusNavigationService NavigationService { get; }

    /// <summary>Number of elements of this desktop whose render transform is currently in effect: a non-identity
    /// <see cref="MGElement.RenderTransform"/> or a set <see cref="MGElement.RenderScale"/> (ADR-0006). While it is zero, the
    /// hit-test skips the inverse-transform walk entirely (<see cref="MGElement.ToLocalUnscaledPoint"/>), so an application
    /// that never transforms an element pays nothing per mouse event. Maintained by the elements themselves; never negative.</summary>
    internal int ActiveRenderTransformCount { get; private set; }

    internal void AdjustActiveRenderTransformCount(int Delta) => ActiveRenderTransformCount = Math.Max(0, ActiveRenderTransformCount + Delta);

    /// <summary>One ambient entry of the layout-transition pass stack (ADR-0011 decision 5): the visual displacement already applied to the
    /// enclosing subtree at instant zero (own delta of the closest ancestor that started a run this pass, or inherited from further up), and
    /// whether the current pass is a resize of the displaying window (inherited from the window root, never raised again below it).</summary>
    internal readonly record struct LayoutTransitionStackEntry(Vector2 Displacement, bool WindowResized);

    /// <summary>Sticky flag: true once at least one element of this desktop has opted into <see cref="MGElement.LayoutTransition"/> (ADR-0011
    /// decision 5). Raised by the <c>LayoutTransition</c> setter and never lowered: while it is down, <see cref="MGElement.UpdateLayout"/>
    /// pays exactly one flag read and nothing else.</summary>
    internal bool HasLayoutTransitions { get; private set; }

    internal void MarkHasLayoutTransitions() => HasLayoutTransitions = true;

    private LayoutTransitionStackEntry[] _LayoutTransitionStack = new LayoutTransitionStackEntry[8];
    private int _LayoutTransitionStackCount;

    /// <summary>The ambient entry of the element currently enclosing the one about to lay out (the parent's entry, already updated with its
    /// own displacement), or the default (no displacement, not a resize pass) when the stack is empty. Never allocates.</summary>
    internal LayoutTransitionStackEntry PeekLayoutTransitionEntry() =>
        _LayoutTransitionStackCount > 0 ? _LayoutTransitionStack[_LayoutTransitionStackCount - 1] : default;

    /// <summary>Pushes the ambient entry of the element entering <see cref="MGElement.UpdateLayout"/>, at the very top of its <c>try</c>: for a
    /// window, a fresh entry (no inherited displacement, <paramref name="WindowResized"/> as computed by the caller); for any other element,
    /// a copy of the parent's current entry (<see cref="PeekLayoutTransitionEntry"/>). Grows the backing array by doubling, only when the
    /// depth exceeds the current capacity -- never in a steady state. Must be paired with <see cref="PopLayoutTransitionEntry"/> in a
    /// <c>finally</c>, on every branch, including one where a child's layout throws.</summary>
    internal void PushLayoutTransitionEntry(bool IsWindowElement, bool WindowResized)
    {
        var Entry = IsWindowElement ? new LayoutTransitionStackEntry(Vector2.Zero, WindowResized) : PeekLayoutTransitionEntry();
        if (_LayoutTransitionStackCount == _LayoutTransitionStack.Length)
        {
            Array.Resize(ref _LayoutTransitionStack, _LayoutTransitionStack.Length * 2);
        }

        _LayoutTransitionStack[_LayoutTransitionStackCount++] = Entry;
    }

    /// <summary>Overwrites the displacement of the current (topmost) ambient entry in place: called right after the owning element's own
    /// <see cref="MGElement.LayoutBounds"/> assignment, before its components and its children lay out, so their push inherits it.</summary>
    internal void SetLayoutTransitionEntryDisplacement(Vector2 Displacement)
    {
        var Top = _LayoutTransitionStackCount - 1;
        _LayoutTransitionStack[Top] = _LayoutTransitionStack[Top] with { Displacement = Displacement };
    }

    /// <summary>Pops the entry pushed by <see cref="PushLayoutTransitionEntry"/> for the element leaving <see cref="MGElement.UpdateLayout"/>.</summary>
    internal void PopLayoutTransitionEntry() => _LayoutTransitionStackCount--;

    /// <summary>The animation engine of this desktop (ADR-0006, decision 7): its clock, the active animations and their conflict rule.
    /// Ticked first in <see cref="Update"/>, so every animated value is written before the windows are laid out, updated and drawn.</summary>
    public Animation.UIAnimationManager Animations { get; } = new();

    public InputTracker InputTracker => Runtime.Input;
    public string DefaultFontFamily => Runtime.DefaultFontFamily;
    private List<ModalStackEntry> ModalStackEntries { get; } = new();

    //  Root window entry detection (ADR-0011 decision 6, Y7): Desktop.Windows is a plain list with no add/remove notification, so a root
    //  window's entry is detected here, by comparing it against the previous frame's snapshot -- two lists swapped every frame, never
    //  allocating in a steady state (Capacity stays put once both have grown to the window count). BringToFront/BringToBack/click
    //  activation remove and re-add within the same frame, so the window is still present in both snapshots and replays nothing; a window
    //  removed then re-added in a LATER frame is absent from the previous snapshot and replays its entry.
    private List<MGWindow> _previousRootWindows = new();
    private List<MGWindow> _currentRootWindowsScratch = new();

    internal void DetectRootWindowEntries()
    {
        _currentRootWindowsScratch.Clear();
        _currentRootWindowsScratch.AddRange(Windows);

        for (var i = 0; i < _currentRootWindowsScratch.Count; i++)
        {
            var window = _currentRootWindowsScratch[i];
            if (!_previousRootWindows.Contains(window))
            {
                window.PlayEnterExitEntryForWindow();
            }
        }

        (_previousRootWindows, _currentRootWindowsScratch) = (_currentRootWindowsScratch, _previousRootWindows);
    }
    public IReadOnlyList<MGWindow> ActiveModalWindows => ModalStackEntries.Select(x => x.Modal).ToList();
    internal event EventHandler EndUpdate;

    /// <summary>Per-frame dedup registry for stateful paints (see <see cref="PaintLifecycle"/>). Cleared and re-attached to
    /// <see cref="UpdateBaseArgs.PaintRegistry"/> once at the start of every <see cref="Update"/> call, so one <see cref="Update"/>
    /// call == one frame == one reset.</summary>
    private readonly PaintUpdateRegistry PaintUpdateRegistry = new();

    internal void SyncModalStack(MGWindow owner, IReadOnlyList<MGWindow> modalWindows)
    {
        ModalStackEntries.RemoveAll(x => x.Owner == owner);

        if (owner != null && modalWindows != null)
        {
            foreach (var modalWindow in modalWindows)
            {
                if (modalWindow != null)
                {
                    ModalStackEntries.Add(new(owner, modalWindow));
                }
            }
        }

        NotifyPropertyChanged(nameof(ActiveModalWindows));
    }

    internal void UnregisterModalWindow(MGWindow modalWindow)
    {
        if (modalWindow == null)
        {
            return;
        }

        if (ModalStackEntries.RemoveAll(x => x.Modal == modalWindow) > 0)
        {
            NotifyPropertyChanged(nameof(ActiveModalWindows));
        }
    }

    internal void AttachView(UIView View)
    {
        this.View = View ?? throw new ArgumentNullException(nameof(View));
        Runtime.RegisterView(View);
    }

    /// <summary>True if any key was pressed, released or clicked this tick. Looks the keys up by index instead of enumerating the read-only
    /// dictionaries, which would allocate an enumerator every frame.</summary>
    internal static bool HasKeyboardActivity(KeyboardTracker keyboard)
    {
        var allKeys = KeyboardTracker.AllKeys;
        for (var i = 0; i < allKeys.Count; i++)
        {
            var key = allKeys[i];
            if (keyboard.CurrentKeyPressedEvents[key] != null
                || keyboard.CurrentKeyReleasedEvents[key] != null
                || keyboard.CurrentKeyClickedEvents[key] != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when a key went down that is for the interface, so for the element that has the focus: neither a modifier, a lock, a function,
    /// a context menu or a media key, nor a key pressed with Ctrl, Alt or the Windows key, which are shortcuts (ADR-0062).</summary>
    internal static bool HasFocusShowingKey(KeyboardTracker keyboard)
    {
        var state = keyboard.CurrentState;
        if (state.IsKeyDown(Keys.LeftControl) || state.IsKeyDown(Keys.RightControl)
            || state.IsKeyDown(Keys.LeftAlt) || state.IsKeyDown(Keys.RightAlt)
            || state.IsKeyDown(Keys.LeftWindows) || state.IsKeyDown(Keys.RightWindows))
        {
            return false;
        }

        var allKeys = KeyboardTracker.AllKeys;
        for (var i = 0; i < allKeys.Count; i++)
        {
            var key = allKeys[i];
            if (keyboard.CurrentKeyPressedEvents[key] != null && !IsSystemKey(key))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSystemKey(Keys key)
        => key is Keys.LeftShift or Keys.RightShift or Keys.LeftControl or Keys.RightControl or Keys.LeftAlt or Keys.RightAlt
               or Keys.LeftWindows or Keys.RightWindows or Keys.CapsLock or Keys.NumLock or Keys.Scroll or Keys.PrintScreen or Keys.Pause or Keys.Apps
           || key is (>= Keys.F1 and <= Keys.F24) or (>= Keys.VolumeMute and <= Keys.SelectMedia);

    internal const int PointerModeMouseMovementThreshold = 2;

    internal static bool HasMouseMovementActivity(Point previousPosition, Point currentPosition, int threshold = PointerModeMouseMovementThreshold)
        => Math.Abs(currentPosition.X - previousPosition.X) >= threshold
           || Math.Abs(currentPosition.Y - previousPosition.Y) >= threshold;

    internal static bool HasMouseActivity(MouseTracker mouse)
        => HasMouseMovementActivity(mouse.PreviousState.Position, mouse.CurrentState.Position)
           || mouse.MouseLeftButtonPressedRecently
           || mouse.MouseLeftButtonReleasedRecently
           || mouse.CurrentScrollEvent != null;

    internal static UIInputMode ResolveInputMode(bool hasMouseActivity, bool hasKeyboardActivity, bool isTextEntryFocused, UIInputMode currentMode)
    {
        if (hasMouseActivity)
        {
            return UIInputMode.Pointer;
        }

        if (hasKeyboardActivity)
        {
            return isTextEntryFocused ? UIInputMode.TextEntry : UIInputMode.Navigation;
        }

        return currentMode;
    }

    internal static bool TryMapNavigationAction(Keys key, bool isShiftDown, out UINavigationAction action)
    {
        switch (key)
        {
            case Keys.Tab:
                action = isShiftDown ? UINavigationAction.MovePrevious : UINavigationAction.MoveNext;
                return true;
            case Keys.Enter:
            case Keys.Space:
                action = UINavigationAction.Submit;
                return true;
            case Keys.Escape:
                action = UINavigationAction.Cancel;
                return true;
            case Keys.Up:
                action = UINavigationAction.MoveUp;
                return true;
            case Keys.Down:
                action = UINavigationAction.MoveDown;
                return true;
            case Keys.Left:
                action = UINavigationAction.MoveLeft;
                return true;
            case Keys.Right:
                action = UINavigationAction.MoveRight;
                return true;
            case Keys.Home:
                action = UINavigationAction.Home;
                return true;
            case Keys.End:
                action = UINavigationAction.End;
                return true;
            case Keys.PageUp:
                action = UINavigationAction.PageUp;
                return true;
            case Keys.PageDown:
                action = UINavigationAction.PageDown;
                return true;
            case Keys.Apps:
                action = UINavigationAction.OpenContext;
                return true;
            default:
                action = default;
                return false;
        }
    }

    internal static bool TryMapGamePadNavigationAction(GamePadButton button, out UINavigationAction action)
    {
        switch (button)
        {
            case GamePadButton.A:
                action = UINavigationAction.Submit;
                return true;
            case GamePadButton.B:
            case GamePadButton.Back:
                action = UINavigationAction.Cancel;
                return true;
            case GamePadButton.DPadUp:
            case GamePadButton.LeftStickUp:
                action = UINavigationAction.MoveUp;
                return true;
            case GamePadButton.DPadDown:
            case GamePadButton.LeftStickDown:
                action = UINavigationAction.MoveDown;
                return true;
            case GamePadButton.DPadLeft:
            case GamePadButton.LeftStickLeft:
                action = UINavigationAction.MoveLeft;
                return true;
            case GamePadButton.DPadRight:
            case GamePadButton.LeftStickRight:
                action = UINavigationAction.MoveRight;
                return true;
            case GamePadButton.LeftShoulder:
                action = UINavigationAction.ShoulderPrevious;
                return true;
            case GamePadButton.RightShoulder:
                action = UINavigationAction.ShoulderNext;
                return true;
            case GamePadButton.LeftTrigger:
                action = UINavigationAction.Decrement;
                return true;
            case GamePadButton.RightTrigger:
                action = UINavigationAction.Increment;
                return true;
            case GamePadButton.X:
                action = UINavigationAction.OpenContext;
                return true;
            default:
                action = default;
                return false;
        }
    }

    internal static bool TryDispatchNavigationAction(UINavigationAction action, Func<UINavigationAction, bool> tryHandleFocusedAction)
        => tryHandleFocusedAction?.Invoke(action) == true;

    internal static void EnsureNavigationTargetVisible(MGElement focusedElement)
    {
        if (focusedElement is INavigationTargetVisibilityHandler navigationTargetVisibilityHandler)
        {
            navigationTargetVisibilityHandler.EnsureNavigationTargetVisible();
        }
    }

    internal static KeyboardFocusSource GetNavigationFocusSource(bool isGamePadNavigation)
        => isGamePadNavigation ? KeyboardFocusSource.GamePad : KeyboardFocusSource.Keyboard;

    internal static KeyboardFocusSource GetNavigationFocusSource(InputActionSource source)
        => source switch
        {
            InputActionSource.GamePad => KeyboardFocusSource.GamePad,
            InputActionSource.Programmatic => KeyboardFocusSource.Programmatic,
            _ => KeyboardFocusSource.Keyboard,
        };

    internal static bool ShouldAutoScrollFocusedElement(KeyboardFocusSource focusSource)
        => focusSource != KeyboardFocusSource.Pointer;

    internal static T ResolveAutoFocusTarget<T>(T defaultFocus, T lastFocused, T firstFocusable, bool preferWindowDefault)
        where T : class
        => preferWindowDefault
            ? defaultFocus ?? lastFocused ?? firstFocusable
            : lastFocused ?? defaultFocus ?? firstFocusable;

    internal bool IsBlockedByModalOrOverlay(MGElement element)
    {
        if (element == null)
        {
            return false;
        }

        if (OverlayHost?.IsModal == true && OverlayHost.ActiveOverlay != null && OverlayHost.ActiveOverlayPresenter != null
            && !OverlayHost.ActiveOverlayPresenter.IsSelfOrAncestorOf(element)
            && !OverlayHost.ActiveOverlay.IsSelfOrAncestorOf(element))
        {
            return true;
        }

        return element.SelfOrParentWindow?.HasModalWindow == true;
    }

    /// <summary>True when <paramref name="element"/> may keep the keyboard focus, or be given it by a directional move: it is in the
    /// active tree, and it takes input or only the scrolling of an <see cref="MGScrollViewer"/> keeps it from doing so (ADR-0056).</summary>
    internal bool CanElementReceiveKeyboardInput(MGElement element)
        => element != null
           && IsInActiveTree(element)
           && FocusInputPolicy.IsKeyboardInputEligible(element.CanHandleKeyboardInput,
               element.AllowsKeyboardInput || IsHeldByScrolling(element), IsBlockedByModalOrOverlay(element));

    /// <summary>True when the focused <paramref name="element"/> may act on keys and gamepad buttons: it may keep the focus and no
    /// scrolling has taken it out of view.</summary>
    internal bool CanElementActOnKeyboardInput(MGElement element)
        => CanElementReceiveKeyboardInput(element) && !IsScrolledOutOfView(element);

    /// <summary>False when <paramref name="element"/> or one of its ancestors is hidden, collapsed, or not the part its parent
    /// currently shows (the content of an unselected tab, for one). The last update of an element that is no longer updated says
    /// nothing about this.</summary>
    internal static bool IsInActiveTree(MGElement element)
    {
        for (var current = element; current != null; current = current.Parent)
        {
            if (current.Visibility != Visibility.Visible && !(current.Visibility == Visibility.Hidden && current.CanHandleInputsWhileHidden))
            {
                return false;
            }

            if (current.Parent?.IsInactiveChild(current) == true)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="element"/> is laid out in the content of an <see cref="MGScrollViewer"/> and nothing but
    /// scrolling can keep it out of view: no element between it and the viewers cuts it away.</summary>
    private static bool IsHeldByScrolling(MGElement element)
    {
        if (element.LayoutBounds.Width <= 0 || element.LayoutBounds.Height <= 0
            || !element.DerivedIsEnabled || !element.DerivedIsHitTestVisible)
        {
            return false;
        }

        var bounds = element.LayoutBounds;
        var isScrollContent = false;
        for (MGElement current = element.Parent, child = element; current != null; child = current, current = current.Parent)
        {
            if (current is MGScrollViewer viewer && viewer.HasContent && ReferenceEquals(viewer.Content, child))
            {
                //  Once scrolled into view, the element is seen where its viewer is.
                bounds = viewer.LayoutBounds;
                isScrollContent = true;
            }
            else if (!current.IsWindow && !current.LayoutBounds.Intersects(bounds))
            {
                return false;
            }
        }

        return isScrollContent;
    }

    /// <summary>True when the scrolling of an <see cref="MGScrollViewer"/>, where it is heading to, leaves no part of
    /// <paramref name="element"/> in view.</summary>
    internal static bool IsScrolledOutOfView(MGElement element)
    {
        var bounds = element.LayoutBounds;
        for (MGElement current = element.Parent, child = element; current != null; child = current, current = current.Parent)
        {
            if (current is MGScrollViewer viewer && viewer.HasContent && ReferenceEquals(viewer.Content, child))
            {
                bounds = viewer.TranslateByScroll(bounds);
                if (!viewer.ContentViewport.Intersects(bounds))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Where navigation takes <paramref name="element"/> to be: in a <see cref="MGScrollViewer"/>, where the scrolling puts
    /// it, whole, whether the viewport shows it or not; elsewhere, its <see cref="MGElement.ActualLayoutBounds"/> (ADR-0056).</summary>
    internal static Rectangle GetNavigationBounds(MGElement element)
    {
        var bounds = element.LayoutBounds;
        var isScrollContent = false;
        for (var current = element.Parent; current != null; current = current.Parent)
        {
            if (current is MGScrollViewer viewer && viewer.HasContent && viewer.Content.IsSelfOrAncestorOf(element))
            {
                bounds = viewer.TranslateByScroll(bounds);
                isScrollContent = true;
            }
        }

        var window = element.SelfOrParentWindow;
        return isScrollContent && window != null
            ? window.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, bounds)
            : element.ActualLayoutBounds;
    }

    /// <summary>True when <paramref name="element"/> may be given keyboard focus by Tab, auto-focus resolution or focus restoration.
    /// Directional moves also reach what scrolling hides: see <see cref="IsDirectionalNavigationTarget(MGElement)"/>.<para/>
    /// There is a single rule: <see cref="MGElement.CanHandleKeyboardInput"/>, tested through
    /// <see cref="CanElementReceiveKeyboardInput(MGElement)"/>. It defaults to <see cref="MGElement.IsFocusable"/>, so
    /// opting a control in with <c>IsFocusable = true</c> still makes it a navigation target; but a control that
    /// overrides <see cref="MGElement.CanHandleKeyboardInput"/> (<see cref="MGTextBox"/>, <see cref="MGMenuBar"/>) is
    /// no longer excluded from navigation just because its <see cref="MGElement.IsFocusable"/> is false. Testing
    /// <see cref="MGElement.IsFocusable"/> here as well used to be redundant for every other control and wrong for
    /// those two - see Docs/decisions/0014-keyboard-focus-navigation-single-rule.md.</summary>
    internal bool IsNavigationTarget(MGElement element)
        => element != null
           && element.DerivedIsEnabled
           && element.DerivedIsHitTestVisible
           && element.Visibility == Visibility.Visible
           && element.AllowsKeyboardInput
           && CanElementReceiveKeyboardInput(element);

    /// <summary>True when an arrow key or the gamepad may move the focus to <paramref name="element"/>.</summary>
    internal bool IsDirectionalNavigationTarget(MGElement element)
        => element != null
           && element.DerivedIsEnabled
           && element.DerivedIsHitTestVisible
           && element.Visibility == Visibility.Visible
           && CanElementReceiveKeyboardInput(element);

    private static readonly IReadOnlyList<GamePadButton> GamePadNavigationButtons = new[]
    {
        GamePadButton.A,
        GamePadButton.B,
        GamePadButton.X,
        GamePadButton.Back,
        GamePadButton.DPadUp,
        GamePadButton.DPadDown,
        GamePadButton.DPadLeft,
        GamePadButton.DPadRight,
        GamePadButton.LeftStickUp,
        GamePadButton.LeftStickDown,
        GamePadButton.LeftStickLeft,
        GamePadButton.LeftStickRight,
        GamePadButton.LeftShoulder,
        GamePadButton.RightShoulder,
        GamePadButton.LeftTrigger,
        GamePadButton.RightTrigger,
    };

    internal static int GetWrappedFocusIndex(int count, int currentIndex, bool moveNext)
    {
        if (count <= 0)
        {
            return -1;
        }

        if (currentIndex < 0 || currentIndex >= count)
        {
            return moveNext ? 0 : count - 1;
        }

        return moveNext
            ? (currentIndex + 1) % count
            : (currentIndex - 1 + count) % count;
    }

    internal static int FindDirectionalNavigationTarget(Rectangle currentBounds, IReadOnlyList<Rectangle> candidateBounds, NavigationDirection direction)
    {
        var bestIndex = -1;
        var bestDistance = double.MaxValue;

        var currentCenter = currentBounds.Center.ToVector2();
        for (var i = 0; i < candidateBounds.Count; i++)
        {
            var candidate = candidateBounds[i];
            var candidateCenter = candidate.Center.ToVector2();
            var delta = candidateCenter - currentCenter;

            var isValidDirection = direction switch
            {
                NavigationDirection.Up => delta.Y < 0,
                NavigationDirection.Down => delta.Y > 0,
                NavigationDirection.Left => delta.X < 0,
                NavigationDirection.Right => delta.X > 0,
                _ => false
            };

            if (!isValidDirection)
            {
                continue;
            }

            double distance = delta.LengthSquared();
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = i;
            }
        }

        // ADR-0055: going up or down, nothing in line with the current element is passed over to reach the one found.
        if (bestIndex >= 0 && direction is NavigationDirection.Up or NavigationDirection.Down)
        {
            var found = candidateBounds[bestIndex];
            var down = direction == NavigationDirection.Down;
            var nearestGap = int.MaxValue;
            var nearestAcross = int.MaxValue;
            for (var i = 0; i < candidateBounds.Count; i++)
            {
                var candidate = candidateBounds[i];
                var isBetween = down
                    ? candidate.Top >= currentBounds.Bottom && candidate.Bottom <= found.Top
                    : candidate.Bottom <= currentBounds.Top && candidate.Top >= found.Bottom;
                if (!isBetween || candidate.Left >= currentBounds.Right || candidate.Right <= currentBounds.Left)
                {
                    continue;
                }

                var gap = down ? candidate.Top - currentBounds.Bottom : currentBounds.Top - candidate.Bottom;
                var across = Math.Abs(candidate.Center.X - currentBounds.Center.X);
                if (gap < nearestGap || (gap == nearestGap && across < nearestAcross))
                {
                    nearestGap = gap;
                    nearestAcross = across;
                    bestIndex = i;
                }
            }
        }

        return bestIndex;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private UIInputMode _ActiveInputMode = UIInputMode.Pointer;
    public UIInputMode ActiveInputMode
    {
        get => _ActiveInputMode;
        private set
        {
            if (_ActiveInputMode != value)
            {
                _ActiveInputMode = value;
                NotifyPropertyChanged(nameof(ActiveInputMode));
            }
        }
    }

    /// <summary>True from a key or a button that is for the interface until the mouse acts. Unlike <see cref="ActiveInputMode"/>, a modifier, a shortcut
    /// or a key that goes up does not count: with nothing focused, none of them gives the focus.</summary>
    internal bool IsNavigating { get; private set; }

    private bool _isFocusShown;

    /// <summary>True when <see cref="FocusedKeyboardHandler"/> shows that it has the focus: the keyboard, the gamepad or code gave it, or a key was pressed
    /// since a click did. It stays so until the focus moves, whatever the mouse does (ADR-0062).<para/>
    /// Read it before taking the focus away, and give the focus back with <see cref="MGElement.RestoreFocus(bool)"/>.</summary>
    public bool IsFocusShown => FocusedKeyboardHandler != null && _isFocusShown;

    private void ShowFocusWhileNavigating(bool isNavigating)
    {
        IsNavigating = isNavigating;
        _isFocusShown |= isNavigating;
    }

    private sealed class FocusScopeEntry
    {
        public MGElement ScopeRoot { get; }
        public MGElement RestoreFocusTarget { get; set; }

        public FocusScopeEntry(MGElement scopeRoot, MGElement restoreFocusTarget)
        {
            ScopeRoot = scopeRoot;
            RestoreFocusTarget = restoreFocusTarget;
        }
    }

    private List<FocusScopeEntry> FocusScopes { get; } = new();

    internal static T GetActiveFocusScopeRoot<T>(IReadOnlyList<T> scopeRoots)
        where T : class
        => scopeRoots?.LastOrDefault();

    internal static T ResolveNavigationRoot<T>(T activeScopeRoot, T focusedWindowRoot, T hoveredWindowRoot, T topWindowRoot)
        where T : class
        => activeScopeRoot ?? focusedWindowRoot ?? hoveredWindowRoot ?? topWindowRoot;

    internal static bool IsWithinFocusScope<T>(T scopeRoot, T element, Func<T, T> getParent)
        where T : class
    {
        if (scopeRoot == null || element == null || getParent == null)
        {
            return false;
        }

        var current = element;
        while (current != null)
        {
            if (ReferenceEquals(current, scopeRoot))
            {
                return true;
            }

            current = getParent(current);
        }

        return false;
    }

    internal void PushFocusScope(MGElement scopeRoot, MGElement restoreFocusTarget = null)
        => NavigationService.PushFocusScope(scopeRoot, restoreFocusTarget);

    internal void PopFocusScope(MGElement scopeRoot)
        => NavigationService.PopFocusScope(scopeRoot);

    public IReadOnlyList<MGElement> GetFocusableElements()
        => NavigationService.GetFocusableElements();

    public bool MoveFocusNext()
        => NavigationService.MoveFocusNext();

    public bool MoveFocusNext(KeyboardFocusSource source)
        => NavigationService.MoveFocusNext(source);

    public bool MoveFocusPrevious()
        => NavigationService.MoveFocusPrevious();

    public bool MoveFocusPrevious(KeyboardFocusSource source)
        => NavigationService.MoveFocusPrevious(source);

    public bool NavigateTo(NavigationDirection direction)
        => NavigationService.NavigateTo(direction);

    public bool NavigateTo(NavigationDirection direction, KeyboardFocusSource source)
        => NavigationService.NavigateTo(direction, source);

    private bool TryPerformFallbackNavigation(UINavigationAction action, KeyboardFocusSource source)
        => action switch
        {
            UINavigationAction.MoveNext => MoveFocusNext(source),
            UINavigationAction.MovePrevious => MoveFocusPrevious(source),
            UINavigationAction.MoveUp => NavigateTo(NavigationDirection.Up, source),
            UINavigationAction.MoveDown => NavigateTo(NavigationDirection.Down, source),
            UINavigationAction.MoveLeft => NavigateTo(NavigationDirection.Left, source),
            UINavigationAction.MoveRight => NavigateTo(NavigationDirection.Right, source),
            _ => false
        };

    private bool TryDispatchNavigationAction(BaseKeyPressedEventArgs e)
        => NavigationService.TryDispatchNavigationAction(e);

    private bool TryDispatchGamePadNavigationActions()
        => NavigationService.TryDispatchGamePadNavigationActions();

    private static bool TryMapNavigationAction(InputAction action, out UINavigationAction navigationAction)
    {
        switch (action)
        {
            case InputAction.Submit:
                navigationAction = UINavigationAction.Submit;
                return true;
            case InputAction.Cancel:
                navigationAction = UINavigationAction.Cancel;
                return true;
            case InputAction.NavigateNext:
                navigationAction = UINavigationAction.MoveNext;
                return true;
            case InputAction.NavigatePrevious:
                navigationAction = UINavigationAction.MovePrevious;
                return true;
            case InputAction.NavigateUp:
                navigationAction = UINavigationAction.MoveUp;
                return true;
            case InputAction.NavigateDown:
                navigationAction = UINavigationAction.MoveDown;
                return true;
            case InputAction.NavigateLeft:
                navigationAction = UINavigationAction.MoveLeft;
                return true;
            case InputAction.NavigateRight:
                navigationAction = UINavigationAction.MoveRight;
                return true;
            case InputAction.NavigateHome:
                navigationAction = UINavigationAction.Home;
                return true;
            case InputAction.NavigateEnd:
                navigationAction = UINavigationAction.End;
                return true;
            case InputAction.NavigatePageUp:
                navigationAction = UINavigationAction.PageUp;
                return true;
            case InputAction.NavigatePageDown:
                navigationAction = UINavigationAction.PageDown;
                return true;
            case InputAction.OpenContext:
                navigationAction = UINavigationAction.OpenContext;
                return true;
            case InputAction.Increment:
                navigationAction = UINavigationAction.Increment;
                return true;
            case InputAction.Decrement:
                navigationAction = UINavigationAction.Decrement;
                return true;
            case InputAction.ShoulderPrevious:
                navigationAction = UINavigationAction.ShoulderPrevious;
                return true;
            case InputAction.ShoulderNext:
                navigationAction = UINavigationAction.ShoulderNext;
                return true;
            default:
                navigationAction = default;
                return false;
        }
    }

    private UIInputMode ResolveSemanticInputMode(InputActionSource source, UIInputMode currentMode)
    {
        var isTextEntryFocused = FocusedKeyboardHandler is ITextEntryHost focusedTextEntryHost && !focusedTextEntryHost.IsReadonly;
        return source switch
        {
            InputActionSource.Mouse => UIInputMode.Pointer,
            InputActionSource.Keyboard => isTextEntryFocused ? UIInputMode.TextEntry : UIInputMode.Navigation,
            InputActionSource.GamePad => isTextEntryFocused ? UIInputMode.TextEntry : UIInputMode.Navigation,
            _ => currentMode,
        };
    }

    /// <summary>True when the keyboard focus keeps the keyboard from the game: something has it, and either it is in view, or the
    /// interface has just acted on a navigation input, or the scrolling the focus itself asked for hid it (ADR-0056). A focus the
    /// scrolling took out of view afterwards does not.</summary>
    public bool IsKeyboardFocusCapturingInput
        => FocusedKeyboardHandler != null
           && (HasHandledNavigationInput || _isFocusHiddenByItsOwnScrolling || !IsScrolledOutOfView(FocusedKeyboardHandler));

    /// <summary>True from a focus change whose own scrolling left the element out of view, until it is seen.</summary>
    private bool _isFocusHiddenByItsOwnScrolling;

    /// <summary>Set by a navigation input the interface acted on, until the next update.</summary>
    internal bool HasHandledNavigationInput { get; set; }

    public bool ShouldCaptureGameplayInput()
        => OverlayHost?.IsModal == true && OverlayHost.ActiveOverlay != null
           || ActiveContextMenu != null
           || FocusedKeyboardHandler is ITextEntryHost focusedTextEntryHost && !focusedTextEntryHost.IsReadonly
               && !IsScrolledOutOfView(FocusedKeyboardHandler);

    /// <summary>Whether an editable inspector property text field has focus but no open text draft.
    /// Does not override modal input, menus, or <see cref="ShouldCaptureGameplayInput"/>.</summary>
    public bool IsFocusedInspectorPropertyFieldIdle
        => FocusedKeyboardHandler is MGTextBox
            { IsInspectorPropertyField: true, IsEnabled: true, IsReadonly: false, HasInspectorTextDraft: false };

    public bool TryHandleInputAction(InputActionEvent actionEvent)
    {
        if (!actionEvent.Action.IsUIAction() || !TryMapNavigationAction(actionEvent.Action, out var navigationAction))
        {
            return false;
        }

        ActiveInputMode = ResolveSemanticInputMode(actionEvent.Context.Source, ActiveInputMode);
        if (actionEvent.Context.Source is InputActionSource.Mouse or InputActionSource.Keyboard or InputActionSource.GamePad)
        {
            ShowFocusWhileNavigating(actionEvent.Context.Source != InputActionSource.Mouse);
        }

        var handled = NavigationService.TryDispatchNavigationAction(navigationAction, GetNavigationFocusSource(actionEvent.Context.Source), actionEvent.Context.Key, actionEvent.Context.IsRepeat);
        ApplyQueuedFocusChange();
        return handled;
    }

    /// <summary>The active <see cref="ITextMeasurementEngine"/> used for text resolution and measurement.
    /// Assign a different engine to switch text backends globally.</summary>
    public ITextMeasurementEngine TextEngine
    {
        get => Runtime.TextEngine;
        set => Runtime.TextEngine = value;
    }

    /// <summary>
    /// Invalidates the layout of every element on this desktop, forcing all elements to be
    /// re-measured on the next frame.
    /// </summary>
    public void InvalidateAllLayouts()
    {
        foreach (var window in Windows)
        {
            foreach (var element in window.TraverseVisualTree(true, true, true, true, MGElement.TreeTraversalMode.Preorder))
            {
                element.InvalidateLayout();
            }
        }
    }

    /// <summary>
    /// Re-resolves all <see cref="MGTextBlock"/> font handles from the currently active
    /// <see cref="TextEngine"/> and invalidates their layout and measurement caches.<para/>
    /// Call this after switching <see cref="TextEngine"/> at runtime so that the new engine's
    /// metrics (e.g. different scale factors or glyph data) are reflected immediately on every
    /// text element across all windows.<para/>
    /// After re-resolving all font handles, also calls <see cref="InvalidateAllLayouts"/> to
    /// flush any stale cached measurements on container elements that depend on text sizes,
    /// ensuring the next frame re-measures the full layout tree with the new engine's metrics.
    /// </summary>
    public void RecalculateTextLayouts()
    {
        // Step 1: re-resolve font handles and clear TextBlock self-measurement caches.
        // RefreshTextEngine also calls InvokeLayoutChanged which propagates upward, but
        // that only invalidates the parent chain of each TextBlock, not the full tree.
        foreach (var window in Windows)
        {
            foreach (var tb in window.TraverseVisualTree<MGTextBlock>(true, true, true, true, MGElement.TreeTraversalMode.Preorder))
            {
                tb.RefreshTextEngine();
            }
        }

        // Step 2: invalidate every element's layout cache so containers at all levels
        // re-measure their content with the new text-engine metrics on the next frame.
        InvalidateAllLayouts();
    }

    /// <summary>A <see cref="MouseHandler"/> that is updated at the start of <see cref="Update()"/>, before any <see cref="MGWindow"/>s in <see cref="Windows"/> are updated.<br/>
    /// Objects that subscribe to this handler's mouse events will be the very first to receive and handle the event.<para/>
    /// Highly recommended to avoid using this unless absolutely necessary, and if you do use it, you probably shouldn't call e.SetHandledBy(...) so other elements can still receive the input.</summary>
    public MouseHandler HighPriorityMouseHandler { get; }
    /// <summary>A <see cref="KeyboardHandler"/> that is updated at the start of <see cref="Update()"/>, before any <see cref="MGWindow"/>s in <see cref="Windows"/> are updated.<br/>
    /// Objects that subscribe to this handler's keyboard events will be the very first to receive and handle the event.<para/>
    /// Highly recommended to avoid using this unless absolutely necessary, and if you do use it, you probably shouldn't call e.SetHandledBy(...) so other elements can still receive the input.</summary>
    public KeyboardHandler HighPriorityKeyboardHandler { get; }

    /// <summary>Controls whether <see cref="MGDesktop"/> should continue dispatching its built-in raw keyboard/gamepad navigation path.
    /// Set this to false when an external <see cref="MGUI.Shared.Input.Semantic.InputRouter"/> is routing UI actions into <see cref="TryHandleInputAction(MGUI.Shared.Input.Semantic.InputActionEvent)"/>.</summary>
    public bool UseRawNavigationInput { get; set; } = true;

    private bool _IsNavigationInputSuspended;
    /// <summary>While true, the built-in raw keyboard/gamepad navigation path dispatches nothing, whatever <see cref="UseRawNavigationInput"/> says, so a focus that exists stays where it is. The input mode and auto-focus still run: with nothing focused, a key for the interface or a button gives the focus (ADR-0062).
    /// Unlike that property, this says nothing about who reads the inputs: it is a pause, for a host that stops navigation for a while (ADR-0025).<para/>
    /// An input held when this turns false fires nothing until it is released. Set it between two calls to <see cref="Update()"/>.</summary>
    public bool IsNavigationInputSuspended
    {
        get => _IsNavigationInputSuspended;
        set
        {
            //  The keyboard needs nothing: raw navigation only reads its press edges. The gamepad tracker repeats a held button whoever is looking.
            if (_IsNavigationInputSuspended && !value)
            {
                InputTracker.GamePad.ForgetHeldButtons();
            }

            _IsNavigationInputSuspended = value;
        }
    }

    private bool ReadsRawNavigationInput => UseRawNavigationInput && !IsNavigationInputSuspended;

    /// <summary>Manages drag-and-drop operations for all elements on this desktop.
    /// Call <see cref="DragDropManager.DoDragDrop"/> from a mouse-pressed handler to initiate a drag.</summary>
    public DragDropManager DragDropManager { get; private set; }

    bool IMouseViewport.IsInside(Vector2 Position) => ValidScreenBounds.ContainsInclusive(Position);
    Vector2 IMouseViewport.GetOffset() => Vector2.Zero;

    #region ToolTip
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public MGToolTip ActiveToolTip
    {
        get => State.ActiveToolTip;
        private set
        {
            if (State.ActiveToolTip != value)
            {
                var Cancellable = true;
                if (ActiveToolTip != null && value != null && ActiveToolTip.Host == value.Host)
                {
                    Cancellable = false;
                }

                if (Cancellable)
                {
                    CancelEventArgs<MGToolTip> e = new(value);
                    ToolTipOpening?.Invoke(this, e);
                    if (e.Cancel)
                    {
                        return;
                    }
                }

                var Previous = ActiveToolTip;
                if (Previous != null)
                {
                    ToolTipClosed?.Invoke(this, Previous);
                    Previous.Host.ToolTipChanged -= Host_ToolTipChanged;
                }

                State.ActiveToolTip = value;
                NotifyPropertyChanged(nameof(ActiveToolTip));

                //  Y8: the outgoing tooltip goes into the exiting slot instead of vanishing at once, when it has an exit (explicit or
                //  through the theme) -- kept drawn, at the position frozen right now, until its run ends. ToolTipClosed above already
                //  fired at the moment ActiveToolTip changed, exactly as before Y8: the exit is a draw-only effect from here on.
                if (Previous != null)
                {
                    HandleOutgoingToolTip(Previous);
                }

                if (ActiveToolTip != null)
                {
                    //  Y9 fix: the slot is released here ONLY when its occupant is the instance that is becoming active again --
                    //  PlayEnterExitEntryForWindow below cancels that instance's own exit and replays the entry, exactly like
                    //  AddNestedWindow reopening a window mid-exit (Y7). Any OTHER occupant (a tooltip replaced DIRECTLY by a
                    //  different one) is left alone: it keeps playing its own exit at its frozen position, since HandleOutgoingToolTip
                    //  already ended a previous stale occupant, if any, before parking THIS Outgoing a few lines above.
                    if (State.ExitingToolTip == ActiveToolTip)
                    {
                        State.ExitingToolTip = null;
                    }

                    ActiveToolTip.PlayEnterExitEntryForWindow();
                    ToolTipOpened?.Invoke(this, ActiveToolTip);
                    ActiveToolTip.Host.ToolTipChanged += Host_ToolTipChanged;
                }
            }
        }
    }

    /// <summary>Y8: moves <paramref name="Outgoing"/> (the tooltip that just stopped being <see cref="ActiveToolTip"/>) into the exiting slot
    /// and plays its exit, unless it has none (<see cref="MGElement.TryPlayEnterExitExitForWindow"/> returns false: 3b, nothing kept drawn).
    /// Ends whatever OTHER tooltip was already sitting in the slot at once first (only one occupant at a time).</summary>
    private void HandleOutgoingToolTip(MGToolTip Outgoing)
    {
        if (State.ExitingToolTip != null && State.ExitingToolTip != Outgoing)
        {
            State.ExitingToolTip.CancelPlayingEnterExitExitForWindow();
            State.ExitingToolTip = null;
        }

        //  Freeze the same fitted draw offset used by the active tooltip.
        //  The tooltip no longer follows the mouse once it is exiting.
        var FrozenPosition = Outgoing.GetDrawPosition(InputTracker.Mouse.CurrentPosition, Outgoing.DrawOffset);

        if (!Outgoing.TryPlayEnterExitExitForWindow(() =>
            {
                if (ReferenceEquals(State.ExitingToolTip, Outgoing))
                {
                    State.ExitingToolTip = null;
                }
            }))
        {
            return;
        }

        State.ExitingToolTip = Outgoing;
        State.ExitingToolTipDrawPosition = FrozenPosition;
    }

    private void Host_ToolTipChanged(object sender, EventArgs<MGToolTip> e)
    {
        ActiveToolTip = e.NewValue;
    }

    public event EventHandler<MGToolTip> ToolTipClosed;
    public event EventHandler<CancelEventArgs<MGToolTip>> ToolTipOpening;
    public event EventHandler<MGToolTip> ToolTipOpened;

    internal MGToolTip QueuedToolTip
    {
        get => State.QueuedToolTip;
        set => State.QueuedToolTip = value;
    }

    /// <summary>Default value: 0.3s</summary>
    public static TimeSpan DefaultToolTipShowDelay { get; set; } = TimeSpan.FromSeconds(0.30);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private TimeSpan _ToolTipShowDelay;
    /// <summary>The amount of time that the mouse must hover a particular <see cref="MGElement"/> before its <see cref="MGElement.ToolTip"/> can be shown.<para/>
    /// Default value: <see cref="DefaultToolTipShowDelay"/></summary>
    public TimeSpan ToolTipShowDelay
    {
        get => _ToolTipShowDelay;
        set
        {
            if (_ToolTipShowDelay != value)
            {
                _ToolTipShowDelay = value;
                NotifyPropertyChanged(nameof(ToolTipShowDelay));
            }
        }
    }
    #endregion ToolTip

    #region Context Menu
    /// <summary>The currently open <see cref="MGContextMenu"/>.<para/>
    /// To set this value, use <see cref="TryCloseActiveContextMenu"/> or <see cref="TryOpenContextMenu(MGContextMenu, Point)"/></summary>
    public MGContextMenu ActiveContextMenu => State.ActiveContextMenu;

    /// <returns>True if there was no <see cref="ActiveContextMenu"/> or it was successfully closed.<br/>
    /// False if the action was cancelled such as via <see cref="ContextMenuClosing"/>'s <see cref="ContextMenuOpeningClosingEventArgs"/>.Cancel.</returns>
    public bool TryCloseActiveContextMenu()
    {
        if (ActiveContextMenu != null)
        {
            //  Close nested menus
            if (!ActiveContextMenu.TryCloseActiveContextMenu())
            {
                return false;
            }

            var Previous = ActiveContextMenu;

            if (ContextMenuClosing != null)
            {
                ContextMenuOpeningClosingEventArgs ClosingArgs = new(ActiveContextMenu, null);
                ContextMenuClosing.Invoke(this, ClosingArgs);
                if (ClosingArgs.Cancel)
                {
                    return false;
                }
            }

            ActiveContextMenu.InvokeContextMenuClosing();

            State.ActiveContextMenu = null;
            NotifyPropertyChanged(nameof(ActiveContextMenu));

            Previous.InvokeContextMenuClosed();
            ContextMenuClosed?.Invoke(this, Previous);

            //  Y8: kept drawn in the exiting slot, at its own position, until its exit ends -- unless it has none (3b).
            HandleOutgoingContextMenu(Previous);

            return true;
        }
        else
        {
            return true;
        }
    }

    /// <summary>Y8: moves <paramref name="Outgoing"/> (the root-level menu that just stopped being <see cref="ActiveContextMenu"/>) into the
    /// exiting slot and plays its exit, unless it has none. Ends whatever OTHER menu was already sitting in the slot at once first (only one
    /// occupant at a time) -- the menu-level counterpart of <see cref="HandleOutgoingToolTip"/>.</summary>
    private void HandleOutgoingContextMenu(MGContextMenu Outgoing)
    {
        if (State.ExitingContextMenu != null && State.ExitingContextMenu != Outgoing)
        {
            State.ExitingContextMenu.CancelPlayingEnterExitExitForWindow();
            State.ExitingContextMenu = null;
        }

        if (!Outgoing.TryPlayEnterExitExitForWindow(() =>
            {
                if (ReferenceEquals(State.ExitingContextMenu, Outgoing))
                {
                    State.ExitingContextMenu = null;
                }
            }))
        {
            return;
        }

        State.ExitingContextMenu = Outgoing;
    }

    /// <returns>True if the <paramref name="Menu"/> was already opened, or was successfully opened.<br/>
    /// False if the action was cancelled (such as via <see cref="ContextMenuOpeningClosingEventArgs"/>.Cancel while trying to close the current menu, or while trying to open the new menu), or because <see cref="MGContextMenu.CanContextMenuOpen"/> is false.</returns>
    public bool TryOpenContextMenu(MGContextMenu Menu, Rectangle Anchor)
    {
        if (!TryCloseActiveContextMenu())
        {
            return false;
        }

        if (Menu == null || !Menu.CanContextMenuOpen)
        {
            return false;
        }

        //  Y8: opening any menu ends a previous exit at once, even one left over from an earlier close (only one popup sits in the
        //  exiting slot at a time; unlike a tooltip, a context menu never "returns" to Active by reopening the same instance -- reopening
        //  always goes through the full open path below, whose PlayEnterExitEntryForWindow cancels this same exit again if it is the
        //  very instance being reopened, so clearing the slot here is always correct).
        if (State.ExitingContextMenu != null)
        {
            State.ExitingContextMenu.CancelPlayingEnterExitExitForWindow();
            State.ExitingContextMenu = null;
        }

        var ValidBounds = ValidScreenBounds;
        if (Menu.IsContextMenuOpen)
        {
            Size MenuSizeScreenSpace = new((int)(Menu.RenderBounds.Width * Menu.Scale), (int)(Menu.RenderBounds.Height * Menu.Scale));
            var NewPosition = MGContextMenu.FitMenuToViewport(Anchor, MenuSizeScreenSpace, ValidBounds).TopLeft();
            Menu.Left = NewPosition.X;
            Menu.Top = NewPosition.Y;
            Menu.ValidateWindowSizeAndPosition();
            return true;
        }
        else
        {
            if (ContextMenuOpening != null)
            {
                ContextMenuOpeningClosingEventArgs OpeningArgs = new(ActiveContextMenu, Menu);
                ContextMenuOpening.Invoke(this, OpeningArgs);
                if (OpeningArgs.Cancel)
                {
                    return false;
                }
            }

            if (!Menu.InvokeContextMenuOpening())
            {
                return false;
            }

            State.ActiveContextMenu = Menu;

            var MinWidth = 100;
            var MinHeight = 0;
            var MaxWidth = 1000;
            var MaxHeight = 800;

            var MenuSizeUnscaledScreenSpace = Menu.ComputeContentSize(MinWidth, MinHeight, MaxWidth, MaxHeight);
            Size MenuSizeScreenSpace = new((int)(MenuSizeUnscaledScreenSpace.Width * Menu.Scale), (int)(MenuSizeUnscaledScreenSpace.Height * Menu.Scale));

            var Position = MGContextMenu.FitMenuToViewport(Anchor, MenuSizeScreenSpace, ValidBounds).TopLeft();
            Menu.TopLeft = Position;
            _ = Menu.ApplySizeToContent(SizeToContent.WidthAndHeight, MinWidth, MinHeight, MaxWidth, MaxHeight, true);

            NotifyPropertyChanged(nameof(ActiveContextMenu));
            Menu.PlayEnterExitEntryForWindow();
            ActiveContextMenu.InvokeContextMenuOpened();
            ContextMenuOpened?.Invoke(this, Menu);

            return true;
        }
    }

    /// <returns>True if the <paramref name="Menu"/> was already opened, or was successfully opened.<br/>
    /// False if the action was cancelled (such as via <see cref="ContextMenuOpeningClosingEventArgs"/>.Cancel while trying to close the current menu, or while trying to open the new menu), or because <see cref="MGContextMenu.CanContextMenuOpen"/> is false.</returns>
    public bool TryOpenContextMenu(MGContextMenu Menu, Point Position) => TryOpenContextMenu(Menu, new Rectangle(Position.X, Position.Y, 1, 1));

    /// <summary>Invoked just before an <see cref="MGContextMenu"/> is opened. Allows cancellation.</summary>
    public event EventHandler<ContextMenuOpeningClosingEventArgs> ContextMenuOpening;
    /// <summary>Invoked immediately after an <see cref="MGContextMenu"/> is opened.</summary>
    public event EventHandler<MGContextMenu> ContextMenuOpened;
    /// <summary>Invoked just before an <see cref="MGContextMenu"/> is closed. Allows cancellation.</summary>
    public event EventHandler<ContextMenuOpeningClosingEventArgs> ContextMenuClosing;
    /// <summary>Invoked immediately after an <see cref="MGContextMenu"/> is closed.</summary>
    public event EventHandler<MGContextMenu> ContextMenuClosed;
    #endregion Context Menu

    #region Windows
    private MGWindow OverlayWindow { get; }
    /// <summary>A specialized <see cref="MGOverlayHost"/> used for drawing <see cref="MGOverlay"/>s overtop of this entire <see cref="MGDesktop"/>.<para/>
    /// This element's <see cref="MGWindow"/> is always updated first and drawn last, regardless of the <see cref="MGWindow.IsTopmost"/> state of other windows.</summary>
    public MGOverlayHost OverlayHost { get; }
    internal const string OverlayName = "DesktopOverlay";

    /// <summary>The last element represents the <see cref="MGWindow"/> that will be
    /// drawn last (I.E., rendered overtop of everything else), and updated first (I.E., has the first chance to handle inputs)<para/>
    /// except in cases where a Topmost window is prioritized (See: <see cref="MGWindow.IsTopmost"/>)<para/>
    /// Note: This list does not include the special window used to render overlays. See: <see cref="OverlayHost"/></summary>
    public List<MGWindow> Windows { get; }

    //  The windows in the order Update walks them and in the order Draw walks them, rebuilt every frame in lists kept between frames.
    //  The "in use" flags tell a nested Update or Draw (called by a window during the walk) to take a list of its own.
    private readonly List<MGWindow> UpdateOrderBuffer = new();
    private bool IsUpdateOrderBufferInUse;
    private readonly List<MGWindow> DrawOrderBuffer = new();
    private bool IsDrawOrderBufferInUse;

    /// <summary>Fills <paramref name="Result"/> (cleared first) with the windows in the order <see cref="Update"/> walks them: topmost windows first,
    /// then the other windows, each group from the last window of <paramref name="Windows"/> to the first. Same order as
    /// <c>Windows.Reverse().OrderByDescending(x => x.IsTopmost)</c> (a stable sort), without allocating.</summary>
    internal static void FillUpdateOrder(List<MGWindow> Windows, List<MGWindow> Result)
    {
        Result.Clear();
        for (var i = Windows.Count - 1; i >= 0; i--)
        {
            if (Windows[i].IsTopmost)
            {
                Result.Add(Windows[i]);
            }
        }

        for (var i = Windows.Count - 1; i >= 0; i--)
        {
            if (!Windows[i].IsTopmost)
            {
                Result.Add(Windows[i]);
            }
        }
    }

    /// <summary>Fills <paramref name="Result"/> (cleared first) with the windows in the order <see cref="Draw(IUIDrawTransaction, float)"/> walks them:
    /// the other windows first, then the topmost windows, each group from the first window of <paramref name="Windows"/> to the last. Same order as
    /// <c>Windows.OrderBy(x => x.IsTopmost)</c> (a stable sort), without allocating.</summary>
    internal static void FillDrawOrder(List<MGWindow> Windows, List<MGWindow> Result)
    {
        Result.Clear();
        for (var i = 0; i < Windows.Count; i++)
        {
            if (!Windows[i].IsTopmost)
            {
                Result.Add(Windows[i]);
            }
        }

        for (var i = 0; i < Windows.Count; i++)
        {
            if (Windows[i].IsTopmost)
            {
                Result.Add(Windows[i]);
            }
        }
    }

    /// <summary>Moves the given <paramref name="Window"/> to the end of <see cref="Windows"/> list.<br/>
    /// It will typically be rendered overtop of all other <see cref="Windows"/> and have first chance at receiving/handling input,<br/>
    /// unless another window is Topmost (See: <see cref="MGWindow.IsTopmost"/>).</summary>
    /// <returns>True if the <paramref name="Window"/> was brought to the front. False if it was not a valid element in <see cref="Windows"/>.</returns>
    public bool BringToFront(MGWindow Window)
    {
        if (!Windows.Contains(Window))
        {
            return false;
        }
        else
        {
            if (Windows.IndexOf(Window) != Windows.Count - 1)
            {
                Windows.Remove(Window);
                Windows.Add(Window);
            }
            return true;
        }
    }

    /// <summary>Moves the given <paramref name="Window"/> to the start of <see cref="Windows"/> list.<br/>
    /// It will typically be rendered underneath of all other <see cref="Windows"/>, unless it is Topmost (See: <see cref="MGWindow.IsTopmost"/>)</summary>
    /// <returns>True if the <paramref name="Window"/> was moved to the back. False if it was not a valid element in <see cref="Windows"/>.</returns>
    public bool BringToBack(MGWindow Window)
    {
        if (!Windows.Contains(Window))
        {
            return false;
        }
        else
        {
            if (Windows.IndexOf(Window) != 0)
            {
                Windows.Remove(Window);
                Windows.Insert(0, Window);
            }
            return true;
        }
    }
    #endregion Windows

    #region Keyboard Focus
    private sealed record QueuedKeyboardFocusRequest(MGElement Target, KeyboardFocusSource Source, bool IsDirectionalMove, bool IsShown);

    /// <summary>Set while a directional move asks for the focus, so that the request may name an element out of view.</summary>
    internal bool IsQueuingDirectionalMove { get; set; }

    private QueuedKeyboardFocusRequest _QueuedFocusedKeyboardHandler;
    internal MGElement QueuedFocusedKeyboardHandler => _QueuedFocusedKeyboardHandler?.Target;
    internal KeyboardFocusSource? QueuedFocusedKeyboardHandlerSource => _QueuedFocusedKeyboardHandler?.Source;
    internal KeyboardFocusSource LastFocusChangeSource { get; private set; } = KeyboardFocusSource.Programmatic;

    internal void QueueFocusedKeyboardHandler(MGElement target, KeyboardFocusSource source)
        => QueueFocus(target, source, source != KeyboardFocusSource.Pointer);

    /// <param name="isShown">Whether the target shows the focus when it gets it. While the keyboard or the gamepad is in use it always does: decided
    /// here and not when the focus moves, at the next update, where the mouse may have moved.</param>
    internal void QueueFocus(MGElement target, KeyboardFocusSource source, bool isShown)
    {
        if (target == null)
        {
            ClearQueuedFocusedKeyboardHandler();
            return;
        }

        _QueuedFocusedKeyboardHandler = new(target, source, IsQueuingDirectionalMove, isShown || IsNavigating);
    }

    internal void ClearQueuedFocusedKeyboardHandler() => _QueuedFocusedKeyboardHandler = null;
    internal void ClearFocusedKeyboardHandler() => FocusedKeyboardHandler = null;

    /// <summary>Clears the focus, the queued focus and the focus history entries that point at <paramref name="root"/> or inside it, for a subtree
    /// that left its window for good.</summary>
    internal void ForgetKeyboardFocusWithin(MGElement root)
    {
        if (QueuedFocusedKeyboardHandler != null && root.IsSelfOrAncestorOf(QueuedFocusedKeyboardHandler))
        {
            ClearQueuedFocusedKeyboardHandler();
        }

        foreach (var (window, element) in State.WindowFocusHistory)
        {
            if (root.IsSelfOrAncestorOf(element))
            {
                State.WindowFocusHistory.Remove(window);
            }
        }

        if (FocusedKeyboardHandler != null && root.IsSelfOrAncestorOf(FocusedKeyboardHandler))
        {
            ClearFocusedKeyboardHandler();
        }
    }

    /// <summary>Only a directional move may give the focus to an element that takes no input because it is scrolled out of view.</summary>
    private bool CanTakeQueuedFocus()
    {
        var target = QueuedFocusedKeyboardHandler;
        return CanElementReceiveKeyboardInput(target)
               && (_QueuedFocusedKeyboardHandler.IsDirectionalMove || target == FocusedKeyboardHandler || target.AllowsKeyboardInput);
    }

    private void SanitizeKeyboardFocusState()
    {
        if (QueuedFocusedKeyboardHandler != null && !CanTakeQueuedFocus())
        {
            ClearQueuedFocusedKeyboardHandler();
        }

        if (FocusedKeyboardHandler != null && !CanElementReceiveKeyboardInput(FocusedKeyboardHandler))
        {
            ClearFocusedKeyboardHandler();
        }
    }

    /// <summary>The <see cref="MGElement"/> that should handle Keyboard inputs, if any.<para/>
    /// Only <see cref="MGElement"/>'s where <see cref="MGElement.CanHandleKeyboardInput"/> is true can be set as the <see cref="FocusedKeyboardHandler"/></summary>
    public MGElement FocusedKeyboardHandler
    {
        get => State.FocusedKeyboardHandler;
        private set
        {
            if (State.FocusedKeyboardHandler != value)
            {
                if (value != null && !value.CanHandleKeyboardInput)
                {
                    throw new InvalidOperationException($"{nameof(MGWindow)}.{nameof(FocusedKeyboardHandler)} cannot be set to an value with {nameof(MGElement)}.{nameof(MGElement.CanHandleKeyboardInput)}=false.");
                }

                var Previous = FocusedKeyboardHandler;
                var PreviousActiveWindow = Previous?.SelfOrParentWindow;
                LastFocusChangeSource = value != null && QueuedFocusedKeyboardHandler == value && QueuedFocusedKeyboardHandlerSource.HasValue
                    ? QueuedFocusedKeyboardHandlerSource.Value
                    : KeyboardFocusSource.Programmatic;
                _isFocusShown = value == null || QueuedFocusedKeyboardHandler != value || _QueuedFocusedKeyboardHandler.IsShown;
                if (Previous is ITextEntryHost PreviousTextEntryHost)
                {
                    PreviousTextEntryHost.ReadonlyChanged -= TextBox_ReadonlyChanged;
                }

                var isDirectionalMove = value != null && _QueuedFocusedKeyboardHandler is { IsDirectionalMove: true } request
                                        && request.Target == value;
                State.FocusedKeyboardHandler = value;

                if (FocusedKeyboardHandler is ITextEntryHost CurrentTextEntryHost)
                {
                    CurrentTextEntryHost.ReadonlyChanged += TextBox_ReadonlyChanged;
                }

                if (FocusedKeyboardHandler?.SelfOrParentWindow != null)
                {
                    State.WindowFocusHistory[FocusedKeyboardHandler.SelfOrParentWindow] = FocusedKeyboardHandler;
                }

                if (FocusedKeyboardHandler != null && ShouldAutoScrollFocusedElement(LastFocusChangeSource))
                {
                    EnsureFocusedElementVisible(FocusedKeyboardHandler, isDirectionalMove);
                }

                _isFocusHiddenByItsOwnScrolling = value != null && IsScrolledOutOfView(value);

                NotifyPropertyChanged(nameof(FocusedKeyboardHandler));
                Previous?.OnKeyboardFocusChanged(false);
                FocusedKeyboardHandler?.OnKeyboardFocusChanged(true);
                FocusedKeyboardHandlerChanged?.Invoke(this, new(Previous, FocusedKeyboardHandler));

                var NewActiveWindow = ActiveWindow;
                if (PreviousActiveWindow != NewActiveWindow)
                {
                    NotifyPropertyChanged(nameof(ActiveWindow));
                    ActiveWindowChanged?.Invoke(this, new(PreviousActiveWindow, NewActiveWindow));
                }
            }
        }
    }

    /// <summary>The <see cref="MGWindow"/> that currently contains the <see cref="FocusedKeyboardHandler"/>, if any.<para/>
    /// This is a read-only value derived from <see cref="FocusedKeyboardHandler"/>'s <see cref="MGElement.SelfOrParentWindow"/>.
    /// It is purely observational: nothing in this class automatically changes <see cref="FocusedKeyboardHandler"/> in response to
    /// mouse clicks or window re-ordering, so setting keyboard focus is the only way to change this value.</summary>
    public MGWindow ActiveWindow => FocusedKeyboardHandler?.SelfOrParentWindow;

    /// <summary>Invoked when <see cref="ActiveWindow"/> changes, which occurs whenever <see cref="FocusedKeyboardHandler"/>'s
    /// <see cref="MGElement.SelfOrParentWindow"/> changes.</summary>
    public event EventHandler<EventArgs<MGWindow>> ActiveWindowChanged;

    private void TextBox_ReadonlyChanged(object sender, bool IsReadonly)
    {
        if (sender is ITextEntryHost TextEntryHost && IsReadonly && FocusedKeyboardHandler == TextEntryHost)
        {
            FocusedKeyboardHandler = null;
        }
    }

    internal static void EnsureFocusedElementVisible(MGElement focusedElement, bool exact)
    {
        var encounteredContextMenuRoot = false;
        for (var current = focusedElement?.Parent; current != null; current = current.Parent)
        {
            if (current is MGContextMenu)
            {
                encounteredContextMenuRoot = true;
                continue;
            }

            if (current is MGScrollViewer scrollViewer)
            {
                if (!encounteredContextMenuRoot)
                {
                    scrollViewer.EnsureElementVisible(focusedElement, exact);
                }
            }
        }
    }

    private void ApplyQueuedFocusChange()
    {
        if (_QueuedFocusedKeyboardHandler == null)
        {
            return;
        }

        if (!CanTakeQueuedFocus())
        {
            ClearQueuedFocusedKeyboardHandler();
            return;
        }

        FocusedKeyboardHandler = QueuedFocusedKeyboardHandler;
        ClearQueuedFocusedKeyboardHandler();
    }

    internal MGElement ResolveAutoFocusTarget(MGElement root, bool preferWindowDefault)
        => NavigationService.ResolveAutoFocusTarget(root, preferWindowDefault);

    private void QueueAutoFocusIfNeeded(bool preferWindowDefault)
        => NavigationService.QueueAutoFocusIfNeeded(preferWindowDefault);

    internal void NotifyWindowOpened(MGWindow window)
        => NavigationService.NotifyWindowOpened(window);

    internal void NotifyWindowClosed(MGWindow window)
    {
        if (window == null)
        {
            return;
        }

        //  A closed window cancels the animations of the elements it displayed and restores their base values (ADR-0006, decision 9).
        Animations.CancelOwnedByWindow(window);

        UnregisterModalWindow(window);

        NavigationService.NotifyWindowClosed(window);
    }

    public event EventHandler<EventArgs<MGElement>> FocusedKeyboardHandlerChanged;
    #endregion Keyboard Focus

    /// <summary>Represents the screen space that can be occupied with <see cref="MGElement"/>s.<para/>
    /// For example, an <see cref="MGContextMenu"/> will attempt to position itself such that it is not rendered outside of these bounds.</summary>
    public Rectangle ValidScreenBounds => View?.Surface.GetBounds() ?? Runtime.Surface.GetBounds();

    private UIResponsiveSettings _ResponsiveSettings = UIResponsiveSettings.Default;
    public UIResponsiveSettings ResponsiveSettings
    {
        get => _ResponsiveSettings;
        set
        {
            if (_ResponsiveSettings != value)
            {
                var previous = _ResponsiveSettings;
                _ResponsiveSettings = value;
                NotifyPropertyChanged(nameof(ResponsiveSettings));
                RecalculateResponsiveMetrics(true);
            }
        }
    }

    private float _EffectiveDpiScale = 1.0f;
    public float EffectiveDpiScale
    {
        get => _EffectiveDpiScale;
        set
        {
            var actualValue = Math.Max(0.1f, value);
            if (!_EffectiveDpiScale.Equals(actualValue))
            {
                _EffectiveDpiScale = actualValue;
                NotifyPropertyChanged(nameof(EffectiveDpiScale));
                RecalculateResponsiveMetrics(true);
            }
        }
    }

    private UIResolvedMetrics _ResponsiveMetrics;
    public UIResolvedMetrics ResponsiveMetrics
    {
        get => _ResponsiveMetrics;
        private set
        {
            if (_ResponsiveMetrics != value)
            {
                var previous = _ResponsiveMetrics;
                _ResponsiveMetrics = value;
                NotifyPropertyChanged(nameof(ResponsiveMetrics));
                ResponsiveMetricsChanged?.Invoke(this, new(previous, _ResponsiveMetrics));
            }
        }
    }

    public event EventHandler<EventArgs<UIResolvedMetrics>> ResponsiveMetricsChanged;

    public MGResources Resources { get; }
    /// <summary>Convenience property that just returns <see cref="Resources"/>.<see cref="MGResources.DefaultTheme"/></summary>
    public MGTheme Theme => Resources.DefaultTheme;

    public void LoadDefaultResources()
    {
        #region Sample Icons
        var CheckMark_64x64 = Resources.AssetProvider.LoadImage(Path.Combine("Icons", "CheckMark_64x64"));
        Resources.AddTexture("CheckMark_64x64", new(CheckMark_64x64));

        var AngryMeteor_MilitaryIconsSet = Resources.AssetProvider.LoadImage(Path.Combine("Icons", "AngryMeteor_MilitaryIconsSet"));
        Resources.AddTexture("AngryMeteor", new(AngryMeteor_MilitaryIconsSet));

        var TextureTopMargin = 6;
        var TextureSpacing = 1;
        var TextureIconSize = 16;
        List<(string Name, int Row, int Column)> Icons = new()
        {
            ("ArrowRightGreen", 0, 0),
            ("ArrowDownGreen", 0, 1),
            ("ArrowLeftGreen", 1, 0),
            ("ArrowUpGreen", 1, 1),

            ("GoldBullion", 1, 4),
            ("SilverBullion", 1, 5),
            ("BronzeBullion", 1, 6),

            ("SkullOpen", 1, 7),
            ("SkullClosed", 1, 8),
            ("SkullAndCrossbones", 4, 3),

            ("Wrench", 1, 10),
            ("Gear", 8, 3),

            ("Backpack", 1, 11),

            ("Diamond", 2, 9),
            ("Emerald", 2, 10),
            ("Ruby", 2, 11),

            ("GoldMedal", 2, 4),
            ("SilverMedal", 2, 5),
            ("BronzeMedal", 2, 6),

            ("Delete", 5, 3),
            ("CheckMarkGreen", 5, 4),

            ("Computer", 4, 10),
            ("Save", 4, 11),

            ("SteelFloor", 2, 2)
        };
        foreach (var (Name, Row, Column) in Icons)
        {
            Rectangle SourceRect = new(Column * (TextureIconSize + TextureSpacing), TextureTopMargin + Row * (TextureIconSize + TextureSpacing), TextureIconSize, TextureIconSize);
            MGTextureData TextureData = new(AngryMeteor_MilitaryIconsSet, SourceRect);
            Resources.AddTexture(Name, TextureData);
        }

        TextureTopMargin = 166;
        TextureIconSize = 12;
        Icons = new List<(string Name, int Row, int Column)>()
        {
            ("CheckMarkGreen_12x12", 1, 2)
        };
        foreach (var (Name, Row, Column) in Icons)
        {
            Rectangle SourceRect = new(Column * (TextureIconSize + TextureSpacing), TextureTopMargin + Row * (TextureIconSize + TextureSpacing), TextureIconSize, TextureIconSize);
            MGTextureData TextureData = new(AngryMeteor_MilitaryIconsSet, SourceRect);
            Resources.AddTexture(Name, TextureData);
        }
        #endregion Sample Icons

        #region Docking Icons
        string[] DockIconEntries = {
            "x-white",                    "DockClose",
            "maximize-white",             "DockMaximize",
            "minimize-white",             "DockMinimize",
            "pin-white",                  "DockPin",
            "pin-off-white",              "DockPinOff",
            "panel-left-dashed-white",    "DockPanelLeftDashed",
            "panel-right-dashed-white",   "DockPanelRightDashed",
            "panel-top-dashed-white",     "DockPanelTopDashed",
            "panel-bottom-dashed-white",  "DockPanelBottomDashed",
            "panel-center-dashed-white",  "DockPanelCenterDashed",
            "panel-left-white",           "DockPanelLeft",
            "panel-right-white",          "DockPanelRight",
            "panel-top-white",            "DockPanelTop",
            "panel-bottom-white",         "DockPanelBottom",
            "panel-center-white",         "DockPanelCenter"
        };
        for (var i = 0; i < DockIconEntries.Length; i += 2)
        {
            var fileName   = DockIconEntries[i];
            var resourceId = DockIconEntries[i + 1];
            if (Resources.AssetProvider.TryLoadImage(Path.Combine("Icons", "docking", fileName), out var DockTex))
            {
                Resources.AddTexture(resourceId, new(DockTex));
            }
        }
        #endregion Docking Icons
    }

    public MGDesktop(IUIDesktopRuntime Runtime)
    {
        var ThreadState = Thread.CurrentThread.GetApartmentState();
        if (ThreadState != ApartmentState.STA)
        {
            Debug.WriteLine(
                $"WARNING: {nameof(MGUI)}.{nameof(Core)}.{nameof(UI)}.{nameof(MGDesktop)} is being instantiated from a thread whose {nameof(ApartmentState)}={ThreadState}. " +
                $"You may experience unforeseen issues when running from a non-{ApartmentState.STA} {nameof(ApartmentState)}. " +
                $"It is recommended to add the {nameof(STAThreadAttribute)} (\"[STAThread]\") to your program's main entry function to avoid issues."
            );
        }

        this.Runtime = Runtime ?? throw new ArgumentNullException(nameof(Runtime));
        State = new();
        NavigationService = new(this);
        Windows = new();
        Resources = new(new MGTheme(Runtime.DefaultFontFamily), Runtime.AssetProvider);
        MGControlTemplateCatalog.RegisterDefaults(Resources);
        _ = new UIView(this, Runtime.Surface);
        _ResponsiveMetrics = UIResponsiveResolver.Resolve(ResponsiveSettings, ValidScreenBounds.Size, EffectiveDpiScale);

        OverlayWindow = new(this, 0, 0, ValidScreenBounds.Width, ValidScreenBounds.Height)
        {
            WindowStyle = WindowStyle.None,
            AllowsClickThrough = true
        };
        OverlayHost = new(OverlayWindow) { Name = OverlayName };
        OverlayWindow.SetContent(OverlayHost);
        OverlayWindow.CanChangeContent = false;

        ToolTipShowDelay = DefaultToolTipShowDelay;

        HighPriorityMouseHandler = InputTracker.Mouse.CreateHandler(this, null);
        HighPriorityKeyboardHandler = InputTracker.Keyboard.CreateHandler(this, null);

        HighPriorityMouseHandler.PressedInside  += (sender, e) => { ClearQueuedFocusedKeyboardHandler(); };
        HighPriorityMouseHandler.PressedOutside += (sender, e) => { ClearQueuedFocusedKeyboardHandler(); };
        HighPriorityKeyboardHandler.Pressed += (sender, e) =>
        {
            if (ReadsRawNavigationInput)
            {
                _ = TryDispatchNavigationAction(e);
            }
        };

        // Wire LMB release to finalize or cancel any active drag-and-drop
        HighPriorityMouseHandler.ReleasedInside  += (sender, e) => { if (e.IsLMB && DragDropManager.IsDragging)
            {
                DragDropManager.NotifyDrop(DragDropManager.CurrentDropTarget, e.Position);
            }
        };
        HighPriorityMouseHandler.ReleasedOutside += (sender, e) => { if (e.IsLMB && DragDropManager.IsDragging)
            {
                DragDropManager.CancelDrag();
            }
        };

        DragDropManager = new DragDropManager(this);

        //  Recalculate the layout of text-based elements when the text-rendering backend changes
        Runtime.TextEngineChanged += (sender, e) =>
        {
            RefreshTextLayouts();
            //  Note: We don't need to call InvalidateAllLayouts() because the parent elements of MGTextBlocks will already receive LayoutChanged notifications.
            //  The only reason InvalidateAllLayouts would be needed is if an MGElement instance other than MGTextBlock rendered text in its DrawSelf method
            //  (currently, all text-drawing is funnelled through MGTextBlocks, even for things like MGTimer/MGStopWatch/MGTextBox)
        };
    }

    private void RefreshTextLayouts()
    {
        foreach (var window in Windows)
        {
            foreach (var tb in window.TraverseVisualTree<MGTextBlock>(true, true, true, true, MGElement.TreeTraversalMode.Preorder))
            {
                tb.RefreshTextEngine();
            }
        }

        if (OverlayWindow != null)
        {
            foreach (var tb in OverlayWindow.TraverseVisualTree<MGTextBlock>(true, true, true, true, MGElement.TreeTraversalMode.Preorder))
            {
                tb.RefreshTextEngine();
            }
        }
    }

    private void InvalidateResponsiveLayouts()
    {
        foreach (var window in Windows)
        {
            window.InvalidateLayoutTree();
        }

        OverlayWindow?.InvalidateLayoutTree();
    }

    private void RecalculateResponsiveMetrics(bool invalidateLayouts)
    {
        var resolved = UIResponsiveResolver.Resolve(ResponsiveSettings, ValidScreenBounds.Size, EffectiveDpiScale);
        if (resolved != ResponsiveMetrics)
        {
            ResponsiveMetrics = resolved;

            if (invalidateLayouts)
            {
                RefreshTextLayouts();
                InvalidateResponsiveLayouts();
            }
        }
    }

    public void Update()
    {
        //  Animations first (ADR-0006, decision 7): every active animation writes its value for this frame before the windows are
        //  laid out, updated and drawn, whatever the visibility of the owner elements (an element outside the viewport is not updated).
        using (UIPerformanceProbe.BeginDesktopPhase("Animations"))
        {
            Animations.Update(Runtime.UpdateArgs.FrameElapsed);
        }

        //  Root window entries (ADR-0011 decision 6, Y7): right after Animations.Update, before layout/focus/windows, so a root window's
        //  entry starts on the very frame it appears in Desktop.Windows.
        using (UIPerformanceProbe.BeginDesktopPhase("RootWindowEntries"))
        {
            DetectRootWindowEntries();
        }

        using (UIPerformanceProbe.BeginDesktopPhase("ResponsiveMetrics"))
        {
            RecalculateResponsiveMetrics(true);
        }

        //  Revalidate the size/position of the OverlayWindow
        using (UIPerformanceProbe.BeginDesktopPhase("OverlayWindowBounds"))
        {
            if (ValidScreenBounds != new Rectangle(OverlayWindow.Left, OverlayWindow.Top, OverlayWindow.WindowWidth, OverlayWindow.WindowHeight))
            {
                OverlayWindow.Left = ValidScreenBounds.Left;
                OverlayWindow.Top = ValidScreenBounds.Top;
                OverlayWindow.WindowWidth = ValidScreenBounds.Width;
                OverlayWindow.WindowHeight = ValidScreenBounds.Height;
            }
        }

        //  Re-place the windows that sit relative to the screen rather than at an absolute Left/Top, so they follow a
        //  view that changed size. Unconditional rather than gated on a bounds change, because a window's own size or
        //  margin moves it too; ApplyScreenPlacement returns immediately for a window that declares no placement, and
        //  recomputing one is a handful of integer operations.
        using (UIPerformanceProbe.BeginDesktopPhase("RootWindowPlacement"))
        {
            foreach (var window in Windows)
            {
                window.ApplyScreenPlacement();
            }
        }

        //  One Update() call == one frame == one reset of the paint dedup registry, so a stateful paint shared by
        //  reference across several slots/elements is ticked exactly once this frame regardless of how many places reference it.
        PaintUpdateRegistry.Clear();
        var BA = Runtime.UpdateArgs with { PaintRegistry = PaintUpdateRegistry };

        using (UIPerformanceProbe.BeginDesktopPhase("InputModeAndFocus"))
        {
            HasHandledNavigationInput = false;
            _isFocusHiddenByItsOwnScrolling = _isFocusHiddenByItsOwnScrolling && FocusedKeyboardHandler != null
                                              && IsScrolledOutOfView(FocusedKeyboardHandler);
            SanitizeKeyboardFocusState();

            var focusCandidate = QueuedFocusedKeyboardHandler ?? FocusedKeyboardHandler;
            var isTextEntryFocused = focusCandidate is ITextEntryHost focusedTextEntryHost && !focusedTextEntryHost.IsReadonly;
            var hasNavigationActivity = HasKeyboardActivity(InputTracker.Keyboard) || InputTracker.GamePad.HasActivity();
            var hasMouseActivity = HasMouseActivity(InputTracker.Mouse);
            ActiveInputMode = ResolveInputMode(hasMouseActivity, hasNavigationActivity, isTextEntryFocused, ActiveInputMode);
            ShowFocusWhileNavigating(!hasMouseActivity
                && (IsNavigating || (hasNavigationActivity && (InputTracker.GamePad.HasActivity() || HasFocusShowingKey(InputTracker.Keyboard)))));
            QueueAutoFocusIfNeeded(true);
            ApplyQueuedFocusChange();
        }

        using (UIPerformanceProbe.BeginDesktopPhase("HighPriorityInput"))
        {
            HighPriorityMouseHandler.ManualUpdate();
            HighPriorityKeyboardHandler.ManualUpdate();
            ApplyQueuedFocusChange();
            if (ReadsRawNavigationInput)
            {
                _ = TryDispatchGamePadNavigationActions();
            }
            ApplyQueuedFocusChange();
        }

        QueuedToolTip = null;

        ElementUpdateArgs UA = new(BA, true, false, true, Point.Zero, ValidScreenBounds);

        using (UIPerformanceProbe.BeginDesktopPhase("FloatingWindows"))
        {
            ActiveContextMenu?.Update(UA);
            ActiveToolTip?.Update(UA.ChangeHitTestVisible(ActiveToolTip.ParentWindow.IsHitTestVisible));
        }

        var IsWindowOccludedAtMousePos = false;

        //  The walk goes over a copy of Windows (a window opened or closed during the walk does not change it). The copy lives in a list
        //  kept between frames; a nested Update (a window updating its desktop again) finds it in use and takes a list of its own.
        var OwnsUpdateOrderBuffer = !IsUpdateOrderBufferInUse;
        List<MGWindow> OrderedWindows = OwnsUpdateOrderBuffer ? UpdateOrderBuffer : new List<MGWindow>(Windows.Count + 1);
        IsUpdateOrderBufferInUse = true;
        try
        {
            using (UIPerformanceProbe.BeginDesktopPhase("OrderedWindows"))
            {
                FillUpdateOrder(Windows, OrderedWindows);
                OrderedWindows.Insert(0, OverlayWindow);
            }

            using (UIPerformanceProbe.BeginDesktopPhase("WindowUpdates"))
            {
                foreach (var Window in OrderedWindows)
                {
                    var PreviousQueuedToolTip = QueuedToolTip;

                    var IsOverlayWindow = Window == OverlayWindow;
                    var ProcessInputs = FocusInputPolicy.ShouldProcessWindowInputs(IsOverlayWindow, OverlayHost.ActiveOverlay != null, OverlayHost.IsModal);

                    //  Cross-window hover occlusion (option b, decision utilisateur 2026-09-02, documented in Docs/input-architecture.md "Fenetres superposees"):
                    //  tell this window whether a higher window already claimed the mouse position this tick, so it can suppress
                    //  HoveredElement/PressedElement for the occluded position. Keyboard routing (by focus, not z-order) is untouched:
                    //  unlike ProcessInputs above, this does not affect ElementUpdateArgs.IsHitTestVisible.
                    Window.IsOccludedAtMousePos = IsWindowOccludedAtMousePos;

                    Window.Update(ProcessInputs ? UA : UA with { IsHitTestVisible = false });

                    //  Disallow occluded windows from overriding the active ToolTip
                    //  TODO probably also need similar logic in MGWindow.OnBeginUpdateContents in case it has nested window(s)
                    QueuedToolTip = IsWindowOccludedAtMousePos ? PreviousQueuedToolTip : QueuedToolTip;

                    //  The next window that we update is visually occluded at the current mouse position if the current window is being hovered,
                    //  since that means the mouse is hovering a window that is drawn overtop of the next window
                    if (!IsWindowOccludedAtMousePos && Window.VisualState.IsPressedOrHovered)
                    {
                        if (IsOverlayWindow) // When an overlay is being shown, disallow showing of tooltips that belong to windows underneath the overlay
                        {
                            IsWindowOccludedAtMousePos = OverlayHost.ActiveOverlay != null;
                        }
                        else if (!Window.AllowsClickThrough)
                        {
                            IsWindowOccludedAtMousePos = true;
                        }
                        else
                        {
                            //  Since this window DOES allow click-through, validate that at least one opaque element is being hovered
                            var OpaqueHoveredElement = FindFirstOpaqueParent(Window.HoveredElement, true);
                            if (OpaqueHoveredElement != null && OpaqueHoveredElement != Window)
                            {
                                IsWindowOccludedAtMousePos = true;
                            }
                        }
                    }
                }
            }
        }
        finally
        {
            if (OwnsUpdateOrderBuffer)
            {
                //  Release the windows: the list is kept, its content is not.
                OrderedWindows.Clear();
                IsUpdateOrderBufferInUse = false;
            }
        }

        using (UIPerformanceProbe.BeginDesktopPhase("Finalize"))
        {
            ActiveToolTip = QueuedToolTip;
            SanitizeKeyboardFocusState();
            ApplyQueuedFocusChange();
            SanitizeKeyboardFocusState();
            EndUpdate?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Traverses up the visual tree, starting from the given <paramref name="Element"/>, looking for an <see cref="MGElement"/> that is fully opaque (<see cref="MGElement.Opacity"/> >= 1.0f)</summary>
    /// <param name="IncludeSelf">If true, this method may return the input <paramref name="Element"/>. If false, starts checking for valid matches from the input's <see cref="MGElement.Parent"/></param>
    /// <summary>Z-order-aware occlusion for <see cref="MGWindow.IsUnscaledPositionOccluded"/>: true if the active context menu, or a visible
    /// non-click-through desktop window drawn above <paramref name="Window"/> (topmost over non-topmost, then later <see cref="Windows"/>
    /// entries - the same order <see cref="Draw"/> uses), contains the position. Windows absent from <see cref="Windows"/> (e.g. the
    /// overlay window) are only occluded by the context menu. Cost is O(window count) per call; window counts are small.<para/>
    /// <paramref name="Origin"/> is the window whose content is being hit-tested (<paramref name="Window"/> itself, or an auxiliary popup
    /// that delegated to its parent chain). The active context menu covers every window below it but never its own content: the elements
    /// of the menu, of its submenus and of its tooltips - windows whose <see cref="MGWindow.ParentWindow"/> chain reaches the menu - keep
    /// hit-testing against it, otherwise no item of an open context menu could be hovered or clicked.</summary>
    internal bool IsUnscaledPositionOccludedAbove(MGWindow Window, MGWindow Origin, Vector2 UnscaledScreenPosition)
    {
        if (ActiveContextMenu != null && ActiveContextMenu != Window && !IsWindowOrAncestorWindow(ActiveContextMenu, Origin)
            && ActiveContextMenu.OccludesUnscaledPosition(UnscaledScreenPosition))
        {
            return true;
        }

        var WindowIndex = Windows.IndexOf(Window);
        if (WindowIndex < 0)
        {
            return false;
        }

        for (var i = 0; i < Windows.Count; i++)
        {
            var Other = Windows[i];
            if (Other != Window && MGWindow.IsDrawnAbove(Other, i, Window, WindowIndex) && Other.OccludesUnscaledPosition(UnscaledScreenPosition))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True if <paramref name="Candidate"/> is <paramref name="Window"/> itself or one of its <see cref="MGWindow.ParentWindow"/> ancestors.</summary>
    private static bool IsWindowOrAncestorWindow(MGWindow Candidate, MGWindow Window)
    {
        for (var Current = Window; Current != null; Current = Current.ParentWindow)
        {
            if (ReferenceEquals(Current, Candidate))
            {
                return true;
            }
        }

        return false;
    }

    private static MGElement FindFirstOpaqueParent(MGElement Element, bool IncludeSelf)
    {
        var Current = IncludeSelf ? Element : Element?.Parent;
        while (Current != null)
        {
            if (Current.Opacity >= 1f || Current.Opacity.IsAlmostEqual(1f))
            {
                return Current;
            }
            else
            {
                Current = Current.Parent;
            }
        }
        return null;
    }

    /// <summary>
    /// Lays out, now, every window whose layout is invalid: the overlay window and the root windows, with their modal and nested windows.
    /// Processes no input and runs no animation. For a host that changes elements after <see cref="Update"/> and draws next: without this
    /// call, <see cref="Draw(IUIDrawTransaction, float)"/> draws those elements at the layout of the last update (ADR-0043).
    /// A window laid out here is valid at the next <see cref="Update"/>, which does not lay it out again, and computes its hovered element
    /// again as if that update had laid it out. Allocates nothing.
    /// </summary>
    public void ValidateLayout()
    {
        OverlayWindow.ValidateLayout();
        for (var i = 0; i < Windows.Count; i++)
        {
            Windows[i].ValidateLayout();
        }
    }

    public void Draw(IUIDrawTransaction DT, float Opacity = 1.0f)
    {
        DrawBaseArgs BA = new(Runtime.UpdateArgs.TotalElapsed, DT, Opacity);
        ElementDrawArgs DA = new(BA, new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);

        var ScreenBounds = ValidScreenBounds;
        if (!BA.DT.CurrentSettings.UsesScissorTest || !BA.DT.CurrentClipBounds.HasValue || ScreenBounds.Intersects(BA.DT.CurrentClipBounds.Value))
        {
            using (BA.DT.PushRectangleClip(ScreenBounds, true))
            {
                //  Same copy rule as Update: the walk goes over a kept list, a nested Draw takes a list of its own.
                var OwnsDrawOrderBuffer = !IsDrawOrderBufferInUse;
                List<MGWindow> DrawOrder = OwnsDrawOrderBuffer ? DrawOrderBuffer : new List<MGWindow>(Windows.Count);
                IsDrawOrderBufferInUse = true;
                try
                {
                    FillDrawOrder(Windows, DrawOrder);
                    for (var i = 0; i < DrawOrder.Count; i++)
                    {
                        DrawOrder[i].Draw(DA);
                    }
                }
                finally
                {
                    if (OwnsDrawOrderBuffer)
                    {
                        DrawOrder.Clear();
                        IsDrawOrderBufferInUse = false;
                    }
                }

                if (OverlayHost.ActiveOverlay != null)
                {
                    OverlayWindow.Draw(DA);
                }

                //  The ToolTip only takes priority if it is a ToolTip belonging to the current ContextMenu
                if (ActiveToolTip != null && ActiveContextMenu != null && ActiveToolTip.ParentWindow == ActiveContextMenu)
                {
                    ActiveContextMenu?.Draw(DA);
                    ActiveToolTip?.DrawAtDefaultPosition(DA);
                }
                else
                {
                    ActiveToolTip?.DrawAtDefaultPosition(DA);
                    ActiveContextMenu?.Draw(DA);
                }

                //  Y8: a popup sitting in its exiting slot keeps being drawn (never updated: it takes no input, see HandleOutgoingToolTip
                //  / HandleOutgoingContextMenu) until its run ends, on top of everything above.
                State.ExitingContextMenu?.Draw(DA);
                State.ExitingToolTip?.DrawAtFrozenPosition(DA, State.ExitingToolTipDrawPosition);
            }
        }
    }

    //  Kept: DrawSettings.Default builds a new object at each read, which a draw without settings would do at every frame.
    private readonly DrawSettings DefaultDrawSettings = DrawSettings.Default;

    /// <param name="InitialDrawSettings">If null, uses settings equal to <see cref="DrawSettings.Default"/>, kept by this desktop.</param>
    public void Draw(float Opacity = 1.0f, DrawSettings InitialDrawSettings = null)
    {
        using (var DT = Runtime.BeginDrawTransaction(InitialDrawSettings ?? DefaultDrawSettings, false))
        {
            Draw(DT, Opacity);
        }
    }
}