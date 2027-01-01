using MGUI.Shared.Input.GamePad;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Core.UI.Navigation;

public class UIFocusNavigationService
{
    private sealed class FocusScopeEntry
    {
        public MGElement ScopeRoot { get; }
        public MGElement RestoreFocusTarget { get; set; }
        public bool WasFocusShown { get; set; }

        public FocusScopeEntry(MGElement scopeRoot, MGElement restoreFocusTarget, bool wasFocusShown)
        {
            ScopeRoot = scopeRoot;
            RestoreFocusTarget = restoreFocusTarget;
            WasFocusShown = wasFocusShown;
        }
    }

    private static readonly GamePadButton[] GamePadNavigationButtons = new[]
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

    private MGDesktop Desktop { get; }
    private List<FocusScopeEntry> FocusScopes { get; } = new();

    public UIFocusNavigationService(MGDesktop desktop)
    {
        Desktop = desktop ?? throw new ArgumentNullException(nameof(desktop));
    }

    internal void PushFocusScope(MGElement scopeRoot, MGElement restoreFocusTarget = null)
    {
        if (scopeRoot == null)
        {
            return;
        }

        var existingIndex = FocusScopes.FindLastIndex(x => x.ScopeRoot == scopeRoot);
        if (existingIndex >= 0)
        {
            var existingEntry = FocusScopes[existingIndex];
            FocusScopes.RemoveAt(existingIndex);
            if (restoreFocusTarget != null)
            {
                existingEntry.RestoreFocusTarget = restoreFocusTarget;
                existingEntry.WasFocusShown = Desktop.IsFocusShown;
            }

            FocusScopes.Add(existingEntry);
            return;
        }

        FocusScopes.Add(new(scopeRoot, restoreFocusTarget ?? Desktop.FocusedKeyboardHandler, Desktop.IsFocusShown));
    }

    internal void PopFocusScope(MGElement scopeRoot)
    {
        if (scopeRoot == null)
        {
            return;
        }

        var existingIndex = FocusScopes.FindLastIndex(x => x.ScopeRoot == scopeRoot);
        if (existingIndex < 0)
        {
            return;
        }

        var wasActiveScope = existingIndex == FocusScopes.Count - 1;
        var entry = FocusScopes[existingIndex];
        FocusScopes.RemoveAt(existingIndex);

        //  A submenu that closes just before this scope has asked for the focus on a row of it: that row goes away too.
        var focusTarget = Desktop.QueuedFocusedKeyboardHandler ?? Desktop.FocusedKeyboardHandler;
        if (!wasActiveScope || (focusTarget != null && !IsWithinFocusScope(scopeRoot, focusTarget, current => current.Parent)))
        {
            return;
        }

        if (IsNavigationTarget(entry.RestoreFocusTarget))
        {
            Desktop.QueueFocus(entry.RestoreFocusTarget, KeyboardFocusSource.Pointer, entry.WasFocusShown);
        }
        else
        {
            //  Nothing to give the focus back to: what closed does not keep it, or the next confirm would run it again.
            Desktop.ClearQueuedFocusedKeyboardHandler();
            if (Desktop.FocusedKeyboardHandler != null)
            {
                Desktop.ClearFocusedKeyboardHandler();
            }
        }
    }

    public IReadOnlyList<MGElement> GetFocusableElements()
        => GetFocusableElements(GetNavigationRoot());

    public bool MoveFocusNext()
        => MoveFocusNext(KeyboardFocusSource.Keyboard);

    public bool MoveFocusNext(KeyboardFocusSource source)
    {
        var focusableElements = GetFocusableElements();
        var anchor = Desktop.FocusedKeyboardHandler ?? GetHoveredNavigationTarget();
        if (anchor == null)
        {
            var autoFocusTarget = ResolveAutoFocusTarget(GetNavigationRoot(), true);
            if (!IsNavigationTarget(autoFocusTarget))
            {
                return false;
            }

            autoFocusTarget.Focus(source);
            return true;
        }

        var currentIndex = focusableElements.Select((element, index) => new { element, index }).FirstOrDefault(x => x.element == anchor)?.index ?? -1;
        var nextIndex = MGDesktop.GetWrappedFocusIndex(focusableElements.Count, currentIndex, true);
        if (nextIndex < 0)
        {
            return false;
        }

        focusableElements[nextIndex].Focus(source);
        return true;
    }

    public bool MoveFocusPrevious()
        => MoveFocusPrevious(KeyboardFocusSource.Keyboard);

    public bool MoveFocusPrevious(KeyboardFocusSource source)
    {
        var focusableElements = GetFocusableElements();
        var anchor = Desktop.FocusedKeyboardHandler ?? GetHoveredNavigationTarget();
        if (anchor == null)
        {
            var autoFocusTarget = ResolveAutoFocusTarget(GetNavigationRoot(), true);
            if (!IsNavigationTarget(autoFocusTarget))
            {
                return false;
            }

            autoFocusTarget.Focus(source);
            return true;
        }

        var currentIndex = focusableElements.Select((element, index) => new { element, index }).FirstOrDefault(x => x.element == anchor)?.index ?? -1;
        var nextIndex = MGDesktop.GetWrappedFocusIndex(focusableElements.Count, currentIndex, false);
        if (nextIndex < 0)
        {
            return false;
        }

        focusableElements[nextIndex].Focus(source);
        return true;
    }

    public bool NavigateTo(NavigationDirection direction)
        => NavigateTo(direction, KeyboardFocusSource.Keyboard);

    public bool NavigateTo(NavigationDirection direction, KeyboardFocusSource source)
    {
        var focusedElement = Desktop.FocusedKeyboardHandler ?? GetHoveredNavigationTarget();
        if (focusedElement == null)
        {
            var autoFocusTarget = ResolveAutoFocusTarget(GetNavigationRoot(), true);
            if (!IsNavigationTarget(autoFocusTarget))
            {
                return false;
            }

            autoFocusTarget.Focus(source);
            return true;
        }

        if (focusedElement.NavigationNeighbors.TryGetValue(direction, out var explicitNeighbor) && Desktop.IsDirectionalNavigationTarget(explicitNeighbor))
        {
            FocusByDirection(explicitNeighbor, source);
            return true;
        }

        var candidates = GetDirectionalNavigationTargets().Where(x => x != focusedElement).ToList();
        var target = FindDirectionalTarget(focusedElement, candidates, direction);
        if (target == null)
        {
            if (Desktop.FocusedKeyboardHandler == null && IsNavigationTarget(focusedElement) && focusedElement.IsHovered)
            {
                focusedElement.Focus(source);
                return true;
            }

            return false;
        }

        FocusByDirection(target, source);
        return true;
    }

    private void FocusByDirection(MGElement target, KeyboardFocusSource source)
    {
        Desktop.IsQueuingDirectionalMove = true;
        try
        {
            target.Focus(source);
        }
        finally
        {
            Desktop.IsQueuingDirectionalMove = false;
        }
    }

    /// <summary>The elements the arrow keys and the gamepad can reach: those of <see cref="GetFocusableElements()"/>, and those that
    /// only the scrolling of an <see cref="MGScrollViewer"/> hides, in the same order as if they were in view.</summary>
    public IReadOnlyList<MGElement> GetDirectionalNavigationTargets()
    {
        var targets = new List<MGElement>();
        CollectNavigationTargets(GetNavigationRoot(), targets);
        return targets
            .Distinct()
            .OrderBy(x => x.TabIndex)
            .ThenBy(x => MGDesktop.GetNavigationBounds(x).Top)
            .ThenBy(x => MGDesktop.GetNavigationBounds(x).Left)
            .ToList();
    }

    /// <summary>The element a directional move goes to. Going up or down from the content of a viewer that scrolls, the elements of
    /// that content come first, those out of view included, then those of the viewer around it, and so on. Otherwise, and when none
    /// is left there, only what is in view is considered (ADR-0056).</summary>
    private static MGElement FindDirectionalTarget(MGElement focusedElement, List<MGElement> candidates, NavigationDirection direction)
    {
        var currentBounds = MGDesktop.GetNavigationBounds(focusedElement);
        if (direction is NavigationDirection.Up or NavigationDirection.Down)
        {
            for (var current = focusedElement.Parent; current != null; current = current.Parent)
            {
                if (current is MGScrollViewer { MaxVerticalOffset: > 0 } viewer && viewer.HasContent
                    && viewer.Content.IsSelfOrAncestorOf(focusedElement)
                    && Find(candidates.Where(x => viewer.Content.IsSelfOrAncestorOf(x)).ToList()) is { } inContent)
                {
                    return inContent;
                }
            }
        }

        return Find(candidates.Where(x => !MGDesktop.IsScrolledOutOfView(x)).ToList());

        MGElement Find(List<MGElement> elements)
        {
            var index = MGDesktop.FindDirectionalNavigationTarget(currentBounds, elements.Select(MGDesktop.GetNavigationBounds).ToList(), direction);
            return index < 0 ? null : elements[index];
        }
    }

    /// <summary>An element out of view is not activated: the press only scrolls it back into view (ADR-0056).</summary>
    private bool TryBringFocusBackIntoView(UINavigationAction action)
    {
        var focused = Desktop.FocusedKeyboardHandler;
        if (action is not (UINavigationAction.Submit or UINavigationAction.OpenContext)
            || !Desktop.CanElementReceiveKeyboardInput(focused) || !MGDesktop.IsScrolledOutOfView(focused))
        {
            return false;
        }

        MGDesktop.EnsureFocusedElementVisible(focused, true);
        return true;
    }

    internal bool TryDispatchNavigationAction(BaseKeyPressedEventArgs e)
    {
        if (e.IsHandled)
        {
            return false;
        }

        var focusedElement = Desktop.CanElementActOnKeyboardInput(Desktop.FocusedKeyboardHandler)
            ? Desktop.FocusedKeyboardHandler
            : null;
        var shouldPreserveTextEntryKey = ShouldPreserveTextEntryKey(e.Key);
        if (!FocusInputPolicy.TryGetNavigationAction(e.Key, e.Tracker.IsShiftDown, e.Tracker.IsControlDown, focusedElement is ITextEntryHost, shouldPreserveTextEntryKey, out var action))
        {
            return false;
        }

        if (TryDispatchNavigationAction(action, KeyboardFocusSource.Keyboard, out var handledBy))
        {
            e.SetHandledBy(handledBy, false);
            return true;
        }

        return false;
    }

    internal bool TryDispatchNavigationAction(UINavigationAction action, KeyboardFocusSource source)
        => TryDispatchNavigationAction(action, source, out _);

    /// <summary>Semantic-path entry point: applies the same text-entry key preservation guard as the raw
    /// keyboard path (<see cref="TryDispatchNavigationAction(BaseKeyPressedEventArgs)"/>) before dispatching,
    /// so a key that a focused <see cref="MGTextBox"/> reserves for editing (e.g. arrow keys, Tab when
    /// <c>AcceptsTab</c>) is never reinterpreted as navigation on either path.</summary>
    /// <param name="isRepeat">True for the repeat of a press that is still held.</param>
    internal bool TryDispatchNavigationAction(UINavigationAction action, KeyboardFocusSource source, Keys? key, bool isRepeat = false)
    {
        if (ShouldPreserveTextEntryKey(key))
        {
            return false;
        }

        if (IsRepeatToIgnore(ActionPresses, action, action, isRepeat))
        {
            return TryConsumeRepeat();
        }

        return TryDispatchNavigationAction(action, source, out _);
    }

    internal bool TryDispatchNavigationAction(UINavigationAction action, KeyboardFocusSource source, out IKeyboardHandlerHost handledBy)
    {
        if (HasPressOnlyGivenTheFocus(action) || TryBringFocusBackIntoView(action))
        {
            Desktop.HasHandledNavigationInput = true;
            handledBy = Desktop;
            return true;
        }

        var focusedElement = Desktop.CanElementActOnKeyboardInput(Desktop.FocusedKeyboardHandler)
            ? Desktop.FocusedKeyboardHandler
            : null;

        var tryHandleFocusedAction = focusedElement == null ? null : new Func<UINavigationAction, bool>(actionToHandle => focusedElement.TryHandleNavigationAction(actionToHandle));
        if (tryHandleFocusedAction?.Invoke(action) == true)
        {
            Desktop.HasHandledNavigationInput = true;
            EnsureNavigationTargetVisible(focusedElement);
            handledBy = focusedElement;
            return true;
        }

        if (TryPerformFallbackNavigation(action, source))
        {
            Desktop.HasHandledNavigationInput = true;
            handledBy = Desktop;
            return true;
        }

        handledBy = null;
        return false;
    }

    internal bool TryDispatchGamePadNavigationActions()
    {
        var handledAny = false;
        foreach (var button in GamePadNavigationButtons)
        {
            if (!Desktop.InputTracker.GamePad.WasTriggered(button) || !TryMapGamePadNavigationAction(button, out var action))
            {
                continue;
            }

            if (IsRepeatToIgnore(ButtonPresses, button, action, !Desktop.InputTracker.GamePad.WasPressed(button)))
            {
                handledAny |= TryConsumeRepeat();
                continue;
            }

            if (HasPressOnlyGivenTheFocus(action) || TryBringFocusBackIntoView(action))
            {
                Desktop.HasHandledNavigationInput = true;
                handledAny = true;
                continue;
            }

            var focusedElement = Desktop.CanElementActOnKeyboardInput(Desktop.FocusedKeyboardHandler)
                ? Desktop.FocusedKeyboardHandler
                : null;
            //  No delegate around the call: a closure over focusedElement would be created at the top of every iteration, handled button or not.
            if (focusedElement != null && focusedElement.TryHandleNavigationAction(action))
            {
                EnsureNavigationTargetVisible(focusedElement);
                Desktop.HasHandledNavigationInput = true;
                handledAny = true;
            }
            else if (TryPerformFallbackNavigation(action, KeyboardFocusSource.GamePad))
            {
                Desktop.HasHandledNavigationInput = true;
                handledAny = true;
            }
        }

        return handledAny;
    }

    /// <summary>The element <see cref="QueueAutoFocusIfNeeded"/> chose in the last update, null when it chose none.</summary>
    private MGElement AutoFocusedElement;

    /// <summary>With nothing focused, gives the focus once the keyboard or the gamepad drives the interface: a modifier, a shortcut or a key that goes
    /// up gives none (ADR-0062). Called once, at the start of each update.</summary>
    internal void QueueAutoFocusIfNeeded(bool preferWindowDefault)
    {
        AutoFocusedElement = Desktop.IsNavigating ? QueueAutoFocus(preferWindowDefault) : null;
    }

    /// <summary>True when the focus has just been given for the press that asks for this move or this confirm: the press ends there, as in
    /// <see cref="NavigateTo(NavigationDirection)"/> with nothing focused. It neither moves nor runs a choice the player has not seen (ADR-0062).</summary>
    private bool HasPressOnlyGivenTheFocus(UINavigationAction action)
        => AutoFocusedElement != null && AutoFocusedElement == Desktop.FocusedKeyboardHandler && IsMoveOrConfirm(action);

    private static bool IsMoveOrConfirm(UINavigationAction action)
        => action is UINavigationAction.MoveNext or UINavigationAction.MovePrevious or UINavigationAction.MoveUp or UINavigationAction.MoveDown
            or UINavigationAction.MoveLeft or UINavigationAction.MoveRight or UINavigationAction.Submit;

    /// <summary>What the interface was when a press began. It holds ids, not elements: a closed window is not kept alive.</summary>
    private readonly record struct PressOrigin(string RootId, string FocusedId, bool GaveTheFocus);

    /// <summary>The last press of each gamepad button, and of each action an application sends.</summary>
    private readonly Dictionary<GamePadButton, PressOrigin> ButtonPresses = new();
    private readonly Dictionary<UINavigationAction, PressOrigin> ActionPresses = new();

    /// <summary>True for the repeats of a held press that must do nothing until it is pressed again. A press is only remembered here.<para/>
    /// A move or a confirm whose press found nothing focused neither leaves nor runs the element it marked (ADR-0062). A press belongs to the
    /// window, or the menu, where it began: its repeats do nothing on another one. Those of a confirm belong to the element it ran (ADR-0066).</summary>
    private bool IsRepeatToIgnore<T>(Dictionary<T, PressOrigin> presses, T press, UINavigationAction action, bool isRepeat)
    {
        var focused = Desktop.FocusedKeyboardHandler;
        var rootId = GetNavigationRoot()?.UniqueId;
        if (!isRepeat)
        {
            presses[press] = new(rootId, focused?.UniqueId, IsMoveOrConfirm(action) && (focused == null || focused == AutoFocusedElement));
            return false;
        }

        return presses.TryGetValue(press, out var origin)
               && (origin.GaveTheFocus || origin.RootId != rootId || (action == UINavigationAction.Submit && origin.FocusedId != focused?.UniqueId));
    }

    /// <summary>A repeat that does nothing is still for the interface, once an element has the focus.</summary>
    private bool TryConsumeRepeat()
    {
        if (Desktop.FocusedKeyboardHandler == null)
        {
            return false;
        }

        Desktop.HasHandledNavigationInput = true;
        return true;
    }

    private MGElement QueueAutoFocus(bool preferWindowDefault)
    {
        if (Desktop.ActiveInputMode == UIInputMode.Pointer || Desktop.QueuedFocusedKeyboardHandler != null || Desktop.FocusedKeyboardHandler != null || GetHoveredNavigationTarget() != null)
        {
            return null;
        }

        var target = ResolveAutoFocusTarget(GetNavigationRoot(), preferWindowDefault);
        if (target != null)
        {
            Desktop.QueueFocusedKeyboardHandler(target, KeyboardFocusSource.Programmatic);
        }

        return target;
    }

    internal void NotifyWindowOpened(MGWindow window)
    {
        if (window == null || Desktop.ActiveInputMode == UIInputMode.Pointer)
        {
            return;
        }

        var target = ResolveAutoFocusTarget(window, true);
        if (target != null)
        {
            Desktop.QueueFocusedKeyboardHandler(target, KeyboardFocusSource.Programmatic);
        }
    }

    internal void NotifyWindowClosed(MGWindow window)
    {
        if (window == null)
        {
            return;
        }

        Desktop.State.WindowFocusHistory.Remove(window);

        if (Desktop.QueuedFocusedKeyboardHandler?.SelfOrParentWindow == window)
        {
            Desktop.ClearQueuedFocusedKeyboardHandler();
        }

        //  A window that had the focus leaves it to the one below, even when a shortcut closed it.
        var hadFocus = Desktop.FocusedKeyboardHandler?.SelfOrParentWindow == window;
        if (hadFocus)
        {
            Desktop.ClearFocusedKeyboardHandler();
        }

        if (hadFocus || Desktop.IsNavigating)
        {
            QueueAutoFocus(false);
        }
    }

    private bool TryPerformFallbackNavigation(UINavigationAction action, KeyboardFocusSource source)
        => action switch
        {
            UINavigationAction.MoveNext => MoveFocusNext(source),
            UINavigationAction.MovePrevious => MoveFocusPrevious(source),
            UINavigationAction.MoveUp => NavigateTo(NavigationDirection.Up, source),
            UINavigationAction.MoveDown => NavigateTo(NavigationDirection.Down, source),
            UINavigationAction.MoveLeft => NavigateTo(NavigationDirection.Left, source),
            UINavigationAction.MoveRight => NavigateTo(NavigationDirection.Right, source),
            UINavigationAction.Submit => TryFocusHoveredTarget(source),
            _ => false
        };

    /// <summary>With nothing focused, a confirm gives the focus to the element under the mouse and stops there: the next press runs it, as for the
    /// element the automatic focus chooses when the mouse is over nothing (ADR-0062).<para/>
    /// <see cref="MGWindow.HoveredElement"/> stays while the mouse does not move: an element that a list or a window has covered since then is refused.</summary>
    private bool TryFocusHoveredTarget(KeyboardFocusSource source)
    {
        if (Desktop.FocusedKeyboardHandler != null || GetHoveredNavigationTarget() is not { IsHovered: true } hovered)
        {
            return false;
        }

        hovered.Focus(source);
        return true;
    }

    /// <summary>The single implementation of auto-focus resolution for a root: <see cref="MGDesktop"/> delegates here
    /// rather than keeping its own copy, so the rule cannot drift between the two.</summary>
    internal MGElement ResolveAutoFocusTarget(MGElement root, bool preferWindowDefault)
    {
        if (root is not MGWindow window)
        {
            return GetFirstAutoFocusCandidate(root);
        }

        var defaultFocus = window.DefaultFocusElement;
        var lastFocused = Desktop.State.WindowFocusHistory.TryGetValue(window, out var previousFocus) ? previousFocus : null;
        var firstFocusable = GetFirstAutoFocusCandidate(window);

        defaultFocus = IsNavigationTarget(defaultFocus) && window.IsSelfOrAncestorOf(defaultFocus) ? defaultFocus : null;
        lastFocused = IsNavigationTarget(lastFocused) && window.IsSelfOrAncestorOf(lastFocused) ? lastFocused : null;

        return MGDesktop.ResolveAutoFocusTarget(defaultFocus, lastFocused, firstFocusable, preferWindowDefault);
    }

    /// <summary>The element auto-focus resolution falls back on when neither <see cref="MGWindow.DefaultFocusElement"/>
    /// nor the window's last-focused element applies: the first navigation target that is NOT an
    /// <see cref="ITextEntryHost"/>, and only failing that the first navigation target at all.<para/>
    /// Text entry hosts are deprioritised here and ONLY here. Focusing one captures gameplay input
    /// (<see cref="MGDesktop.ShouldCaptureGameplayInput"/>), so a mere click on a window's empty body - which
    /// <see cref="MGWindow.ActivatesOnClick"/> turns into an auto-focus resolution - must not land in a text box while
    /// another control could take it. Explicit intent still wins: <see cref="MGWindow.DefaultFocusElement"/> and the
    /// window's focus history restore a text entry host normally, and the Tab order
    /// (<see cref="GetFocusableElements(MGElement)"/>) is not filtered at all.</summary>
    private MGElement GetFirstAutoFocusCandidate(MGElement root)
    {
        //  The first element of GetFocusableElements(root) that is not a text entry host, else the first element of it, found in one walk of the tree without building the sorted list
        //  (a click on a window asks for it at every press): the element that comes first in the order of that list is the one with the lowest tab index, then the lowest top, then the lowest
        //  left, and, among equal keys, the one met first in the walk (the sort of the list is stable). An element that the walk meets twice has the same keys both times, so it counts once.
        if (root == null)
        {
            return null;
        }

        MGElement firstNotTextEntry = null;
        MGElement first = null;
        FindFirstAutoFocusCandidates(root, ref first, ref firstNotTextEntry);
        return firstNotTextEntry ?? first;
    }

    private void FindFirstAutoFocusCandidates(MGElement element, ref MGElement first, ref MGElement firstNotTextEntry)
    {
        if (IsNavigationTarget(element))
        {
            if (first == null || PrecedesInTabOrder(element, first))
            {
                first = element;
            }

            if (element is not ITextEntryHost && (firstNotTextEntry == null || PrecedesInTabOrder(element, firstNotTextEntry)))
            {
                firstNotTextEntry = element;
            }
        }

        var children = element.GetVisualTreeChildren(true, true);
        for (var i = 0; i < children.Count; i++)
        {
            FindFirstAutoFocusCandidates(children[i], ref first, ref firstNotTextEntry);
        }
    }

    /// <summary>True when <paramref name="element"/> comes strictly before <paramref name="other"/> in the order of <see cref="GetFocusableElements(MGElement)"/> (tab index, then top, then left).</summary>
    private static bool PrecedesInTabOrder(MGElement element, MGElement other)
    {
        if (element.TabIndex != other.TabIndex)
        {
            return element.TabIndex < other.TabIndex;
        }

        var top = element.ActualLayoutBounds.Top;
        var otherTop = other.ActualLayoutBounds.Top;
        if (top != otherTop)
        {
            return top < otherTop;
        }

        return element.ActualLayoutBounds.Left < other.ActualLayoutBounds.Left;
    }

    /// <summary>The element under the mouse that can take the focus. An open menu keeps the keys: what is outside it does not count.</summary>
    private MGElement GetHoveredNavigationTarget()
    {
        var activeScopeRoot = FocusScopes.LastOrDefault()?.ScopeRoot;
        foreach (var window in Desktop.Windows.Reverse<MGWindow>().OrderByDescending(x => x.IsTopmost))
        {
            var hoveredTarget = GetNearestNavigationTarget(window.HoveredElement);
            if (hoveredTarget != null && activeScopeRoot?.IsSelfOrAncestorOf(hoveredTarget) != false)
            {
                return hoveredTarget;
            }
        }

        return null;
    }

    private MGElement GetNavigationRoot()
    {
        var activeScopeRoot = GetActiveFocusScopeRoot(FocusScopes.Select(x => x.ScopeRoot).ToList());
        MGElement focusedWindowRoot = Desktop.FocusedKeyboardHandler?.SelfOrParentWindow;
        MGElement hoveredWindowRoot = GetHoveredNavigationTarget()?.SelfOrParentWindow;
        MGElement topWindowRoot = Desktop.Windows.Reverse<MGWindow>().OrderByDescending(x => x.IsTopmost).FirstOrDefault();

        return ResolveNavigationRoot(activeScopeRoot, focusedWindowRoot, hoveredWindowRoot, topWindowRoot);
    }

    private MGElement GetNearestNavigationTarget(MGElement element)
    {
        for (var current = element; current != null; current = current.Parent)
        {
            if (IsNavigationTarget(current))
            {
                return current;
            }
        }

        return null;
    }

    private IReadOnlyList<MGElement> GetFocusableElements(MGElement root)
    {
        if (root == null)
        {
            return Array.Empty<MGElement>();
        }

        return root.TraverseVisualTree(true, false, false, false, MGElement.TreeTraversalMode.Preorder)
            .Where(IsNavigationTarget)
            .Distinct()
            .OrderBy(x => x.TabIndex)
            .ThenBy(x => x.ActualLayoutBounds.Top)
            .ThenBy(x => x.ActualLayoutBounds.Left)
            .ToList();
    }

    private void CollectNavigationTargets(MGElement element, List<MGElement> targets)
    {
        if (element == null)
        {
            return;
        }

        if (Desktop.IsDirectionalNavigationTarget(element))
        {
            targets.Add(element);
        }

        var children = element.GetNavigationChildren();
        for (var i = 0; i < children.Count; i++)
        {
            CollectNavigationTargets(children[i], targets);
        }
    }

    private bool IsNavigationTarget(MGElement element)
        => Desktop.IsNavigationTarget(element);

    /// <summary>True when <paramref name="key"/> is a key that the currently focused <see cref="ITextEntryHost"/>
    /// reserves for text editing (per <see cref="ITextEntryHost.ShouldPreserveTextEntryKey(Keys)"/>) and must
    /// therefore never be reinterpreted as UI navigation, on either the raw or the semantic input path.</summary>
    private bool ShouldPreserveTextEntryKey(Keys? key)
    {
        if (key is not Keys keyValue)
        {
            return false;
        }

        var focusedElement = Desktop.CanElementActOnKeyboardInput(Desktop.FocusedKeyboardHandler)
            ? Desktop.FocusedKeyboardHandler
            : null;
        return focusedElement is ITextEntryHost focusedTextEntryHost && focusedTextEntryHost.ShouldPreserveTextEntryKey(keyValue);
    }

    internal static void EnsureNavigationTargetVisible(MGElement focusedElement)
    {
        if (focusedElement is INavigationTargetVisibilityHandler navigationTargetVisibilityHandler)
        {
            navigationTargetVisibilityHandler.EnsureNavigationTargetVisible();
        }
    }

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
}