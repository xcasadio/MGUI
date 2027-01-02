using System.Globalization;
using System.Text.RegularExpressions;
using System.Numerics;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Styling;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Keyboard;
using MonoGame.Extended;
using XnaColor = Microsoft.Xna.Framework.Color;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;
using XnaVector3 = Microsoft.Xna.Framework.Vector3;
using XnaVector4 = Microsoft.Xna.Framework.Vector4;

namespace MGUI.Core.UI.Inspector;

/// <summary>Base of the typed value editors: reads the value through <see cref="IInspectorProperty{T}"/> and updates the display
/// only when it changed, so a refresh of an unchanged value type allocates nothing.</summary>
public abstract class InspectorValueEditor<T> : IInspectorValueEditor, IInspectorInputErrorSource
{
    protected static readonly IEqualityComparer<T> Comparer = InspectorValueComparer<T>.Instance;

    /// <summary>Text shown for several objects whose values differ.</summary>
    public const string MixedValueText = "—";

    private bool _HasShownValue;
    private Action _InputErrorChanged;

    protected InspectorValueEditor(MGWindow window)
    {
        Window = window ?? throw new ArgumentNullException(nameof(window));
    }

    protected MGWindow Window { get; }

    public abstract MGElement Element { get; }
    public virtual bool IsEditing => false;

    public IInspectorProperty Property => TypedProperty;
    protected IInspectorProperty<T> TypedProperty { get; private set; }

    /// <summary>The value shown, valid once the editor has been refreshed.</summary>
    protected T ShownValue { get; private set; }

    /// <inheritdoc/>
    public string InputErrorMessage { get; private set; }

    Action IInspectorInputErrorSource.InputErrorChanged { set => _InputErrorChanged = value; }

    /// <summary>Shows under the row that <paramref name="text"/> is not a number, until the next applied value (ADR-0046).
    /// Called on a user commit only: the message is formatted here.</summary>
    protected void SetUnreadableNumberError(string text) => SetInputErrorMessage(string.Concat("'", text, "' is not a number."));

    /// <summary>Clears the message of <see cref="SetUnreadableNumberError"/>; allocates nothing.</summary>
    protected void ClearInputErrorMessage() => SetInputErrorMessage(null);

    private void SetInputErrorMessage(string message)
    {
        if (string.Equals(message, InputErrorMessage, StringComparison.Ordinal))
        {
            return;
        }

        InputErrorMessage = message;
        _InputErrorChanged?.Invoke();
    }

    public void Bind(IInspectorProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (property is not IInspectorProperty<T> typed)
        {
            throw new ArgumentException($"{GetType().Name} shows {typeof(T).Name} values, not {property.ValueType?.Name}.", nameof(property));
        }

        TypedProperty = typed;
        _HasShownValue = false;
        ClearInputErrorMessage();
        OnBound(typed);
        SetReadOnly(typed.IsReadOnly);
    }

    public void Unbind()
    {
        if (TypedProperty == null)
        {
            return;
        }

        OnUnbinding();
        TypedProperty = null;
        _HasShownValue = false;
        ShownValue = default;
        ClearInputErrorMessage();
    }

    public void Refresh(bool force)
    {
        var property = TypedProperty;
        if (property == null)
        {
            return;
        }

        if (property.HasMixedValues)
        {
            _HasShownValue = false;
            ShowMixed();
            return;
        }

        var value = property.GetValue();
        if (!force && _HasShownValue && Comparer.Equals(value, ShownValue))
        {
            return;
        }

        ShownValue = value;
        _HasShownValue = true;
        Show(value);
    }

    /// <summary>Writes <paramref name="value"/> through the property, then shows what the property holds afterwards
    /// (the host may refuse or adjust the value).</summary>
    protected void Commit(T value)
    {
        var property = TypedProperty;
        if (property == null || property.IsReadOnly)
        {
            return;
        }

        ClearInputErrorMessage();
        if (_HasShownValue && Comparer.Equals(value, ShownValue) && !property.HasMixedValues)
        {
            Show(ShownValue);
            return;
        }

        property.TrySetValue(value);
        Refresh(true);
    }

    protected virtual void OnBound(IInspectorProperty<T> property) { }
    protected virtual void OnUnbinding() { }

    /// <summary>Commits what the user is typing, if anything (see <see cref="IInspectorValueEditor.CommitPendingEdit"/>).</summary>
    public virtual void CommitPendingEdit() { }
    protected abstract void Show(T value);
    protected abstract void ShowMixed();
    public abstract void SetReadOnly(bool isReadOnly);
}

/// <summary>A one-line text box that commits on Enter or when it loses the keyboard focus, and reverts when the parent refuses the text.</summary>
internal sealed class InspectorTextField
{
    private readonly MGTextBox _TextBox;
    private readonly Func<string, bool> _TryCommit;
    private readonly EventHandler<BaseKeyPressedEventArgs> _KeyPressed;
    private readonly EventHandler<EventArgs<MGElement>> _FocusChanged;
    private MGDesktop _SubscribedDesktop;
    private readonly Func<string> _FullText;
    private string _ShownText = string.Empty;
    private string _RoundedText;
    private bool _IsCommitting;

    /// <param name="fullText">The whole value behind a rounded text (<see cref="ShowRounded"/>), formatted only while the field has the
    /// focus.</param>
    public InspectorTextField(MGWindow window, int characterLimit, bool isMultiline, Func<string, bool> tryCommit, Func<string> fullText = null)
    {
        _TryCommit = tryCommit;
        _FullText = fullText;
        _TextBox = new MGTextBox(window, characterLimit)
        {
            AcceptsReturn = isMultiline,
            AcceptsTab = false,
            IsInspectorPropertyField = true,
            UseShiftZForRedo = true,
            MinLines = 1,
            MaxLines = isMultiline ? 4 : 1,
            WrapText = isMultiline,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _KeyPressed = (_, e) =>
        {
            if (e.Key == Keys.Enter && !_TextBox.AcceptsReturn && IsFocused
                && (!e.IsHandled || ReferenceEquals(e.HandledBy, _TextBox)))
            {
                CommitText();
                e.SetHandledBy(_TextBox, false);
            }
        };
        _FocusChanged = (_, e) =>
        {
            if (ReferenceEquals(e.PreviousValue, _TextBox) && !ReferenceEquals(e.NewValue, _TextBox))
            {
                CommitText();
                if (_RoundedText != null && !string.Equals(_ShownText, _RoundedText, StringComparison.Ordinal))
                {
                    Display(_RoundedText);
                }
            }
            else if (_RoundedText != null && ReferenceEquals(e.NewValue, _TextBox) && !ReferenceEquals(e.PreviousValue, _TextBox)
                     && string.Equals(_TextBox.Text, _ShownText, StringComparison.Ordinal))
            {
                ShowWholeValue();
            }
        };
        _TextBox.KeyboardHandler.Pressed += _KeyPressed;
    }

    public MGTextBox TextBox => _TextBox;

    public bool IsEditing => IsFocused && (_TextBox.HasInspectorTextDraft || !string.Equals(_TextBox.Text, _ShownText, StringComparison.Ordinal));

    private bool IsFocused
    {
        get
        {
            var desktop = _TextBox.GetDesktop();
            return desktop != null && (ReferenceEquals(desktop.FocusedKeyboardHandler, _TextBox)
                                       || ReferenceEquals(desktop.QueuedFocusedKeyboardHandler, _TextBox));
        }
    }

    /// <summary>Subscribes to the focus changes of the desktop; called when the editor is bound, undone by <see cref="Detach"/>.</summary>
    public void Attach()
    {
        var desktop = _TextBox.GetDesktop();
        if (desktop != null && !ReferenceEquals(desktop, _SubscribedDesktop))
        {
            Detach();
            desktop.FocusedKeyboardHandlerChanged += _FocusChanged;
            _SubscribedDesktop = desktop;
        }
    }

    /// <summary>Commits the typed text when the field has the keyboard focus.</summary>
    public void CommitIfEditing()
    {
        if (IsFocused)
        {
            CommitText();
        }
    }

    public void Detach()
    {
        _TextBox.ClearTextHistory();
        if (_SubscribedDesktop != null)
        {
            _SubscribedDesktop.FocusedKeyboardHandlerChanged -= _FocusChanged;
            _SubscribedDesktop = null;
        }
    }

    /// <summary>Shows <paramref name="text"/> unless the user is typing.</summary>
    public void Show(string text)
    {
        _RoundedText = null;
        Display(text);
    }

    /// <summary>Shows a rounded number; the whole value replaces it while the field has the focus. The text of the focused field is what a
    /// commit compares with, so neither of the two is ever written back.</summary>
    public void ShowRounded(string rounded)
    {
        _RoundedText = rounded;
        Display(IsFocused ? _FullText() : rounded);
    }

    private void ShowWholeValue()
    {
        var wasAtEnd = IsCaretAtEnd(_TextBox);
        Display(_FullText());
        if (wasAtEnd)
        {
            MoveCaretToEnd(_TextBox);
        }
    }

    /// <summary>For a field whose shown text is replaced when it takes the focus: the caret a click put at the end stays at the end.</summary>
    internal static bool IsCaretAtEnd(MGTextBox textBox)
        => textBox.Caret.HasPosition && textBox.Caret.Position.Value.IndexInOriginalText >= (textBox.Text?.Length ?? 0);

    internal static void MoveCaretToEnd(MGTextBox textBox)
        => textBox.Caret.MoveToOriginalCharacterIndexOrEnd(textBox.Text?.Length ?? 0, true);

    private void Display(string text)
    {
        _TextBox.ClearTextHistory();
        text ??= string.Empty;
        _ShownText = text;
        if (!string.Equals(_TextBox.Text, text, StringComparison.Ordinal))
        {
            _TextBox.SetText(text, true);
        }
    }

    /// <summary>Puts back the text last shown, when the user typed something that was not applied.</summary>
    public void RestoreShownText()
    {
        _TextBox.ClearTextHistory();
        if (!string.Equals(_TextBox.Text, _ShownText, StringComparison.Ordinal))
        {
            _TextBox.SetText(_ShownText, true);
        }
    }

    /// <summary>Commits the typed text now, as Enter would. For tests and hosts.</summary>
    public void CommitText()
    {
        // The commit calls the host, which may change the inspector (a new tree) and so ask this field to commit again.
        if (_IsCommitting)
        {
            return;
        }

        _TextBox.ClearTextHistory();
        var text = _TextBox.Text ?? string.Empty;
        if (string.Equals(text, _ShownText, StringComparison.Ordinal))
        {
            return;
        }

        _IsCommitting = true;
        try
        {
            if (!_TryCommit(text))
            {
                RestoreShownText();
            }
        }
        finally
        {
            _IsCommitting = false;
        }
    }
}

/// <summary>The value as read-only text (<see cref="object.ToString"/>), for the types no editor is registered for.
/// Typed, so an unchanged value is neither boxed nor formatted again.</summary>
public sealed class InspectorReadOnlyTextEditor<T> : InspectorValueEditor<T>
{
    private readonly MGTextBlock _Text;

    public InspectorReadOnlyTextEditor(MGWindow window)
        : base(window)
    {
        _Text = new MGTextBlock(window, string.Empty)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
    }

    public override MGElement Element => _Text;
    public string Text => _Text.Text;

    protected override void Show(T value) => SetText(value?.ToString() ?? string.Empty);
    protected override void ShowMixed() => SetText(MixedValueText);
    public override void SetReadOnly(bool isReadOnly) { }

    private void SetText(string text)
    {
        if (!string.Equals(_Text.Text, text, StringComparison.Ordinal))
        {
            _Text.SetText(text, MGTextInvalidationMode.ReflowLocal);
        }
    }
}

/// <summary>A check box for <see cref="bool"/> values; an indeterminate box for mixed values.</summary>
public sealed class InspectorBoolEditor : InspectorValueEditor<bool>
{
    private readonly MGCheckBox _CheckBox;
    private bool _IsSynchronizing;

    public InspectorBoolEditor(MGWindow window)
        : base(window)
    {
        _CheckBox = new MGCheckBox(window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            SpacingWidth = 0,
            IsThreeState = false,
        };
        _CheckBox.OnCheckStateChanged += (_, e) =>
        {
            if (!_IsSynchronizing && e.NewValue.HasValue)
            {
                Commit(e.NewValue.Value);
            }
        };
    }

    public override MGElement Element => _CheckBox;
    public MGCheckBox CheckBox => _CheckBox;

    protected override void Show(bool value) => SetChecked(value);
    protected override void ShowMixed() => SetChecked(null);
    public override void SetReadOnly(bool isReadOnly) => _CheckBox.IsReadonly = isReadOnly;

    private void SetChecked(bool? value)
    {
        _IsSynchronizing = true;
        try
        {
            _CheckBox.IsThreeState = !value.HasValue;
            _CheckBox.IsChecked = value;
        }
        finally
        {
            _IsSynchronizing = false;
        }
    }
}

/// <summary>A text box for numbers. Parses with the invariant culture and clamps to the
/// <see cref="InspectorPropertyMetadata.Minimum"/> and <see cref="InspectorPropertyMetadata.Maximum"/> of the property.
/// For a fractional type, a single comma in a text without a point is read as the decimal separator (ADR-0053);
/// the value is always shown with a point.</summary>
public sealed class InspectorNumberEditor<T> : InspectorValueEditor<T>
    where T : struct, INumber<T>
{
    private static readonly bool IsFractional = InspectorNumberFormat.IsFractional<T>();

    private readonly InspectorTextField _Field;

    public InspectorNumberEditor(MGWindow window)
        : base(window)
    {
        _Field = new InspectorTextField(window, 64, false, TryCommitText, () => ShownValue.ToString(null, CultureInfo.InvariantCulture));
    }

    public override MGElement Element => _Field.TextBox;
    public override bool IsEditing => _Field.IsEditing;
    internal InspectorTextField Field => _Field;

    protected override void OnBound(IInspectorProperty<T> property) => _Field.Attach();
    public override void CommitPendingEdit() => _Field.CommitIfEditing();
    protected override void OnUnbinding() => _Field.Detach();
    protected override void Show(T value) => _Field.ShowRounded(InspectorNumberFormat.Rounded(value));
    protected override void ShowMixed() => _Field.Show(MixedValueText);
    public override void SetReadOnly(bool isReadOnly) => _Field.TextBox.IsReadonly = isReadOnly;

    private bool TryCommitText(string text)
    {
        if (!TryRead(text, out var value))
        {
            SetUnreadableNumberError(text);
            return false;
        }

        Commit(Clamp(value, TypedProperty?.Metadata));
        return true;
    }

    /// <summary>A comma between groups of three digits, as in "1,000,000".</summary>
    private static readonly Regex GroupedNumber = new(@"^\s*[+-]?\d{1,3}(,\d{3})+(\.\d*)?([eE][+-]?\d+)?\s*$", RegexOptions.CultureInvariant);

    /// <summary>
    /// The one reading of a typed number, for this editor and for the number fields of a host (ADR-0053): invariant culture, a
    /// decimal comma in a fractional type, and a comma that does not separate groups of three digits refuses the text. An integer type
    /// refuses every comma, so that "1,5" is never read as 15 nor "1,500" as 1500. NaN is refused: it compares false with any bound and would spread through the host's data.
    /// </summary>
    internal static bool TryRead(string text, out T value)
    {
        var normalized = Normalize(text);
        if (normalized.Contains(',') && (!IsFractional || !GroupedNumber.IsMatch(normalized)))
        {
            value = default;
            return false;
        }

        return T.TryParse(normalized, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value) && !T.IsNaN(value);
    }

    /// <summary>The text to parse: see the summary of the class. Without this, "0,25" is read as 25 (a thousands separator).</summary>
    internal static string Normalize(string text)
    {
        if (!IsFractional || text.Contains('.'))
        {
            return text;
        }

        var comma = text.IndexOf(',');
        return comma >= 0 && comma == text.LastIndexOf(',') ? text.Replace(',', '.') : text;
    }

    internal static T Clamp(T value, InspectorPropertyMetadata metadata)
    {
        if (metadata == null)
        {
            return value;
        }

        if (metadata.Minimum.HasValue)
        {
            var minimum = T.CreateSaturating(metadata.Minimum.Value);
            if (value < minimum)
            {
                value = minimum;
            }
        }

        if (metadata.Maximum.HasValue)
        {
            var maximum = T.CreateSaturating(metadata.Maximum.Value);
            if (value > maximum)
            {
                value = maximum;
            }
        }

        return value;
    }
}

/// <summary>A text box for <see cref="string"/> values; several lines when <see cref="InspectorPropertyMetadata.IsMultiline"/>.</summary>
public sealed class InspectorStringEditor : InspectorValueEditor<string>
{
    private readonly InspectorTextField _SingleLine;
    private InspectorTextField _MultiLine;
    private InspectorTextField _Active;
    private readonly MGBorder _Host;

    public InspectorStringEditor(MGWindow window)
        : base(window)
    {
        _SingleLine = new InspectorTextField(window, 4096, false, TryCommitText);
        _Active = _SingleLine;
        _Host = new MGBorder(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _Host.SetPadding(new Thickness(0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        _Host.SetBorderThickness(new Thickness(0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
        SetActive(_SingleLine);
    }

    public override MGElement Element => _Host;
    public override bool IsEditing => _Active.IsEditing;
    internal InspectorTextField Field => _Active;

    protected override void OnBound(IInspectorProperty<string> property)
    {
        if (property.Metadata.IsMultiline)
        {
            _MultiLine ??= new InspectorTextField(Window, 16384, true, TryCommitText);
            SetActive(_MultiLine);
        }
        else
        {
            SetActive(_SingleLine);
        }

        _Active.Attach();
    }

    public override void CommitPendingEdit() => _Active.CommitIfEditing();
    protected override void OnUnbinding() => _Active.Detach();
    protected override void Show(string value) => _Active.Show(value);
    protected override void ShowMixed() => _Active.Show(MixedValueText);
    public override void SetReadOnly(bool isReadOnly) => _Active.TextBox.IsReadonly = isReadOnly;

    private bool TryCommitText(string text)
    {
        Commit(text);
        return true;
    }

    private void SetActive(InspectorTextField field)
    {
        _Active = field;
        if (!ReferenceEquals(_Host.Content, field.TextBox))
        {
            using (_Host.AllowChangingContentTemporarily())
            {
                _Host.SetContent(field.TextBox);
            }
        }
    }
}

/// <summary>A drop-down list of the values of an enumeration, in declaration order; a name that repeats the value of an earlier one is left out.</summary>
public sealed class InspectorEnumEditor<T> : InspectorValueEditor<T>, IInspectorPopupOwner
    where T : struct, Enum
{
    private static readonly T[] Values = GetDeclaredValues();

    /// <summary>The values listed, in order. For tests.</summary>
    internal static IReadOnlyList<T> ListedValues => Values;

    private static T[] GetDeclaredValues()
    {
        // Enum.GetValues sorts by value; the fields come in declaration order.
        var fields = typeof(T).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        List<T> values = new(fields.Length);
        for (var index = 0; index < fields.Length; index++)
        {
            var value = (T)fields[index].GetValue(null);
            if (!values.Contains(value))
            {
                values.Add(value);
            }
        }

        return values.ToArray();
    }

    private readonly MGComboBox<T> _ComboBox;
    private bool _IsSynchronizing;

    public InspectorEnumEditor(MGWindow window)
        : base(window)
    {
        _ComboBox = new MGComboBox<T>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _ComboBox.SetItemsSource(Values);
        _ComboBox.SelectedItemChanged += (_, e) =>
        {
            if (!_IsSynchronizing && _ComboBox.SelectedIndex >= 0)
            {
                Commit(Values[_ComboBox.SelectedIndex]);
            }
        };
    }

    public override MGElement Element => _ComboBox;
    public MGComboBox<T> ComboBox => _ComboBox;

    void IInspectorPopupOwner.ClosePopup() => _ComboBox.IsDropdownOpen = false;

    protected override void Show(T value) => Select(IndexOf(value));
    protected override void ShowMixed() => Select(-1);
    public override void SetReadOnly(bool isReadOnly) => _ComboBox.IsEnabled = !isReadOnly;

    private void Select(int index)
    {
        if (_ComboBox.SelectedIndex == index)
        {
            return;
        }

        _IsSynchronizing = true;
        try
        {
            _ComboBox.SelectedIndex = index;
        }
        finally
        {
            _IsSynchronizing = false;
        }
    }

    private static int IndexOf(T value)
    {
        for (var index = 0; index < Values.Length; index++)
        {
            if (Comparer.Equals(Values[index], value))
            {
                return index;
            }
        }

        return -1;
    }
}

/// <summary>A color field (swatch, text and picker) for the color types of <see cref="PropertyGridColorAdapter"/>: XNA <see cref="XnaColor"/>,
/// and the XNA and System.Numerics <c>Vector3</c> and <c>Vector4</c> when the property asks for the <c>color</c> editor key.</summary>
public sealed class InspectorColorEditor<T> : InspectorValueEditor<T>
{
    private readonly MGColorField _Field;
    private bool _IsSynchronizing;

    public InspectorColorEditor(MGWindow window)
        : base(window)
    {
        if (!PropertyGridColorAdapter.IsSupportedColorType(typeof(T)))
        {
            throw new NotSupportedException($"{typeof(T).Name} is not a color type.");
        }

        _Field = new MGColorField(window, null, new ColorPickerOptions
        {
            AllowNull = false,
            ShowTextInput = true,
            ShowAlpha = typeof(T) != typeof(XnaVector3) && typeof(T) != typeof(Vector3),
            DisplayFormat = ColorValueFormat.HexRgba,
            CommitMode = ColorEditCommitMode.ExplicitOkCancel,
        })
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _Field.ValueChanged += (_, e) =>
        {
            if (!_IsSynchronizing && e.NewValue.HasValue)
            {
                Commit((T)PropertyGridColorAdapter.ToPropertyValue(e.NewValue.Value, typeof(T)));
            }
        };
    }

    public override MGElement Element => _Field;
    public override bool IsEditing => _Field.Popup.IsOpen || _Field.IsEditingText;

    public override void CommitPendingEdit() => SettleField();

    protected override void OnUnbinding() => SettleField();

    //  With a live preview the colour is already written: a pick still open when the editor leaves its property is kept, and
    //  must not go on to write into the next one.
    private void SettleField()
    {
        if (_Field.IsEditingText && !_Field.CommitTextEdit())
        {
            _Field.CancelTextEdit();
        }

        if (_Field.PreviewWhileEditing && _Field.Popup.IsOpen)
        {
            _ = _Field.Popup.CommitAndClose();
        }
    }

    // Boxing here happens only when the value changed (the base class compares the typed values first).
    protected override void Show(T value)
    {
        if (PropertyGridColorAdapter.TryToColorValue(value, out var colorValue))
        {
            Synchronize(colorValue, false);
        }
    }

    protected override void ShowMixed() => Synchronize(null, true);
    public override void SetReadOnly(bool isReadOnly) => _Field.IsReadOnly = isReadOnly;

    private void Synchronize(ColorValue? value, bool isMixed)
    {
        _IsSynchronizing = true;
        try
        {
            _Field.IsMixed = isMixed;
            if (!isMixed)
            {
                _Field.Model.SetValueFromSource(value);
            }
        }
        finally
        {
            _IsSynchronizing = false;
        }
    }
}

/// <summary>One number field per axis with a colored mark (X red, Y green, Z blue, W grey), as in the Unreal and Unity transforms.
/// A change of one axis commits the whole vector.</summary>
public sealed class InspectorVectorEditor<T> : InspectorValueEditor<T>, IInspectorStackableValueEditor
    where T : struct
{
    private const int AxisSpacing = 4;

    /// <summary>The text each field must have room for before the name moves above the fields: five characters (ADR-0074).</summary>
    private const string ReadableText = "-3.25";

    private static readonly XnaColor[] AxisColors =
    {
        new(200, 60, 60), new(90, 170, 60), new(70, 120, 220), new(140, 140, 140),
    };

    private static readonly string[] AxisNames = { "X", "Y", "Z", "W" };

    private readonly int _Count;
    private readonly Func<T, int, float> _GetAxis;
    private readonly Func<T, int, float, T> _WithAxis;
    private readonly InspectorTextField[] _Fields;
    private readonly float[] _ShownAxes;
    private readonly MGGrid _Grid;
    private MGBorder _FirstMark;
    private bool _HasShownAxes;

    public InspectorVectorEditor(MGWindow window, int count, Func<T, int, float> getAxis, Func<T, int, float, T> withAxis)
        : base(window)
    {
        if (count is < 2 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "A vector editor shows 2 to 4 axes.");
        }

        _Count = count;
        _GetAxis = getAxis ?? throw new ArgumentNullException(nameof(getAxis));
        _WithAxis = withAxis ?? throw new ArgumentNullException(nameof(withAxis));
        _Fields = new InspectorTextField[count];
        _ShownAxes = new float[count];

        _Grid = new MGGrid(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            ColumnSpacing = AxisSpacing,
        };
        _Grid.AddRow(GridLength.Auto);
        for (var axis = 0; axis < count; axis++)
        {
            _Grid.AddColumn(GridLength.CreateWeightedLength(1));
            var axisIndex = axis;
            var field = new InspectorTextField(window, 64, false, text => TryCommitAxis(axisIndex, text),
                () => _ShownAxes[axisIndex].ToString(CultureInfo.InvariantCulture));
            _Fields[axis] = field;

            var mark = new MGBorder(window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
            };
            mark.SetBorderThickness(new Thickness(3, 0, 0, 0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            mark.SetBorderBrush(new MGSolidFillBrush(AxisColors[axis]).AsUniformBorderBrush(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));
            mark.SetPadding(new Thickness(0), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            using (mark.AllowChangingContentTemporarily())
            {
                mark.SetContent(field.TextBox);
            }

            _Grid.TryAddChild(0, axis, mark);
            _FirstMark ??= mark;
        }
    }

    int IInspectorStackableValueEditor.MinimumValueWidth
    {
        get
        {
            var textBox = _Fields[0].TextBox;
            var text = textBox.TextBlockComponent.Element;
            var chrome = _FirstMark.BorderThickness.Width + _FirstMark.HorizontalPadding + textBox.HorizontalMarginAndPadding
                + textBox.BorderThickness.Width + text.HorizontalMarginAndPadding;
            var axisWidth = chrome + (int)Math.Ceiling(text.MeasureText(ReadableText, false, false).X);
            return _Count * axisWidth + (_Count - 1) * AxisSpacing;
        }
    }

    public override MGElement Element => _Grid;
    public int AxisCount => _Count;
    public static string AxisName(int axis) => AxisNames[axis];

    public override bool IsEditing
    {
        get
        {
            for (var axis = 0; axis < _Count; axis++)
            {
                if (_Fields[axis].IsEditing)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal InspectorTextField AxisField(int axis) => _Fields[axis];

    protected override void OnBound(IInspectorProperty<T> property)
    {
        for (var axis = 0; axis < _Count; axis++)
        {
            _Fields[axis].Attach();
        }
    }

    public override void CommitPendingEdit()
    {
        for (var axis = 0; axis < _Count; axis++)
        {
            _Fields[axis].CommitIfEditing();
        }
    }

    protected override void OnUnbinding()
    {
        _HasShownAxes = false;
        for (var axis = 0; axis < _Count; axis++)
        {
            _Fields[axis].Detach();
        }
    }

    protected override void Show(T value)
    {
        for (var axis = 0; axis < _Count; axis++)
        {
            var component = _GetAxis(value, axis);
            // Format only the axes that changed: formatting allocates the text.
            if (!_HasShownAxes || component != _ShownAxes[axis])
            {
                _ShownAxes[axis] = component;
                _Fields[axis].ShowRounded(InspectorNumberFormat.Rounded(component));
            }
            else
            {
                _Fields[axis].RestoreShownText();
            }
        }

        _HasShownAxes = true;
    }

    protected override void ShowMixed()
    {
        _HasShownAxes = false;
        for (var axis = 0; axis < _Count; axis++)
        {
            _Fields[axis].Show(MixedValueText);
        }
    }

    public override void SetReadOnly(bool isReadOnly)
    {
        for (var axis = 0; axis < _Count; axis++)
        {
            _Fields[axis].TextBox.IsReadonly = isReadOnly;
        }
    }

    private bool TryCommitAxis(int axis, string text)
    {
        // One field per axis: a comma never separates two components here.
        if (!InspectorNumberEditor<float>.TryRead(text, out var component))
        {
            SetUnreadableNumberError(text);
            return false;
        }

        var property = TypedProperty;
        if (property == null || property.IsReadOnly)
        {
            return false;
        }

        component = InspectorNumberEditor<float>.Clamp(component, property.Metadata);
        if (property is IInspectorMultiTargetProperty<T> multiTarget)
        {
            // Each object keeps its other axes: only the edited axis becomes the same for all of them.
            var withAxis = _WithAxis;
            ClearInputErrorMessage();
            var applied = multiTarget.TryUpdateEachValue(value => withAxis(value, axis, component));
            Refresh(true);
            return applied;
        }

        Commit(_WithAxis(property.GetValue(), axis, component));
        return true;
    }
}

/// <summary>Axis accessors of the vector types the default registry knows. Static methods: the delegates made from them capture nothing.</summary>
internal static class InspectorVectorAxes
{
    public static float Get(XnaVector2 value, int axis) => axis == 0 ? value.X : value.Y;
    public static XnaVector2 With(XnaVector2 value, int axis, float component)
    {
        if (axis == 0) value.X = component; else value.Y = component;
        return value;
    }

    public static float Get(XnaVector3 value, int axis) => axis switch { 0 => value.X, 1 => value.Y, _ => value.Z };
    public static XnaVector3 With(XnaVector3 value, int axis, float component)
    {
        switch (axis)
        {
            case 0: value.X = component; break;
            case 1: value.Y = component; break;
            default: value.Z = component; break;
        }

        return value;
    }

    public static float Get(XnaVector4 value, int axis) => axis switch { 0 => value.X, 1 => value.Y, 2 => value.Z, _ => value.W };
    public static XnaVector4 With(XnaVector4 value, int axis, float component)
    {
        switch (axis)
        {
            case 0: value.X = component; break;
            case 1: value.Y = component; break;
            case 2: value.Z = component; break;
            default: value.W = component; break;
        }

        return value;
    }

    public static float Get(Vector2 value, int axis) => value[axis];
    public static Vector2 With(Vector2 value, int axis, float component)
    {
        value[axis] = component;
        return value;
    }

    public static float Get(Vector3 value, int axis) => value[axis];
    public static Vector3 With(Vector3 value, int axis, float component)
    {
        value[axis] = component;
        return value;
    }

    public static float Get(Vector4 value, int axis) => value[axis];
    public static Vector4 With(Vector4 value, int axis, float component)
    {
        value[axis] = component;
        return value;
    }
}
