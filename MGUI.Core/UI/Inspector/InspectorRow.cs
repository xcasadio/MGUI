using Microsoft.Xna.Framework;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Styling;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Mouse;
using MonoGame.Extended;

namespace MGUI.Core.UI.Inspector;

/// <summary>The elements of one node of an <see cref="MGInspector"/>. Category and group rows are a clickable header; property and
/// custom rows are [indent, arrow, label | splitter | value | reset], or [indent, arrow, label | splitter] above [value | reset]
/// on two levels; heading rows are a bold line.</summary>
internal sealed class InspectorRow
{
    private const int RowMinHeight = 22;
    private const char Ellipsis = '\u2026';
    private static readonly UIInvalidationKind LayoutInvalidation = UIInvalidationKind.Measure | UIInvalidationKind.Arrange;

    private readonly MGInspector _Owner;
    private readonly MGTriangleArrowIcon _Arrow;
    private readonly MGBorder _ArrowSlot;
    private readonly MGBorder _ResetSlot;
    private readonly MGElement _LabelArea;
    private readonly MGTextBlock _Label;
    private readonly MGButton _ResetButton;
    private readonly bool _IsHeader;
    private readonly MGDockPanel _Layout;
    private readonly bool _HasLabel;
    private readonly MGToolTip _DescriptionToolTip;
    private MGToolTip _FullNameToolTip;

    private bool _IsEnabled = true;
    private bool _CanReset;
    private bool _IsOverridden;
    private readonly MGTextBlock _ErrorText;
    private string _ErrorMessage;
    private string _PropertyErrorMessage;
    private string _InputErrorMessage;

    public InspectorRow(MGInspector owner, InspectorNode node)
    {
        _Owner = owner;
        Node = node;
        var window = owner.SelfOrParentWindow;
        _IsHeader = node.Kind is InspectorNodeKind.Category or InspectorNodeKind.Group;

        Root = new MGBorder(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Root.SetMargin(new Thickness(0), UIValueResolutionSource.LocalValue(LayoutInvalidation));
        Root.SetPadding(new Thickness(0), UIValueResolutionSource.Default(LayoutInvalidation));
        Root.SetMinHeight(RowMinHeight, UIValueResolutionSource.LocalValue(LayoutInvalidation));

        _Arrow = new MGTriangleArrowIcon(window)
        {
            PreferredWidth = 8,
            PreferredHeight = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = node.IsExpandable ? Visibility.Visible : Visibility.Hidden,
        };

        _ArrowSlot = new MGBorder(window)
        {
            PreferredWidth = MGInspector.ArrowSlotWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _ArrowSlot.SetPadding(new Thickness(0), UIValueResolutionSource.LocalValue(LayoutInvalidation));
        using (_ArrowSlot.AllowChangingContentTemporarily())
        {
            _ArrowSlot.SetContent(_Arrow);
        }

        if (node.IsExpandable && !_IsHeader)
        {
            _ArrowSlot.MouseHandler.LMBPressedInside += ArrowSlot_Pressed;
        }

        //  A display name is shown as written, brackets included: no inline formatting, bold is a property of the text block.
        _Label = new MGTextBlock(window, node.DisplayName, null, null, false)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            WrapText = false,
        };
        _Label.IsBold = node.Kind is InspectorNodeKind.Category or InspectorNodeKind.Decorator;

        if (!string.IsNullOrEmpty(node.ToolTip))
        {
            _DescriptionToolTip = CreateToolTip(window, _Label, node.ToolTip);
            _Label.ToolTip = _DescriptionToolTip;
        }

        _HasLabel = node.Kind != InspectorNodeKind.CustomRow || !node.CustomElementSpansRow;

        MGDockPanel labelArea = new(window, true)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        using (labelArea.AllowChangingContentTemporarily())
        {
            labelArea.TryAddChild(_ArrowSlot, Dock.Left);
            labelArea.TryAddChild(_Label, Dock.Left);
        }

        labelArea.CanChangeContent = false;
        _LabelArea = labelArea;

        MGDockPanel layout = new(window, true)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        using (layout.AllowChangingContentTemporarily())
        {
            if (_IsHeader || node.Kind == InspectorNodeKind.Decorator || node.Kind == InspectorNodeKind.CustomRow && node.CustomElementSpansRow)
            {
                _LabelArea.HorizontalAlignment = HorizontalAlignment.Stretch;
                if (node.Kind == InspectorNodeKind.CustomRow)
                {
                    using (labelArea.AllowChangingContentTemporarily())
                    {
                        labelArea.TryRemoveChild(_Label);
                        labelArea.TryAddChild(node.CustomElement, Dock.Left);
                    }
                }

                layout.TryAddChild(_LabelArea, Dock.Left);
            }
            else
            {
                Splitter = new InspectorSplitterHandle(window, owner);
                _ResetButton = new MGButton(window, _ => ResetToDefault())
                {
                    PreferredWidth = MGInspector.ResetColumnWidth - 4,
                    PreferredHeight = MGInspector.ResetColumnWidth - 4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Hidden,
                };
                _ResetButton.SetPadding(new Thickness(2), UIValueResolutionSource.LocalValue(LayoutInvalidation));
                _ResetButton.SetContent(new MGTriangleArrowIcon(window)
                {
                    PreferredWidth = 8,
                    PreferredHeight = 8,
                    Direction = UITriangleArrowDirection.Left,
                    Color = Color.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                _ResetButton.ToolTip = CreateToolTip(window, _ResetButton, "Reset to default");

                _ResetSlot = new MGBorder(window)
                {
                    PreferredWidth = MGInspector.ResetColumnWidth,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Stretch,
                };
                using (_ResetSlot.AllowChangingContentTemporarily())
                {
                    _ResetSlot.SetContent(_ResetButton);
                }

                ValueHost = new MGBorder(window)
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                ValueHost.SetPadding(new Thickness(0, 1, 2, 1), UIValueResolutionSource.LocalValue(LayoutInvalidation));

                if (node.Kind == InspectorNodeKind.Property)
                {
                    Editor = owner.CreateValueEditor(node);
                    try
                    {
                        Editor.Bind(node.Property);
                    }
                    catch
                    {
                        // The property of the host threw: the inspector never gets this row, so its editor goes back here, without the focus.
                        owner.GetDesktop().ForgetKeyboardFocusWithin(Editor.Element);
                        owner.ReleaseValueEditor(Editor);
                        throw;
                    }

                    if (Editor is IInspectorInputErrorSource inputErrorSource)
                    {
                        inputErrorSource.InputErrorChanged = RefreshInputErrorMessage;
                    }

                    using (ValueHost.AllowChangingContentTemporarily())
                    {
                        ValueHost.SetContent(Editor.Element);
                    }
                }
                else
                {
                    using (ValueHost.AllowChangingContentTemporarily())
                    {
                        ValueHost.SetContent(node.CustomElement);
                    }
                }

                //  The splitter ends the name line, so a row on two levels keeps it at the column too.
                using (labelArea.AllowChangingContentTemporarily())
                {
                    labelArea.TryAddChild(Splitter, Dock.Left);
                }

                layout.TryAddChild(_LabelArea, Dock.Left);
                layout.TryAddChild(_ResetSlot, Dock.Right);
                layout.TryAddChild(ValueHost, Dock.Left);
            }
        }

        layout.CanChangeContent = false;
        _Layout = layout;

        if (node.Kind == InspectorNodeKind.Property)
        {
            // A property row is the label and value line, then the error line under it (ADR-0045). The line is collapsed while the property
            // has no error, so a row without error measures as before: the layout line keeps the minimum height the root gave it.
            layout.SetMinHeight(RowMinHeight, UIValueResolutionSource.LocalValue(LayoutInvalidation));
            _ErrorText = new MGTextBlock(window, string.Empty, null, null, false)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                WrapText = true,
                Visibility = Visibility.Collapsed,
            };
            _ErrorText.SetMargin(new Thickness(0, 0, MGInspector.ResetColumnWidth, 2), UIValueResolutionSource.LocalValue(LayoutInvalidation));

            MGStackPanel stack = new(window, Orientation.Vertical)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
            };
            using (stack.AllowChangingContentTemporarily())
            {
                stack.TryAddChild(layout);
                stack.TryAddChild(_ErrorText);
            }

            stack.CanChangeContent = false;
            using (Root.AllowChangingContentTemporarily())
            {
                Root.SetContent(stack);
            }
        }
        else
        {
            using (Root.AllowChangingContentTemporarily())
            {
                Root.SetContent(layout);
            }
        }

        if (_IsHeader)
        {
            Root.MouseHandler.LMBPressedInside += Header_Pressed;
        }
    }

    public InspectorNode Node { get; }
    public MGBorder Root { get; }
    public MGBorder ValueHost { get; }
    public InspectorSplitterHandle Splitter { get; }
    public IInspectorValueEditor Editor { get; private set; }
    public bool IsResetVisible => _CanReset;
    public bool IsOverriddenShown => _IsOverridden;

    /// <summary>The error line under the property (null for a row that is not a property). Collapsed while <see cref="ErrorMessage"/> is null.</summary>
    internal MGTextBlock ErrorText => _ErrorText;

    /// <summary>The error the row shows, or null: the property's error, then the editor's input error (ADR-0046), one per line.</summary>
    public string ErrorMessage => _ErrorMessage;

    internal MGButton ResetButton => _ResetButton;
    internal MGBorder ArrowSlot => _ArrowSlot;
    internal MGBorder ResetSlot => _ResetSlot;
    public bool IsRowEnabled => _IsEnabled;
    public MGElement LabelArea => _LabelArea;
    internal MGTextBlock Label => _Label;

    public void SyncExpandedState()
    {
        if (Node.IsExpandable)
        {
            _Arrow.Direction = _Owner.IsShownExpanded(Node) ? UITriangleArrowDirection.Down : UITriangleArrowDirection.Right;
        }
    }

    /// <summary>True while the name is above the value instead of left of it (ADR-0074).</summary>
    public bool IsStacked { get; private set; }

    /// <summary>Applies the label column and the indent of the inspector, and the shape its width allows. With
    /// <paramref name="allowShapeChange"/> false the row keeps its shape, as while a splitter is dragged.</summary>
    public void ApplyColumns(bool allowShapeChange)
    {
        var indent = Node.Kind == InspectorNodeKind.Category ? 0 : Math.Max(0, Node.Depth - 1) * _Owner.IndentWidth;
        var labelColumnWidth = _Owner.EffectiveLabelColumnWidth;
        if (allowShapeChange)
        {
            IsStacked = NeedsTwoLevels(labelColumnWidth);
        }

        _LabelArea.SetMargin(new Thickness(indent, 0, 0, 0), UIValueResolutionSource.LocalValue(LayoutInvalidation));
        FitLabel();
        var valueIndent = IsStacked ? indent + MGInspector.ArrowSlotWidth : 0;
        if (Splitter != null)
        {
            _Layout.SetDock(_LabelArea, IsStacked ? Dock.Top : Dock.Left);
            _LabelArea.HorizontalAlignment = IsStacked ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            _LabelArea.PreferredWidth = IsStacked ? null : Math.Max(0, labelColumnWidth - indent) + MGInspector.SplitterWidth;
            Splitter.IsLineShownAtRest = !IsStacked;
            ValueHost.SetMargin(new Thickness(valueIndent, 0, 0, 0), UIValueResolutionSource.LocalValue(LayoutInvalidation));
        }

        // The error line starts where the value starts.
        _ErrorText?.SetMargin(new Thickness(IsStacked ? valueIndent : labelColumnWidth + MGInspector.SplitterWidth, 0, MGInspector.ResetColumnWidth, 2),
            UIValueResolutionSource.LocalValue(LayoutInvalidation));
    }

    /// <summary>The label column that holds the whole name beside the value; false for a row without a name or without a value
    /// column.</summary>
    internal bool TryGetNameColumnWidth(out int width)
    {
        width = 0;
        if (!_HasLabel || Splitter == null)
        {
            return false;
        }

        width = _LabelArea.Margin.Left + MGInspector.ArrowSlotWidth + _Label.HorizontalPadding
            + (int)Math.Ceiling(_Label.MeasureText(Node.DisplayName, _Label.IsBold, false).X);
        return true;
    }

    /// <summary>Cuts a name that does not fit with an ellipsis, and then shows the whole name in the tooltip (ADR-0074).
    /// Allocates only when the text shown changes.</summary>
    private void FitLabel()
    {
        if (!_HasLabel)
        {
            return;
        }

        var name = Node.DisplayName;
        var available = LabelWidthAvailable();
        //  The text has less than the element: its own padding.
        var textRoom = available - _Label.HorizontalPadding;
        if (available < 0 || _Label.MeasureText(name, _Label.IsBold, false).X <= textRoom)
        {
            _Label.Text = name;
            _Label.ToolTip = _DescriptionToolTip;
            PlaceSplitter(available);
            return;
        }

        // The longest start of the name that leaves room for the ellipsis.
        Span<char> text = name.Length < 256 ? stackalloc char[name.Length + 1] : new char[name.Length + 1];
        var low = 0;
        var high = name.Length - 1;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (_Label.MeasureText(CutName(name, middle, text), _Label.IsBold, false).X <= textRoom)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        var shown = CutName(name, low, text);
        if (!shown.SequenceEqual(_Label.Text))
        {
            _Label.Text = new string(shown);
        }

        _FullNameToolTip ??= CreateToolTip(_Owner.SelfOrParentWindow, _Label,
            string.IsNullOrEmpty(Node.ToolTip) ? name : string.Concat(name, "\n", Node.ToolTip));
        _Label.ToolTip = _FullNameToolTip;
        PlaceSplitter(available);
    }

    /// <summary>The splitter follows the name: its width puts the splitter at the label column, or after a longer name of a row on two
    /// levels.</summary>
    private void PlaceSplitter(int available)
    {
        if (Splitter == null)
        {
            return;
        }

        var width = Math.Max(0, _Owner.EffectiveLabelColumnWidth - _LabelArea.Margin.Left - MGInspector.ArrowSlotWidth);
        if (IsStacked && available >= 0)
        {
            var nameWidth = (int)Math.Ceiling(_Label.MeasureText(_Label.Text, _Label.IsBold, false).X) + _Label.HorizontalPadding;
            width = Math.Min(Math.Max(width, nameWidth), available);
        }

        // A minimum, not a preferred width: a theme may size a text block from its content, which ignores the preferred one.
        _Label.MinWidth = width;
    }

    private static ReadOnlySpan<char> CutName(string name, int length, Span<char> buffer)
    {
        if (length > 0 && char.IsHighSurrogate(name[length - 1]))
        {
            length--;
        }

        var start = name.AsSpan(0, length).TrimEnd();
        start.CopyTo(buffer);
        buffer[start.Length] = Ellipsis;
        return buffer[..(start.Length + 1)];
    }

    /// <summary>The width left to the label element, or -1 while it is not known.</summary>
    private int LabelWidthAvailable()
    {
        var indent = _LabelArea.Margin.Left;
        if (Splitter != null && !IsStacked)
        {
            return Math.Max(0, _Owner.EffectiveLabelColumnWidth - indent - MGInspector.ArrowSlotWidth);
        }

        var width = _Owner.LayoutBounds.Width;
        return width <= 0 ? -1
            : Math.Max(0, width - _Owner.HorizontalPadding - MGScrollViewer.VSBWidth - Root.BorderThickness.Width - indent
                - MGInspector.ArrowSlotWidth - (Splitter == null ? 0 : MGInspector.SplitterWidth));
    }

    /// <summary>Whether the value column left of the reset button is too narrow for the editor. It depends on widths only, and counts the
    /// vertical scroll bar whether it is shown or not, so the height of the rows cannot flip the decision back (ADR-0074).</summary>
    internal bool NeedsTwoLevels(int labelColumnWidth)
    {
        var width = _Owner.LayoutBounds.Width;
        if (width <= 0 || Editor is not IInspectorStackableValueEditor editor)
        {
            return false;
        }

        var valueWidth = width - _Owner.HorizontalPadding - MGScrollViewer.VSBWidth - labelColumnWidth - MGInspector.SplitterWidth
            - MGInspector.ResetColumnWidth - Root.BorderThickness.Width - ValueHost.BorderThickness.Width - ValueHost.HorizontalPadding
            - _ResetSlot.BorderThickness.Width;
        return valueWidth < editor.MinimumValueWidth;
    }

    public void ApplyTheme(MGThemePropertyGridSettings settings)
    {
        _Arrow.Color = settings.CategoryArrowColor;
        if (Node.Kind == InspectorNodeKind.Category)
        {
            Root.SetBackground(settings.CategoryHeaderBackground?.Copy(), UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
            Root.SetMinHeight(settings.CategoryHeaderMinHeight, UIValueResolutionSource.Theme(LayoutInvalidation));
            Root.SetPadding(new Thickness(0, settings.CategoryHeaderPadding.Top, 0, settings.CategoryHeaderPadding.Bottom),
                UIValueResolutionSource.Theme(LayoutInvalidation));
            Root.SetBorderThickness(settings.CategoryHeaderBorderThickness, UIValueResolutionSource.Theme(LayoutInvalidation));
            Root.SetBorderBrush(settings.CategoryHeaderBorderBrush, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
        }
        else
        {
            var separator = settings.InspectorRowSeparatorBrush ?? settings.RowSeparatorBrush;
            Root.SetBorderThickness(separator != null ? new Thickness(0, 0, 0, 1) : new Thickness(0), UIValueResolutionSource.Theme(LayoutInvalidation));
            Root.SetBorderBrush(separator?.AsUniformBorderBrush(), UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
        }

        _ErrorText?.SetForeground(new VisualStateSetting<Color?>(settings.InspectorErrorColor), UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
        ApplyCellTheme(_ArrowSlot, settings);
        if (ValueHost != null)
        {
            ApplyCellTheme(ValueHost, settings);
            ApplyCellTheme(_ResetSlot, settings);
        }
    }

    /// <summary>Border and background of a cell from the theme; without a <see cref="MGThemePropertyGridSettings.CellBackground"/>
    /// the cell keeps the theme's <see cref="MGElementType.Border"/> background.</summary>
    private static void ApplyCellTheme(MGBorder cell, MGThemePropertyGridSettings settings)
    {
        cell.SetBorderThickness(settings.CellBorderThickness, UIValueResolutionSource.Theme(LayoutInvalidation));
        cell.SetBorderBrush(settings.CellBorderBrush, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
        if (settings.CellBackground != null)
        {
            cell.SetBackground(settings.CellBackground.Copy(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));
        }
        else
        {
            cell.ClearPilotSource(UIPilotProperty.Background, UIValueSlot.Whole, UIValueSourceKind.LocalValue);
        }
    }

    /// <summary>Updates the enabled state, the reset button and the editor of a property row.</summary>
    public void Refresh(bool force)
    {
        var property = Node.Property;
        if (property == null)
        {
            return;
        }

        var isEnabled = property.IsEnabled;
        if (force || isEnabled != _IsEnabled)
        {
            _IsEnabled = isEnabled;
            //  Not the whole name line: the column is still dragged from the splitter of a disabled row.
            _ArrowSlot.IsEnabled = isEnabled;
            _Label.IsEnabled = isEnabled;
            ValueHost.IsEnabled = isEnabled;
        }

        var canReset = !property.IsReadOnly && isEnabled && property.CanResetToDefault;
        if (force || canReset != _CanReset)
        {
            _CanReset = canReset;
            _ResetButton.Visibility = canReset ? Visibility.Visible : Visibility.Hidden;
        }

        var isOverridden = property.IsOverridden;
        if (force || isOverridden != _IsOverridden)
        {
            _IsOverridden = isOverridden;
            _Label.IsBold = isOverridden;
            FitLabel();
        }

        var errorMessage = property.ErrorMessage;
        if (string.IsNullOrEmpty(errorMessage))
        {
            errorMessage = null;
        }

        if (!string.Equals(errorMessage, _PropertyErrorMessage, StringComparison.Ordinal))
        {
            _PropertyErrorMessage = errorMessage;
            ShowErrorMessage();
        }

        if (Editor != null && (force || !Editor.IsEditing))
        {
            Editor.Refresh(force);
        }
    }

    /// <summary>Called by the editor when its input error changes: the host does not refresh the inspector after a text that was not applied.</summary>
    private void RefreshInputErrorMessage()
    {
        var inputErrorMessage = Editor?.InputErrorMessage;
        if (string.IsNullOrEmpty(inputErrorMessage))
        {
            inputErrorMessage = null;
        }

        if (!string.Equals(inputErrorMessage, _InputErrorMessage, StringComparison.Ordinal))
        {
            _InputErrorMessage = inputErrorMessage;
            ShowErrorMessage();
        }
    }

    /// <summary>Shows the property's error, then the input error; formats only when one of them changed.</summary>
    private void ShowErrorMessage()
    {
        var errorMessage = _PropertyErrorMessage == null ? _InputErrorMessage
            : _InputErrorMessage == null ? _PropertyErrorMessage
            : string.Concat(_PropertyErrorMessage, "\n", _InputErrorMessage);
        if (string.Equals(errorMessage, _ErrorMessage, StringComparison.Ordinal))
        {
            return;
        }

        _ErrorMessage = errorMessage;
        if (errorMessage == null)
        {
            _ErrorText.Visibility = Visibility.Collapsed;
        }
        else
        {
            _ErrorText.Text = errorMessage;
            _ErrorText.Visibility = Visibility.Visible;
        }
    }

    public void Release()
    {
        if (Editor is IInspectorInputErrorSource inputErrorSource)
        {
            // The editor goes back to the pool and may serve another row.
            inputErrorSource.InputErrorChanged = null;
        }

        if (Editor != null)
        {
            using (ValueHost.AllowChangingContentTemporarily())
            {
                ValueHost.SetContent(null);
            }

            _Owner.ReleaseValueEditor(Editor);
            Editor = null;
        }
        else if (Node.Kind == InspectorNodeKind.CustomRow)
        {
            // The host owns the custom element and may show it again in a later tree: detach it from this row.
            if (ValueHost != null)
            {
                using (ValueHost.AllowChangingContentTemporarily())
                {
                    ValueHost.SetContent(null);
                }
            }
            else if (_LabelArea is MGDockPanel labelArea)
            {
                using (labelArea.AllowChangingContentTemporarily())
                {
                    labelArea.TryRemoveChild(Node.CustomElement);
                }
            }
        }
    }

    private void ResetToDefault()
    {
        var property = Node.Property;
        if (property != null && property.IsEnabled && property.CanResetToDefault)
        {
            property.ResetToDefault();
            Refresh(true);
        }
    }

    private void Header_Pressed(object sender, BaseMousePressedEventArgs e)
    {
        _Owner.ToggleExpanded(Node);
        e.SetHandledBy(Root, false);
    }

    private void ArrowSlot_Pressed(object sender, BaseMousePressedEventArgs e)
    {
        _Owner.ToggleExpanded(Node);
        e.SetHandledBy(_ArrowSlot, false);
    }

    private static MGToolTip CreateToolTip(MGWindow window, MGElement host, string text)
    {
        var toolTip = new MGToolTip(window, host, 0, 0)
        {
            ShowDelayOverride = TimeSpan.FromMilliseconds(400),
        };
        var textBlock = new MGTextBlock(window, text, null, null, false);
        textBlock.SetMargin(new Thickness(6, 4, 6, 4), UIValueResolutionSource.LocalValue(LayoutInvalidation));
        toolTip.SetContent(textBlock);
        toolTip.ApplySizeToContent(SizeToContent.WidthAndHeight, 40, 24, 520, 360, false);
        return toolTip;
    }
}

/// <summary>The vertical splitter between the label and value columns of a row. Dragging it changes
/// <see cref="MGInspector.LabelColumnWidth"/> for every row; it keeps the mouse while dragging.</summary>
internal sealed class InspectorSplitterHandle : MGElement, IActiveMouseDragCapture
{
    private readonly MGInspector _Owner;
    private int _DragStartWidth;
    private float _DragOffset;

    public InspectorSplitterHandle(MGWindow window, MGInspector owner)
        : base(window, MGElementType.Custom)
    {
        _Owner = owner;
        PreferredWidth = MGInspector.SplitterWidth;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Stretch;

        MouseHandler.LMBDoubleClickedInside += (_, e) =>
        {
            _Owner.FitLabelColumnToNames();
            e.SetHandledBy(this, false);
        };

        MouseHandler.DragStart += (_, e) =>
        {
            if (e.IsLMB)
            {
                _DragStartWidth = _Owner.EffectiveLabelColumnWidth;
                _DragOffset = 0;
                IsDragging = true;
                _Owner.SetDraggedSplitter(this);
                e.SetHandledBy(this, false);
            }
        };

        MouseHandler.Dragged += (_, e) =>
        {
            if (e.IsLMB && IsDragging)
            {
                // PositionDelta is measured from the drag start, not from the previous frame.
                _DragOffset = e.PositionDelta.X / SelfOrParentWindow.Scale;
                _Owner.DragLabelColumnTo(_DragStartWidth + (int)_DragOffset);
            }
        };

        MouseHandler.DragEnd += (_, e) =>
        {
            if (e.IsLMB && IsDragging)
            {
                _Owner.EndSplitterDrag();
            }
        };
    }

    public bool IsDragging { get; private set; }

    /// <summary>False on a row on two levels: the line shows only while the splitter is hovered or dragged.</summary>
    public bool IsLineShownAtRest { get; set; } = true;

    internal void EndDrag() => IsDragging = false;

    bool IActiveMouseDragCapture.IsActiveMouseDragCapture => IsDragging;

    /// <summary>Color of the line; the line is brighter while hovered or dragged.</summary>
    public Color LineColor { get; set; } = new Color(70, 70, 70);

    public override Thickness MeasureSelfOverride(Size AvailableSize, out Thickness SharedSize)
    {
        SharedSize = new(0);
        return new Thickness(MGInspector.SplitterWidth, 1, 0, 0);
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds)
    {
        var highlighted = IsDragging || IsHovered;
        if (highlighted || IsLineShownAtRest)
        {
            var lineWidth = highlighted ? 2 : 1;
            Rectangle line = new(LayoutBounds.Center.X - lineWidth / 2, LayoutBounds.Top, lineWidth, LayoutBounds.Height);
            DA.DT.FillRectangle(DA.Offset.ToVector2(), line, (highlighted ? Color.CornflowerBlue : LineColor) * DA.Opacity);
        }

        base.DrawSelf(DA, LayoutBounds);
    }
}
