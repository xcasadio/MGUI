using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI.Styling;
using MonoGame.Extended;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Helpers;

namespace MGUI.Core.UI;

//  Typing a color code in the text of the field (ADR-0082). The text box is a component made the first time it is asked for, so a
//  field that does not use it is the same as before.
public partial class MGColorField
{
    private MGTextBox _textEditor;
    private string _textBeforeEdit;
    private MGDesktop _editDesktop;

    /// <summary>False by default: a click anywhere opens the picker. True: a click on the text of the field
    /// (<see cref="ShowFieldTextInput"/>) edits it. Enter or leaving the box applies it, Escape drops it. The text is a hexadecimal
    /// code of 3, 4, 6 or 8 digits with or without "#", or a function or vector form of <see cref="ColorParser"/>.</summary>
    public bool IsTextEditable { get; set; }

    public bool IsEditingText { get; private set; }

    /// <summary>True while the typed text was refused: it stays in the box, outlined in red, and the value is unchanged.</summary>
    public bool HasTextError { get; private set; }

    /// <summary>The box the text is typed in, or null before the first edit.</summary>
    public MGTextBox TextEditor => _textEditor;

    public bool BeginTextEdit()
    {
        if (!IsTextEditable || !ShowFieldTextInput || IsReadOnly || !DerivedIsEnabled || IsEditingText)
        {
            return false;
        }

        if (Popup.IsOpen)
        {
            _ = Popup.CommitAndClose();
        }

        if (_textEditor == null)
        {
            CreateTextEditor();
        }

        _textBeforeEdit = IsMixed || !Value.HasValue ? string.Empty : GetDisplayText();
        _textEditor.SetText(_textBeforeEdit);
        _textEditor.ClearTextHistory();
        SetTextError(false);
        IsEditingText = true;
        _textEditor.Visibility = Visibility.Visible;
        _editDesktop = GetDesktop();
        _editDesktop.FocusedKeyboardHandlerChanged += OnFocusChangedWhileEditing;
        _focusPending = true;
        return true;
    }

    /// <summary>The box takes the keyboard once it has been laid out: shown in this update, it cannot take it yet.</summary>
    private bool _focusPending;

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        if (!_focusPending || _textEditor.LayoutBounds.Width <= 0)
        {
            return;
        }

        if (ReferenceEquals(_editDesktop.FocusedKeyboardHandler, _textEditor))
        {
            _focusPending = false;
            _textEditor.SelectAll();
        }
        else
        {
            _textEditor.Focus();
        }
    }

    /// <summary>Applies the typed text and ends the edit. False when the text is refused: the box then stays open.</summary>
    public bool CommitTextEdit()
    {
        if (!IsEditingText)
        {
            return false;
        }

        var text = _textEditor.Text ?? string.Empty;
        if (string.Equals(text, _textBeforeEdit, StringComparison.Ordinal))
        {
            EndTextEdit();
            return true;
        }

        if (!TryParseTypedText(text, out var value))
        {
            SetTextError(true);
            return false;
        }

        EndTextEdit();
        _ = Model.TrySetValue(value);
        return true;
    }

    /// <summary>Ends the edit without applying the typed text.</summary>
    public void CancelTextEdit()
    {
        if (IsEditingText)
        {
            EndTextEdit();
        }
    }

    //  A code of the usual forms keeps what it does not say: the alpha, and the intensity of a color above 1.
    private bool TryParseTypedText(string text, out ColorValue value)
    {
        var code = text.Trim();
        var isBareHex = code.Length is 3 or 4 or 6 or 8 && code.All(Uri.IsHexDigit);
        if (isBareHex)
        {
            code = "#" + code;
        }

        var format = DisplayFormat == ColorValueFormat.HexArgb ? ColorValueFormat.HexArgb : ColorValueFormat.HexRgba;
        if (!ColorParser.TryParse(code, format, out value))
        {
            return false;
        }

        if (!IsChannel(value.R) || !IsChannel(value.G) || !IsChannel(value.B) || !IsChannel(value.A))
        {
            return false;
        }

        //  Among different colors, the one still held is the last one shown: nothing of it is taken.
        var current = IsMixed ? null : Value;
        if (code[0] != '#')
        {
            //  A function or vector form says the alpha only with four arguments. It is refused when it goes above 1 in a field
            //  of colors that do not.
            if (value.IsHdr && !IsHdr && current is not { IsHdr: true })
            {
                return false;
            }

            var formSaysAlpha = code.StartsWith("rgba", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("Vector4", StringComparison.OrdinalIgnoreCase);
            value = new ColorValue(value.R, value.G, value.B, ShowAlpha && formSaysAlpha ? value.A : current?.A ?? 1f,
                current?.ColorSpace ?? value.ColorSpace);
            return true;
        }

        var saysAlpha = code.Length is 5 or 9;
        var alpha = ShowAlpha && saysAlpha ? value.A : current?.A ?? 1f;
        var intensity = current is { IsHdr: true } hdr ? Math.Max(1f, ColorHdrHelper.GetIntensity(hdr)) : 1f;
        value = new ColorValue(value.R * intensity, value.G * intensity, value.B * intensity, alpha, current?.ColorSpace ?? value.ColorSpace);
        return true;
    }

    private static bool IsChannel(float channel) => float.IsFinite(channel) && channel >= 0f;

    private static UIValueResolutionSource LocalLayoutValue
        => UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange);

    private void CreateTextEditor()
    {
        _textEditor = new MGTextBox(SelfOrParentWindow, 64)
        {
            AcceptsReturn = false,
            AcceptsTab = false,
            IsInspectorPropertyField = true,
            UseShiftZForRedo = true,
            MinLines = 1,
            MaxLines = 1,
            Visibility = Visibility.Collapsed,
        };
        _textEditor.SetPadding(new(3, 0, 3, 0), LocalLayoutValue);
        _textEditor.KeyboardHandler.Pressed += (_, e) =>
        {
            if (!IsEditingText || (e.IsHandled && !ReferenceEquals(e.HandledBy, _textEditor)))
            {
                return;
            }

            if (e.Key == Keys.Enter)
            {
                _ = CommitTextEdit();
                e.SetHandledBy(_textEditor, false);
            }
            else if (e.Key == Keys.Escape)
            {
                CancelTextEdit();
                e.SetHandledBy(_textEditor, false);
            }
        };
        _textEditor.TextChanged += (_, _) => SetTextError(false);
        AddComponent(new MGComponent<MGTextBox>(_textEditor, ComponentUpdatePriority.BeforeContents, ComponentDrawPriority.AfterContents,
            false, false, false, false, false, false, false,
            (available, _) =>
            {
                var bounds = ApplyAlignment(available, HorizontalAlignment, VerticalAlignment, new Size(FieldWidth, FieldHeight));
                var textBounds = GetTextBounds(bounds);
                return new Rectangle(textBounds.X, bounds.Y, textBounds.Width, bounds.Height);
            }));
    }

    private void SetTextError(bool hasError)
    {
        if (_textEditor == null || HasTextError == hasError)
        {
            return;
        }

        HasTextError = hasError;
        if (hasError)
        {
            _errorBorder ??= new MGUniformBorderBrush(new MGSolidFillBrush(Color.Red));
            _borderBeforeError = _textEditor.BorderBrush;
            _textEditor.SetBorderBrushTagged(_errorBorder, LocalLayoutValue);
        }
        else
        {
            _textEditor.SetBorderBrushTagged(_borderBeforeError, LocalLayoutValue);
        }
    }

    private IBorderBrush _errorBorder;
    private IBorderBrush _borderBeforeError;

    private void OnFocusChangedWhileEditing(object sender, EventArgs<MGElement> e)
    {
        if (ReferenceEquals(e.PreviousValue, _textEditor) && !ReferenceEquals(e.NewValue, _textEditor) && !CommitTextEdit())
        {
            CancelTextEdit();
        }
    }

    private void EndTextEdit()
    {
        IsEditingText = false;
        _focusPending = false;
        SetTextError(false);
        _editDesktop.FocusedKeyboardHandlerChanged -= OnFocusChangedWhileEditing;
        _textEditor.ClearTextHistory();
        _textEditor.Visibility = Visibility.Collapsed;
        if (ReferenceEquals(_editDesktop.FocusedKeyboardHandler, _textEditor))
        {
            _editDesktop.ClearKeyboardFocus();
        }
    }
}
