namespace MGUI.Core.UI.Inspector;

/// <summary>Shows the value as read-only text. Used when no editor is registered for a value type. It reads the value boxed:
/// a value-type property refreshed without a dedicated editor allocates.</summary>
public sealed class InspectorTextValueEditor : IInspectorValueEditor
{
    private readonly MGTextBlock _Text;
    private object _LastValue;
    private bool _HasValue;

    public InspectorTextValueEditor(MGWindow window)
    {
        _Text = new MGTextBlock(window, string.Empty, null, null, false)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public MGElement Element => _Text;
    public bool IsEditing => false;
    public IInspectorProperty Property { get; private set; }

    /// <summary>The text shown, for tests.</summary>
    public string Text => _Text.Text;

    public void Bind(IInspectorProperty property)
    {
        Property = property ?? throw new ArgumentNullException(nameof(property));
        _HasValue = false;
        _LastValue = null;
    }

    public void CommitPendingEdit()
    {
    }

    public void Unbind()
    {
        Property = null;
        _HasValue = false;
        _LastValue = null;
        _Text.Text = string.Empty;
    }

    public void Refresh(bool force)
    {
        if (Property == null)
        {
            return;
        }

        if (Property.HasMixedValues)
        {
            _HasValue = false;
            _Text.Text = "—";
            return;
        }

        var value = Property.GetBoxedValue();
        if (!force && _HasValue && Equals(value, _LastValue))
        {
            return;
        }

        _LastValue = value;
        _HasValue = true;
        _Text.Text = value?.ToString() ?? string.Empty;
    }
}
