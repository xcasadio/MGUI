using Microsoft.Xna.Framework;
using MonoGame.Extended;
using MGUI.Shared.Helpers;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using MGUI.Core.UI.Styling;

namespace MGUI.Core.UI.Containers;

/// <summary>Represents an <see cref="MGElement"/> that is capable of hosting one or more child <see cref="MGElement"/>s as its content.</summary>
public abstract partial class MGContentHost : MGElement
{
    protected override void AddComponent(MGComponentBase Component)
    {
        base.AddComponent(Component);
        InvokeContentAdded(Component.BaseElement);
    }

    /// <summary>ADR-0015 decision 4: a component is announced on both sides, mirroring <see cref="AddComponent(MGComponentBase)"/>.</summary>
    protected override bool RemoveComponent(MGComponentBase Component)
    {
        bool removed = base.RemoveComponent(Component);
        if (removed)
        {
            InvokeContentRemoved(Component.BaseElement);
        }
        return removed;
    }

    public abstract override IEnumerable<MGElement> GetChildren();
    protected abstract override Thickness UpdateContentMeasurement(Size AvailableSize);
    protected abstract override void UpdateContentLayout(Rectangle Bounds);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _CanChangeContent = true;
    /// <summary>If false, attempting to add or remove children to this <see cref="MGContentHost"/> will throw an exception.<para/>
    /// This is typically only false in rare cases where a control has built-in logic to micro-manage its children,<br/>
    /// such as the <see cref="MGTabControl"/>'s <see cref="MGTabControl.HeadersPanelElement"/>, or the <see cref="MGSingleContentHost.Content"/> of a <see cref="MGComboBox{TItemType}"/> 
    /// (which is derived from <see cref="MGComboBox{TItemType}.SelectedItemTemplate"/>)</summary>
    public bool CanChangeContent
    {
        get => _CanChangeContent;
        internal set
        {
            if (_CanChangeContent != value)
            {
                _CanChangeContent = value;
                NotifyPropertyChanged(nameof(CanChangeContent));
            }
        }
    }

    internal IDisposable AllowChangingContentTemporarily()
        => new TemporaryChange<bool>(CanChangeContent, true, x => CanChangeContent = x);

    /// <summary>Enumerates every element of <paramref name="element"/>'s subtree except <paramref name="element"/> itself,
    /// including components (ADR-0015 decision 5). <see cref="MGElement.TraverseVisualTree"/>'s default preorder traversal
    /// with <c>IncludeSelf: true</c> yields <paramref name="element"/> first, so skipping it here is exact.</summary>
    private static IEnumerable<MGElement> EnumerateHostedSubtree(MGElement element)
        => element.TraverseVisualTree(true, true, false, false).Skip(1);

    /// <summary>Invoked when a child element is added directly to this <see cref="MGContentHost"/>.<br/>
    /// (I.E. an immediate child is added)<para/>See also: <see cref="OnNestedContentAdded"/></summary>
    public event EventHandler<MGElement> OnContentAdded;
    protected void InvokeContentAdded(MGElement Element)
    {
        if (Element != null)
        {
            OnContentAdded?.Invoke(this, Element);
            OnDirectOrNestedContentAdded?.Invoke(this, Element);

            // ADR-0015 decision 5: the attached element's own components are part of the tree it brings in, and were
            // skipped by IncludeSelf:false. Element itself is skipped here since it was already announced just above.
            foreach (var Nested in EnumerateHostedSubtree(Element))
            {
                InvokeNestedContentAdded(this, Nested);
            }

            if (Element is MGContentHost ContentHost)
            {
                ContentHost.OnContentAdded += InvokeNestedContentAdded;
                ContentHost.OnNestedContentAdded += InvokeNestedContentAdded;
                ContentHost.OnContentRemoved += InvokeNestedContentRemoved;
                ContentHost.OnNestedContentRemoved += InvokeNestedContentRemoved;
            }
        }
    }

    public event EventHandler<MGElement> OnNestedContentAdded;
    private void InvokeNestedContentAdded(object sender, MGElement Element)
    {
        if (Element != null)
        {
            OnNestedContentAdded?.Invoke(this, Element);
            OnDirectOrNestedContentAdded?.Invoke(this, Element);
        }
    }

    /// <summary>Invoked after either <see cref="OnContentAdded"/> or <see cref="OnNestedContentAdded"/> are invoked.</summary>
    public event EventHandler<MGElement> OnDirectOrNestedContentAdded;

    /// <summary>Invoked when a child element is removed directly from this <see cref="MGContentHost"/>.<br/>
    /// (I.E. an immediate child is removed)<para/>See also: <see cref="OnNestedContentRemoved"/></summary>
    public event EventHandler<MGElement> OnContentRemoved;
    protected void InvokeContentRemoved(MGElement Element)
    {
        if (Element != null)
        {
            OnContentRemoved?.Invoke(this, Element);
            OnDirectOrNestedContentRemoved?.Invoke(this, Element);

            // ADR-0015 decision 5: mirrors InvokeContentAdded, so a component announced on the way in is also
            // announced on the way out.
            foreach (var Nested in EnumerateHostedSubtree(Element))
            {
                InvokeNestedContentRemoved(this, Nested);
            }

            if (Element is MGContentHost ContentHost)
            {
                ContentHost.OnContentAdded -= InvokeNestedContentAdded;
                ContentHost.OnNestedContentAdded -= InvokeNestedContentAdded;
                ContentHost.OnContentRemoved -= InvokeNestedContentRemoved;
                ContentHost.OnNestedContentRemoved -= InvokeNestedContentRemoved;
            }
        }
    }

    public event EventHandler<MGElement> OnNestedContentRemoved;
    private void InvokeNestedContentRemoved(object sender, MGElement Element)
    {
        if (Element != null)
        {
            OnNestedContentRemoved?.Invoke(this, Element);
            OnDirectOrNestedContentRemoved?.Invoke(this, Element);
        }
    }

    /// <summary>Invoked after either <see cref="OnContentRemoved"/> or <see cref="OnNestedContentRemoved"/> are invoked.</summary>
    public event EventHandler<MGElement> OnDirectOrNestedContentRemoved;

    /// <summary>Only intended to be used by <see cref="MGWindow"/>'s constructor.</summary>
    protected MGContentHost(MGDesktop UI, MGTheme Theme, MGWindow Window, MGElementType ElementType)
        : base(UI, Window, ElementType, Theme) { }

    protected MGContentHost(MGWindow Window, MGElementType ElementType)
        : base(Window, ElementType)
    {

    }

    private int _ContentLayoutSuspensionDepth;
    private bool _ContentLayoutChangedWhileSuspended;

    public IDisposable SuspendContentLayout()
    {
        _ContentLayoutSuspensionDepth++;
        return new ContentLayoutSuspension(this);
    }

    protected void OnContentStructureChanged()
    {
        if (_ContentLayoutSuspensionDepth > 0)
        {
            _ContentLayoutChangedWhileSuspended = true;
            return;
        }

        ApplyContentStructureChanged();
    }

    private void EndContentLayoutSuspension()
    {
        _ContentLayoutSuspensionDepth--;
        if (_ContentLayoutSuspensionDepth > 0 || !_ContentLayoutChangedWhileSuspended)
        {
            return;
        }

        _ContentLayoutChangedWhileSuspended = false;
        ApplyContentStructureChanged();
    }

    private void ApplyContentStructureChanged()
    {
        LayoutChanged(this, true);
        InvalidateVtcCache();
    }

    private sealed class ContentLayoutSuspension : IDisposable
    {
        private MGContentHost _Owner;

        public ContentLayoutSuspension(MGContentHost owner)
        {
            _Owner = owner;
        }

        public void Dispose()
        {
            var owner = _Owner;
            if (owner == null)
            {
                return;
            }

            _Owner = null;
            owner.EndContentLayoutSuspension();
        }
    }

    protected override void DrawContents(ElementDrawArgs DA)
    {
        foreach (var Child in GetChildren())
        {
            Child.Draw(DA);
        }
    }
}

/// <summary>Represents an <see cref="MGElement"/> that is capable of hosting 1 or more <see cref="MGElement"/>s as its content, such as an <see cref="MGStackPanel"/>.</summary>
public abstract partial class MGMultiContentHost : MGContentHost
{
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    protected ObservableCollection<MGElement> _Children { get; }
    public IReadOnlyList<MGElement> Children => _Children;
    public override IEnumerable<MGElement> GetChildren() => _Children;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool HasContent => _Children.Any();
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool HasMultipleChildren => _Children.Count > 1;

    public MGMultiContentHost(MGWindow Window, MGElementType ElementType)
        : base(Window, ElementType)
    {
        using (BeginInitializing())
        {
            _Children = new();

            _Children.CollectionChanged += (sender, e) =>
            {
                if (e.Action is NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace or NotifyCollectionChangedAction.Reset && e.OldItems != null)
                {
                    foreach (MGElement Item in e.OldItems)
                    {
                        Item.SetParent(null);
                        InvokeContentRemoved(Item);
                    }
                }

                if (e.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Replace && e.NewItems != null)
                {
                    foreach (MGElement Item in e.NewItems)
                    {
                        Item.SetParent(this);
                        InvokeContentAdded(Item);
                    }
                }

                OnContentStructureChanged();
                NotifyPropertyChanged(nameof(HasContent));
                NotifyPropertyChanged(nameof(HasMultipleChildren));
            };
        }
    }
}

/// <summary>Represents an <see cref="MGElement"/> that is capable of hosting exactly one child <see cref="MGElement"/> as its content, such as an <see cref="MGBorder"/>.</summary>
public abstract partial class MGSingleContentHost : MGContentHost
{
    public const string ContentPartName = "PART_Content";

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    protected MGElement _Content;
    public MGElement Content { get => _Content; }

    protected virtual void SetContentVirtual(MGElement Value)
    {
        if (_Content != Value)
        {
            if (!CanChangeContent)
            {
                throw new InvalidOperationException($"Cannot set {nameof(MGSingleContentHost)}.{nameof(Content)} while {nameof(CanChangeContent)} is false.");
            }

            if (_Content != null)
            {
                _Content.SetParent(null);
                InvokeContentRemoved(_Content);
            }
            _Content = Value;
            if (_Content != null)
            {
                _Content.SetParent(this);
                RegisterTemplatePart(ContentPartName, _Content);
                InvokeContentAdded(_Content);
            }
            OnContentStructureChanged();
            NotifyPropertyChanged(nameof(Content));
            NotifyPropertyChanged(nameof(HasContent));
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool HasContent => Content != null;

    /// <returns>The <paramref name="Content"/> (for convenience, to chain multiple <see cref="SetContent{THostType}(THostType)"/> calls. Such as:<para/>
    /// <code>new MGBorder(...).SetContent(new MGButton(...)).SetContent(new MGTextBlock(...))</code></returns>
    /// <exception cref="InvalidOperationException"></exception>
    public THostType SetContent<THostType>(THostType Content)
        where THostType : MGSingleContentHost
    {
        SetContentVirtual(Content);
        return Content;
    }

    /// <returns>The <paramref name="Content"/>, casted as an <see cref="MGSingleContentHost"/> or null if the <paramref name="Content"/> is not an <see cref="MGSingleContentHost"/>
    /// (for convenience, to chain multiple <see cref="SetContent(MGElement)"/> calls. Such as:<para/>
    /// <code>new MGBorder(...).SetContent(new MGButton(...)).SetContent(new MGTextBlock(...))</code></returns>
    /// <exception cref="InvalidOperationException"></exception>
    public MGSingleContentHost SetContent(MGElement Content)
    {
        if (Content is MGSingleContentHost SCH)
        {
            return SetContent(SCH);
        }
        else
        {
            SetContentVirtual(Content);
            return null;
        }
    }

    /// <returns>The created <see cref="MGTextBlock"/> that hosts the text <paramref name="Content"/></returns>
    public MGTextBlock SetContent(string Content, Color? Foreground = null, int? FontSize = null)
    {
        MGTextBlock TextBlock = new(SelfOrParentWindow, Content, Foreground, FontSize);
        SetContent(TextBlock);
        return TextBlock;
    }

    /// <summary>Only intended to be used by <see cref="MGWindow"/>'s constructor.</summary>
    protected MGSingleContentHost(MGDesktop UI, MGTheme Theme, MGWindow Window, MGElementType ElementType)
        : base(UI, Theme, Window, ElementType) { }

    protected MGSingleContentHost(MGWindow Window, MGElementType ElementType)
        : base(Window, ElementType)
    {

    }

    public override IEnumerable<MGElement> GetChildren()
    {
        if (Content != null)
        {
            yield return Content;
        }
    }

    protected override Thickness UpdateContentMeasurement(Size AvailableSize)
    {
        if (HasContent)
        {
            Content.UpdateMeasurement(AvailableSize, out _, out var ContentSize, out _, out _);
            return ContentSize;
        }
        else
        {
            return UpdateContentMeasurementBaseImplementation(AvailableSize);
        }
    }

    protected override void UpdateContentLayout(Rectangle Bounds)
    {
        Content?.UpdateLayout(Bounds);
    }
}

/// <summary>Lightweight wrapper class that contains a single <see cref="MGElement"/> as its <see cref="MGSingleContentHost.Content"/></summary>
public class MGContentPresenter : MGSingleContentHost
{
    public MGContentPresenter(MGWindow Window) : this(Window, false) { }

    internal bool SuppressContentAddedAndRemoved { get; }

    /// <param name="SuppressContentAddedAndRemoved">If true, <see cref="MGContentHost.InvokeContentAdded(MGElement)"/> and <see cref="MGContentHost.InvokeContentRemoved(MGElement)"/> will
    /// not be invoked when setting the <see cref="MGSingleContentHost.Content"/><br/>In 99% of cases this should be false.</param>
    internal MGContentPresenter(MGWindow Window, bool SuppressContentAddedAndRemoved)
        : base(Window, MGElementType.ContentPresenter)
    {
        this.SuppressContentAddedAndRemoved = SuppressContentAddedAndRemoved;
    }

    protected override void SetContentVirtual(MGElement Value)
    {
        if (_Content != Value)
        {
            if (!CanChangeContent)
            {
                throw new InvalidOperationException($"Cannot set {nameof(MGSingleContentHost)}.{nameof(Content)} while {nameof(CanChangeContent)} is false.");
            }

            if (_Content != null)
            {
                _Content.SetParent(null);
                if (!SuppressContentAddedAndRemoved)
                {
                    InvokeContentRemoved(_Content);
                }
            }
            _Content = Value;
            if (_Content != null)
            {
                _Content.SetParent(this);
                RegisterTemplatePart(ContentPartName, _Content);
                if (!SuppressContentAddedAndRemoved)
                {
                    InvokeContentAdded(_Content);
                }
            }
            OnContentStructureChanged();
            NotifyPropertyChanged(nameof(Content));
            NotifyPropertyChanged(nameof(HasContent));
        }
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds) { }
}

/// <summary>A wrapper element that displays a <see cref="Header"/> at a given <see cref="HeaderPosition"/> in addition to the <see cref="MGSingleContentHost.Content"/></summary>
public class MGHeaderedContentPresenter : MGSingleContentHost
{
    public const string HeaderPresenterPartName = "PART_HeaderPresenter";

    public MGElement Header
    {
        get => HeaderPresenter.Content;
        set
        {
            if (HeaderPresenter.Content != value)
            {
                var Previous = Header;

                if (HeaderChanging != null)
                {
                    CancelEventArgs<MGElement> CancelArgs = new(value);
                    HeaderChanging(this, CancelArgs);
                    if (CancelArgs.Cancel)
                    {
                        return;
                    }
                }

                HeaderPresenter.SetContent(value);
                NotifyPropertyChanged(nameof(Header));

                HeaderChanged?.Invoke(this, new(Previous, Header));
            }
        }
    }

    /// <summary>Invoked just before <see cref="Header"/>'s value changes. The parameter is the new value that it is about to be set to. Allows cancellation.</summary>
    public event EventHandler<CancelEventArgs<MGElement>> HeaderChanging;
    /// <summary>Invoked just after <see cref="Header"/>'s value has changed.</summary>
    public event EventHandler<EventArgs<MGElement>> HeaderChanged;

    private Dock _HeaderPosition;
    public Dock HeaderPosition
    {
        get => _HeaderPosition;
        set => SetHeaderPosition(value, false);
    }

    private void SetHeaderPosition(Dock Value, bool IsInitializing)
    {
        if (_HeaderPosition != Value || IsInitializing)
        {
            var Previous = HeaderPosition;

            if (HeaderPositionChanging != null)
            {
                CancelEventArgs<Dock> CancelArgs = new(Value);
                HeaderPositionChanging(this, CancelArgs);
                if (CancelArgs.Cancel)
                {
                    return;
                }
            }

            _HeaderPosition = Value;

            switch (HeaderPosition)
            {
                case Dock.Left:
                    HeaderPresenterComponent.IsWidthSharedWithContent = false;
                    HeaderPresenterComponent.IsHeightSharedWithContent = true;
                    HeaderPresenterComponent.ConsumesLeftSpace = true;
                    HeaderPresenterComponent.ConsumesTopSpace = true;
                    HeaderPresenterComponent.ConsumesRightSpace = false;
                    HeaderPresenterComponent.ConsumesBottomSpace = false;
                    break;
                case Dock.Top:
                    HeaderPresenterComponent.IsWidthSharedWithContent = true;
                    HeaderPresenterComponent.IsHeightSharedWithContent = false;
                    HeaderPresenterComponent.ConsumesLeftSpace = true;
                    HeaderPresenterComponent.ConsumesTopSpace = true;
                    HeaderPresenterComponent.ConsumesRightSpace = false;
                    HeaderPresenterComponent.ConsumesBottomSpace = false;
                    break;
                case Dock.Right:
                    HeaderPresenterComponent.IsWidthSharedWithContent = false;
                    HeaderPresenterComponent.IsHeightSharedWithContent = true;
                    HeaderPresenterComponent.ConsumesLeftSpace = false;
                    HeaderPresenterComponent.ConsumesTopSpace = true;
                    HeaderPresenterComponent.ConsumesRightSpace = true;
                    HeaderPresenterComponent.ConsumesBottomSpace = false;
                    break;
                case Dock.Bottom:
                    HeaderPresenterComponent.IsWidthSharedWithContent = true;
                    HeaderPresenterComponent.IsHeightSharedWithContent = false;
                    HeaderPresenterComponent.ConsumesLeftSpace = true;
                    HeaderPresenterComponent.ConsumesTopSpace = false;
                    HeaderPresenterComponent.ConsumesRightSpace = false;
                    HeaderPresenterComponent.ConsumesBottomSpace = true;
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(Dock)}: {HeaderPosition}");
            }

            UpdateHeaderMargin();
            LayoutChanged(this, true);
            NotifyPropertyChanged(nameof(HeaderPosition));

            HeaderPositionChanged?.Invoke(this, new(Previous, HeaderPosition));
        }
    }

    /// <summary>Invoked just before <see cref="HeaderPosition"/>'s value changes. The parameter is the new value that it is about to be set to. Allows cancellation.</summary>
    public event EventHandler<CancelEventArgs<Dock>> HeaderPositionChanging;
    /// <summary>Invoked just after <see cref="HeaderPosition"/>'s value has changed.</summary>
    public event EventHandler<EventArgs<Dock>> HeaderPositionChanged;

    public const int DefaultSpacing = 5;

    private int _Spacing;
    /// <summary>Empty space, in pixels, between the <see cref="Header"/> and <see cref="MGSingleContentHost.Content"/>.<para/>
    /// Default value: <see cref="DefaultSpacing"/></summary>
    public int Spacing
    {
        get => _Spacing;
        set
        {
            if (_Spacing != value)
            {
                _Spacing = value;
                UpdateHeaderMargin();
                NotifyPropertyChanged(nameof(Spacing));
            }
        }
    }

    private void UpdateHeaderMargin()
    {
        Thickness headerMargin = HeaderPosition switch
        {
            Dock.Left => new(0, 0, Spacing, 0),
            Dock.Top => new(0, 0, 0, Spacing),
            Dock.Right => new(Spacing, 0, 0, 0),
            Dock.Bottom => new(0, Spacing, 0, 0),
            _ => throw new NotImplementedException($"Unrecognized {nameof(Dock)}: {HeaderPosition}")
        };
        HeaderPresenter.SetMargin(headerMargin, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
    }

    public MGComponent<MGContentPresenter> HeaderPresenterComponent { get; }
    public MGContentPresenter HeaderPresenter { get; }

    public MGHeaderedContentPresenter(MGWindow Window, MGElement Header = null, MGElement Content = null)
        : this(Window, MGElementType.HeaderedContentPresenter, Header, Content) { }
    protected MGHeaderedContentPresenter(MGWindow Window, MGElementType ElementType, MGElement Header = null, MGElement Content = null)
        : base(Window, ElementType)
    {
        using (BeginInitializing())
        {
            HeaderPresenter = new(Window);
            HeaderPresenter.HorizontalAlignment = HorizontalAlignment.Center;
            HeaderPresenter.VerticalAlignment = VerticalAlignment.Center;
            RegisterTemplatePart(HeaderPresenterPartName, HeaderPresenter);
            HeaderPresenterComponent = new(HeaderPresenter, false, false, false, false, false, false, false,
                (AvailableBounds, ComponentSize) => HeaderPosition switch
                {
                    Dock.Left => ApplyAlignment(AvailableBounds, HorizontalAlignment.Left, VerticalAlignment.Stretch, ComponentSize.Size),
                    Dock.Top => ApplyAlignment(AvailableBounds, HorizontalAlignment.Stretch, VerticalAlignment.Top, ComponentSize.Size),
                    Dock.Right => ApplyAlignment(AvailableBounds, HorizontalAlignment.Right, VerticalAlignment.Stretch, ComponentSize.Size),
                    Dock.Bottom => ApplyAlignment(AvailableBounds, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, ComponentSize.Size),
                    _ => throw new NotImplementedException($"Unrecognized {nameof(Dock)}: {HeaderPosition}")
                });
            AddComponent(HeaderPresenterComponent);

            SetHeaderPosition(Dock.Left, true);

            Spacing = DefaultSpacing;

            this.Header = Header;
            SetContent(Content);
        }
    }
}

//  How a content host draws its children (kept apart from the declarations above, whose line numbers other tests pin).
public abstract partial class MGContentHost
{
    //  Whether a host type draws its children without going through GetChildren(), by runtime type: true when the type does not override
    //  GetChildren() below the base host that implements it (MGSingleContentHost or MGMultiContentHost), so that the children that GetChildren() would
    //  enumerate are exactly the ones the base host holds. The answer is looked up once per host instance (at its first draw) and read from a field after.
    //  The type is held weakly: a host type that a plugin declares does not keep the plugin loaded.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Type, object> DrawsChildrenDirectlyByType = new();

    internal static bool DrawsChildrenDirectly(Type hostType, Type baseHostType)
    {
        if (!DrawsChildrenDirectlyByType.TryGetValue(hostType, out var drawsDirectly))
        {
            drawsDirectly = hostType.GetMethod(nameof(GetChildren), Type.EmptyTypes)?.DeclaringType == baseHostType;
            DrawsChildrenDirectlyByType.TryAdd(hostType, drawsDirectly);
        }

        return (bool)drawsDirectly;
    }
}

public abstract partial class MGSingleContentHost
{
    private bool? _DrawsChildrenDirectly;

    //  The children of the host as GetVisualTreeChildren gives them (the content, or nothing), kept between calls. The base implementation copies the iterator of GetChildren() into a new
    //  list at each call for the (true, true) arguments, which is what a layout invalidation of a whole subtree (IsSelected) asks of every element of the subtree. The kept list holds what the
    //  content is now, or it is replaced: it is compared with Content at each call, so that nothing has to tell this host that its content changed, and a list that was returned is never changed.
    private List<MGElement> _KeptVisualTreeChildren;

    internal override void AddChildrenTo(List<MGElement> buffer)
    {
        //  A host that overrides GetChildren() has children that this class does not know.
        _DrawsChildrenDirectly ??= DrawsChildrenDirectly(GetType(), typeof(MGSingleContentHost));
        if (!_DrawsChildrenDirectly.Value)
        {
            base.AddChildrenTo(buffer);
        }
        else if (Content != null)
        {
            buffer.Add(Content);
        }
    }

    /// <inheritdoc/>
    public override IReadOnlyList<MGElement> GetVisualTreeChildren(bool IncludeInactive, bool includeActive)
    {
        if (!includeActive)
        {
            return base.GetVisualTreeChildren(IncludeInactive, includeActive);
        }

        //  A host that overrides GetChildren() has children that this class does not know: the base implementation gives them.
        _DrawsChildrenDirectly ??= DrawsChildrenDirectly(GetType(), typeof(MGSingleContentHost));
        if (!_DrawsChildrenDirectly.Value)
        {
            return base.GetVisualTreeChildren(IncludeInactive, includeActive);
        }

        var content = Content;
        var kept = _KeptVisualTreeChildren;
        if (kept == null || (content == null ? kept.Count != 0 : (kept.Count != 1 || !ReferenceEquals(kept[0], content))))
        {
            kept = new List<MGElement>(1);
            if (content != null)
            {
                kept.Add(content);
            }

            _KeptVisualTreeChildren = kept;
        }

        return kept;
    }

    /// <summary>Draws the content. A host that does not override <see cref="GetChildren"/> draws <see cref="Content"/> directly (what the iterator of
    /// <see cref="GetChildren"/> would yield), which allocates nothing.</summary>
    protected override void DrawContents(ElementDrawArgs DA)
    {
        _DrawsChildrenDirectly ??= DrawsChildrenDirectly(GetType(), typeof(MGSingleContentHost));
        if (_DrawsChildrenDirectly.Value)
        {
            if (Content != null)
            {
                Content.Draw(DA);
            }
        }
        else
        {
            base.DrawContents(DA);
        }
    }
}

public abstract partial class MGMultiContentHost
{
    private bool? _DrawsChildrenDirectly;

    /// <summary>Draws the children in order. A host that does not override <see cref="GetChildren"/> is walked by index, reading the count at each step,
    /// which allocates nothing; a child that adds or removes children of this host while it is drawn no longer makes the walk throw
    /// (the enumerator of the collection did): the walk goes on from the next index of the changed collection.</summary>
    internal override void AddChildrenTo(List<MGElement> buffer)
    {
        _DrawsChildrenDirectly ??= DrawsChildrenDirectly(GetType(), typeof(MGMultiContentHost));
        if (!_DrawsChildrenDirectly.Value)
        {
            base.AddChildrenTo(buffer);
            return;
        }

        for (var i = 0; i < _Children.Count; i++)
        {
            buffer.Add(_Children[i]);
        }
    }

    protected override void DrawContents(ElementDrawArgs DA)
    {
        _DrawsChildrenDirectly ??= DrawsChildrenDirectly(GetType(), typeof(MGMultiContentHost));
        if (_DrawsChildrenDirectly.Value)
        {
            for (var i = 0; i < _Children.Count; i++)
            {
                _Children[i].Draw(DA);
            }
        }
        else
        {
            base.DrawContents(DA);
        }
    }
}
