using Microsoft.Xna.Framework;
using MGUI.Shared.Helpers;
using MonoGame.Extended;
using System.Diagnostics;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Styling;
using MGUI.Core.UI.Brushes.FillBrushes;

namespace MGUI.Core.UI;

public class MGSlider : MGElement
{
    internal static float GetNavigationStep(float minimum, float maximum, bool useDiscreteValues, float? discreteValueInterval)
    {
        if (useDiscreteValues && discreteValueInterval.HasValue && discreteValueInterval.Value > 0)
        {
            return discreteValueInterval.Value;
        }

        var interval = maximum - minimum;
        return interval > 0 ? interval / 10f : 1f;
    }

    #region Value
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float _Minimum;
    /// <summary>The inclusive minimum that <see cref="Value"/> can be set to.<para/>
    /// To set this value, use <see cref="SetRange(float, float)"/></summary>
    public float Minimum {
        get => _Minimum;
        //  This setter is mainly intended for use by XAML DataBindings
        set => SetRange(value, Maximum, false);
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float _Maximum;
    /// <summary>The inclusive maximum that <see cref="Value"/> can be set to.<para/>
    /// To set this value, use <see cref="SetRange(float, float)"/></summary>
    public float Maximum {
        get => _Maximum;
        //  This setter is mainly intended for use by XAML DataBindings
        set => SetRange(Minimum, value, false);
    }

    public void SetRange(float Minimum, float Maximum) => SetRange(Minimum, Maximum, true);
    private void SetRange(float Minimum, float Maximum, bool ValidateNotGreaterThanMax)
    {
        if (this.Minimum != Minimum || this.Maximum != Maximum)
        {
            if (ValidateNotGreaterThanMax && Minimum > Maximum)
            {
                throw new ArgumentException($"{nameof(MGSlider)}.{nameof(Minimum)} cannot be greater than {nameof(MGSlider)}.{nameof(Maximum)}");
            }

            var PreviousMin = this.Minimum;
            var PreviousMax = this.Maximum;

            var MinimumChanged = false;
            if (_Minimum != Minimum)
            {
                _Minimum = Minimum;
                MinimumChanged = true;
            }

            var MaximumChanged = false;
            if (_Maximum != Maximum)
            {
                _Maximum = Maximum;
                MaximumChanged = true;
            }

            UpdateValueLabelTemplate();

            if (this.Minimum <= this.Maximum)
            {
                _ = SetValue(Value);
            }

            if (MinimumChanged)
            {
                NotifyPropertyChanged(nameof(Minimum));
            }

            if (MaximumChanged)
            {
                NotifyPropertyChanged(nameof(Maximum));
            }

            NotifyPropertyChanged(nameof(Interval));
            NotifyPropertyChanged(nameof(CanDrawTickMarks));

            IntervalChanged?.Invoke(this, new(new(PreviousMin, PreviousMax), new(this.Minimum, this.Maximum)));
        }
    }

    /// <summary>Invoked when either <see cref="Minimum"/> or <see cref="Maximum"/> changes.</summary>
    public event EventHandler<EventArgs<FloatRange>> IntervalChanged;

    /// <summary>Convenience property that simply returns: <see cref="Maximum"/> - <see cref="Minimum"/></summary>
    public float Interval => Maximum - Minimum;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float _Value;
    /// <summary>The current value that this <see cref="MGSlider"/> is set to.<para/>
    /// To set this value, use <see cref="SetValue(float)"/></summary>
    public float Value { get => _Value; set => SetValue(value); }
    /// <summary>See also: <see cref="GetActualValue(float)"/></summary>
    public float SetValue(float DesiredValue)
    {
        var ActualValue = GetActualValue(DesiredValue);
        if (Value != ActualValue)
        {
            var Previous = Value;
            _Value = ActualValue;
            NotifyPropertyChanged(nameof(Value));
            UpdateValueLabelText();
            var Current = Value;
            ValueChanged?.Invoke(this, new(Previous, Current));
            ValueChangedNonAlloc?.Invoke(this, (Previous, Current));
        }
        return ActualValue;
    }

    /// <summary>Invoked when <see cref="Value"/> changes, after the value label is updated.<para/>
    /// Allocates one <see cref="EventArgs{TProperty}"/> per change while it has subscribers: a subscriber that runs every frame
    /// (for example while the thumb is dragged) should use <see cref="ValueChangedNonAlloc"/> instead.</summary>
    public event EventHandler<EventArgs<float>> ValueChanged;

    /// <summary>Allocation-free counterpart of <see cref="ValueChanged"/>: invoked right after it, with the same previous and new values
    /// passed by value.</summary>
    public event EventHandler<(float PreviousValue, float NewValue)> ValueChangedNonAlloc;

    /// <summary>Returns a valid value for <see cref="Value"/>.<para/>
    /// The given <paramref name="DesiredValue"/> will be clamped to the range [<see cref="Minimum"/>, <see cref="Maximum"/>],<br/>
    /// and set to a valid multiple of <see cref="DiscreteValueInterval"/> if <see cref="UseDiscreteValues"/>==true<para/>
    /// While the range is inverted (<see cref="Minimum"/> greater than <see cref="Maximum"/>, possible when the two are set one after the
    /// other), no value is valid: the current <see cref="Value"/> is returned, so that it is kept until the range is valid again.</summary>
    public float GetActualValue(float DesiredValue)
    {
        if (Minimum > Maximum)
        {
            return Value;
        }

        var Result = Math.Clamp(DesiredValue, Minimum, Maximum);

        if (UseDiscreteValues && DiscreteValueInterval.HasValue)
        {
            if (!Result.IsAlmostEqual(Minimum) && !Result.IsAlmostEqual(Maximum))
            {
                //  Round to the nearest multiple of the DiscreteValueInterval (starting from Minimum, rather than from 0)
                //  EX: Minimum=2, Interval=0.35, Value=3.3         Round( (3.3-2)/.35 ) = 4            4 * .35 + 2 = 3.4
                Result = (int)Math.Round((Result - Minimum) / DiscreteValueInterval.Value, MidpointRounding.ToEven) * DiscreteValueInterval.Value + Minimum;
            }
        }

        return Result;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _UseDiscreteValues;
    /// <summary>If true, <see cref="Value"/> will snap to the nearest multiple of the given <see cref="DiscreteValueInterval"/>.<para/>
    /// If false, <see cref="Value"/> is continuous and can be any numeric value in the inclusive range [<see cref="Minimum"/>,<see cref="Maximum"/>].</summary>
    public bool UseDiscreteValues
    {
        get => _UseDiscreteValues;
        set
        {
            if (_UseDiscreteValues != value)
            {
                _UseDiscreteValues = value;
                if (UseDiscreteValues)
                {
                    _ = SetValue(Value);
                }

                NotifyPropertyChanged(nameof(UseDiscreteValues));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float? _DiscreteValueInterval;
    /// <summary>Only relevant if <see cref="UseDiscreteValues"/> is true. Represents the interval that <see cref="Value"/> will snap to.</summary>
    public float? DiscreteValueInterval
    {
        get => _DiscreteValueInterval;
        set
        {
            if (_DiscreteValueInterval != value)
            {
                _DiscreteValueInterval = value;
                if (UseDiscreteValues)
                {
                    _ = SetValue(Value);
                }

                NotifyPropertyChanged(nameof(DiscreteValueInterval));
            }
        }
    }
    #endregion Value

    #region Number Line
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsHoveringNumberLine;
    public bool IsHoveringNumberLine
    {
        get => _IsHoveringNumberLine;
        private set
        {
            if (_IsHoveringNumberLine != value)
            {
                _IsHoveringNumberLine = value;
                NotifyPropertyChanged(nameof(IsHoveringNumberLine));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _NumberLineSize;
    /// <summary>If <see cref="Orientation"/>==<see cref="Orientation.Horizontal"/>, this represents the height of the number line. Else it is the width.</summary>
    public int NumberLineSize
    {
        get => _NumberLineSize;
        set
        {
            if (_NumberLineSize != value)
            {
                _NumberLineSize = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(NumberLineSize));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _NumberLineBorderThickness;
    public Thickness NumberLineBorderThickness
    {
        get => _NumberLineBorderThickness;
        set
        {
            if (!_NumberLineBorderThickness.Equals(value))
            {
                _NumberLineBorderThickness = value;
                NotifyPropertyChanged(nameof(NumberLineBorderThickness));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IBorderBrush _NumberLineBorderBrush;
    public IBorderBrush NumberLineBorderBrush
    {
        get => _NumberLineBorderBrush;
        set
        {
            if (_NumberLineBorderBrush != value)
            {
                _NumberLineBorderBrush = value;
                NotifyPropertyChanged(nameof(NumberLineBorderBrush));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IFillBrush _NumberLineFillBrush;
    public IFillBrush NumberLineFillBrush
    {
        get => _NumberLineFillBrush;
        set
        {
            if (_NumberLineFillBrush != value)
            {
                _NumberLineFillBrush = value;
                NotifyPropertyChanged(nameof(NumberLineFillBrush));
                NotifyPropertyChanged(nameof(ActualNumberLineFillBrush));
            }
        }
    }

    public IFillBrush ActualNumberLineFillBrush => NumberLineFillBrush ?? Foreground;
    #endregion Number Line

    #region Ticks
    /// <summary>The default size of the tick marks along the direction that the slider is oriented.<br/>
    /// (Represents the Width if <see cref="Orientation"/>==<see cref="Orientation.Horizontal"/>. Else represents the Height)</summary>
    private const int DefaultTickPrimarySize = 2;
    /// <summary>The default size of the tick marks along the opposite direction that the slider is oriented.<br/>
    /// (Represents the Height if <see cref="Orientation"/>==<see cref="Orientation.Vertical"/>. Else represents the Width)</summary>
    private const int DefaultTickSecondarySize = 18;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float? _TickFrequency;
    public float? TickFrequency
    {
        get => _TickFrequency;
        set
        {
            if (_TickFrequency != value)
            {
                _TickFrequency = value;
                NotifyPropertyChanged(nameof(TickFrequency));
                NotifyPropertyChanged(nameof(CanDrawTickMarks));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _DrawTicks;
    /// <summary>True if tick marks should be drawn at the given <see cref="TickFrequency"/> interval along the number line.<para/>
    /// Only relevant if <see cref="TickFrequency"/> is specified.<para/>
    /// See also: <see cref="CanDrawTickMarks"/>, <see cref="TickWidth"/></summary>
    public bool DrawTicks
    {
        get => _DrawTicks;
        set
        {
            if (_DrawTicks != value)
            {
                _DrawTicks = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(DrawTicks));
                NotifyPropertyChanged(nameof(CanDrawTickMarks));
            }
        }
    }

    private const int MaxTickCount = 100;
    public bool CanDrawTickMarks => TickFrequency.HasValue && TickFrequency.Value > 0 && Interval >= 0 && Interval / TickFrequency.Value <= MaxTickCount;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _TickWidth;
    /// <summary>The width of each tick mark. Only relevant if <see cref="DrawTicks"/>==true.<para/>
    /// If null, uses <see cref="DefaultTickPrimarySize"/> or <see cref="DefaultTickSecondarySize"/>, depending on <see cref="Orientation"/>.<para/>
    /// See also: <see cref="ActualTickWidth"/></summary>
    public int? TickWidth
    {
        get => _TickWidth;
        set
        {
            if (_TickWidth != value)
            {
                _TickWidth = value;
                if (DrawTicks)
                {
                    LayoutChanged(this, true);
                }

                NotifyPropertyChanged(nameof(TickWidth));
                NotifyPropertyChanged(nameof(ActualTickWidth));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _TickHeight;
    /// <summary>The height of each tick mark. Only relevant if <see cref="DrawTicks"/>==true.<para/>
    /// If null, uses <see cref="DefaultTickPrimarySize"/> or <see cref="DefaultTickSecondarySize"/>, depending on <see cref="Orientation"/>.<para/>
    /// See also: <see cref="ActualTickHeight"/></summary>
    public int? TickHeight
    {
        get => _TickHeight;
        set
        {
            if (_TickHeight != value)
            {
                _TickHeight = value;
                if (DrawTicks)
                {
                    LayoutChanged(this, true);
                }

                NotifyPropertyChanged(nameof(TickHeight));
                NotifyPropertyChanged(nameof(ActualTickHeight));
            }
        }
    }

    public int ActualTickWidth => TickWidth ?? (IsHorizontal ? DefaultTickPrimarySize : IsVertical ? DefaultTickSecondarySize : throw new NotImplementedException());
    public int ActualTickHeight => TickHeight ?? (IsHorizontal ? DefaultTickSecondarySize : IsVertical ? DefaultTickPrimarySize : throw new NotImplementedException());

    /*
    /// <summary>True if the numeric values should be drawn at the given <see cref="TickFrequency"/> interval under the number line.<para/>
    /// Only relevant if <see cref="TickFrequency"/> is specified.</summary>
    public bool DrawTickValues { get; set; }*/

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _TickBorderThickness;
    public Thickness TickBorderThickness
    {
        get => _TickBorderThickness;
        set
        {
            if (!_TickBorderThickness.Equals(value))
            {
                _TickBorderThickness = value;
                NotifyPropertyChanged(nameof(TickBorderThickness));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IBorderBrush _TickBorderBrush;
    public IBorderBrush TickBorderBrush
    {
        get => _TickBorderBrush;
        set
        {
            if (_TickBorderBrush != value)
            {
                _TickBorderBrush = value;
                NotifyPropertyChanged(nameof(TickBorderBrush));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IFillBrush _TickFillBrush;
    public IFillBrush TickFillBrush
    {
        get => _TickFillBrush;
        set
        {
            if (_TickFillBrush != value)
            {
                _TickFillBrush = value;
                NotifyPropertyChanged(nameof(TickFillBrush));
                NotifyPropertyChanged(nameof(ActualTickFillBrush));
            }
        }
    }

    public IFillBrush ActualTickFillBrush => TickFillBrush ?? Foreground;
    #endregion Ticks

    #region Thumb
    /// <summary>The default size of the thumb along the direction that the slider is oriented.<br/>
    /// (Represents the Width if <see cref="Orientation"/>==<see cref="Orientation.Horizontal"/>. Else represents the Height)</summary>
    private const int DefaultThumbPrimarySize = 12;
    /// <summary>The default size of the thumb along the opposite direction that the slider is oriented.<br/>
    /// (Represents the Height if <see cref="Orientation"/>==<see cref="Orientation.Vertical"/>. Else represents the Width)</summary>
    private const int DefaultThumbSecondarySize = 24;

    public bool IsHoveringThumb { get; private set; } = false;
    public bool IsDraggingThumb { get; private set; } = false;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _ThumbWidth;
    /// <summary>The width of the thumb.<para/>
    /// If null, uses <see cref="DefaultThumbPrimarySize"/> or <see cref="DefaultThumbPrimarySize"/>, depending on <see cref="Orientation"/>.<para/>
    /// See also: <see cref="ActualThumbWidth"/></summary>
    public int? ThumbWidth
    {
        get => _ThumbWidth;
        set
        {
            if (_ThumbWidth != value)
            {
                _ThumbWidth = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ThumbWidth));
                NotifyPropertyChanged(nameof(ActualThumbWidth));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _ThumbHeight;
    /// <summary>The height of the thumb.<para/>
    /// If null, uses <see cref="DefaultThumbPrimarySize"/> or <see cref="DefaultThumbPrimarySize"/>, depending on <see cref="Orientation"/>.<para/>
    /// See also: <see cref="ActualThumbHeight"/></summary>
    public int? ThumbHeight
    {
        get => _ThumbHeight;
        set
        {
            if (_ThumbHeight != value)
            {
                _ThumbHeight = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ThumbHeight));
                NotifyPropertyChanged(nameof(ActualThumbHeight));
            }
        }
    }

    public int ActualThumbWidth => ThumbWidth ?? (IsHorizontal ? DefaultThumbPrimarySize : IsVertical ? DefaultThumbSecondarySize : throw new NotImplementedException());
    public int ActualThumbHeight => ThumbHeight ?? (IsHorizontal ? DefaultThumbSecondarySize : IsVertical ? DefaultThumbPrimarySize : throw new NotImplementedException());

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _ThumbBorderThickness;
    public Thickness ThumbBorderThickness
    {
        get => _ThumbBorderThickness;
        set
        {
            if (!_ThumbBorderThickness.Equals(value))
            {
                _ThumbBorderThickness = value;
                NotifyPropertyChanged(nameof(ThumbBorderThickness));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IBorderBrush _ThumbBorderBrush;
    public IBorderBrush ThumbBorderBrush
    {
        get => _ThumbBorderBrush;
        set
        {
            if (_ThumbBorderBrush != value)
            {
                _ThumbBorderBrush = value;
                NotifyPropertyChanged(nameof(ThumbBorderBrush));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IFillBrush _ThumbFillBrush;
    public IFillBrush ThumbFillBrush
    {
        get => _ThumbFillBrush;
        set
        {
            if (_ThumbFillBrush != value)
            {
                _ThumbFillBrush = value;
                NotifyPropertyChanged(nameof(ThumbFillBrush));
                NotifyPropertyChanged(nameof(ActualThumbFillBrush));
            }
        }
    }

    public IFillBrush ActualThumbFillBrush => ThumbFillBrush ?? Foreground;
    #endregion Thumb

    #region Orientation
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Orientation _Orientation;
    public Orientation Orientation
    {
        get => _Orientation;
        set
        {
            if (_Orientation != value)
            {
                _Orientation = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(Orientation));
                NotifyPropertyChanged(nameof(IsHorizontal));
                NotifyPropertyChanged(nameof(IsVertical));
                NotifyPropertyChanged(nameof(ActualTickWidth));
                NotifyPropertyChanged(nameof(ActualTickHeight));
                NotifyPropertyChanged(nameof(ActualThumbWidth));
                NotifyPropertyChanged(nameof(ActualThumbHeight));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsHorizontal => Orientation == Orientation.Horizontal;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsVertical => Orientation == Orientation.Vertical;
    #endregion Orientation

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VisualStateFillBrush _FocusBrush;
    /// <summary>A brush that is rendered overtop of this <see cref="MGSlider"/> while hovering, dragging, or pressing it.<br/>
    /// Only the <see cref="VisualStateBrush{TDataType}.FocusedColor"/>, <see cref="VisualStateBrush{TDataType}.PressedModifierType"/>, and <see cref="VisualStateBrush{TDataType}.PressedModifier"/> are used.</summary>
    public VisualStateFillBrush FocusBrush
    {
        get => _FocusBrush;
        set
        {
            if (_FocusBrush != value)
            {
                _FocusBrush = value;
                NotifyPropertyChanged(nameof(FocusBrush));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IFillBrush _Foreground;
    /// <summary>The fallback <see cref="IFillBrush"/> for drawing the number line, ticks, or the thumb if they don't have an explicit <see cref="IFillBrush"/> specified.<para/>
    /// See also: <see cref="NumberLineFillBrush"/>, <see cref="TickFillBrush"/>, <see cref="ThumbFillBrush"/></summary>
    public IFillBrush Foreground
    {
        get => _Foreground;
        set
        {
            if (_Foreground != value)
            {
                _Foreground = value;
                NotifyPropertyChanged(nameof(Foreground));
                NotifyPropertyChanged(nameof(ActualNumberLineFillBrush));
                NotifyPropertyChanged(nameof(ActualTickFillBrush));
                NotifyPropertyChanged(nameof(ActualThumbFillBrush));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AcceptsMouseScrollWheel;
    /// <summary>If true, the slider value can be modified by using the mouse scroll wheel while hovering the number line portion.<para/>
    /// Default value: false</summary>
    public bool AcceptsMouseScrollWheel
    {
        get => _AcceptsMouseScrollWheel;
        set
        {
            if (_AcceptsMouseScrollWheel != value)
            {
                _AcceptsMouseScrollWheel = value;
                NotifyPropertyChanged(nameof(AcceptsMouseScrollWheel));
            }
        }
    }

    #region Show Value Label
    /// <summary>Provides direct access to the textblock component that displays the current value when <see cref="ShowValueLabel"/> is true.</summary>
    public MGComponent<MGTextBlock> ValueLabelComponent { get; }
    private MGTextBlock ValueLabelElement { get; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ShowValueLabel;
    /// <summary>If true, the current value is displayed as text beside the track: on the right of a horizontal slider, under a vertical one.<para/>
    /// Default value: false<para/>
    /// See also: <see cref="ValueLabelFormat"/></summary>
    public bool ShowValueLabel
    {
        get => _ShowValueLabel;
        set
        {
            if (_ShowValueLabel != value)
            {
                _ShowValueLabel = value;
                ValueLabelElement.Visibility = ShowValueLabel ? Visibility.Visible : Visibility.Collapsed;
                UpdateValueLabelText();
                UpdateValueLabelTemplate();
                NotifyPropertyChanged(nameof(ShowValueLabel));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _ValueLabelFormat;
    /// <summary>Only relevant if <see cref="ShowValueLabel"/> is true.<para/>
    /// A numeric format string used when displaying <see cref="Value"/>.<para/>
    /// Default value: "F0"<para/>
    /// See also: <see href="https://learn.microsoft.com/en-us/dotnet/standard/base-types/standard-numeric-format-strings"/></summary>
    public string ValueLabelFormat
    {
        get => _ValueLabelFormat;
        set
        {
            if (_ValueLabelFormat != value)
            {
                _ValueLabelFormat = value;
                UpdateValueLabelText();
                UpdateValueLabelTemplate();
                NotifyPropertyChanged(nameof(ValueLabelFormat));
            }
        }
    }

    private IFormatProvider _ValueLabelProvider;
    /// <summary>The culture the value label is written in; null follows the culture of the PC. Internal: set by a host editor assembly,
    /// whose numbers are all written with a point.</summary>
    internal IFormatProvider ValueLabelProvider
    {
        get => _ValueLabelProvider;
        set
        {
            if (_ValueLabelProvider != value)
            {
                _ValueLabelProvider = value;
                UpdateValueLabelText();
                UpdateValueLabelTemplate();
            }
        }
    }

    /// <summary>Reused by <see cref="UpdateValueLabelText"/> to format <see cref="Value"/> without allocating, so that a change which
    /// leaves the displayed text as it was (for example "F0" from 3.2 to 3.4) builds no string.</summary>
    private readonly char[] ValueLabelFormatBuffer = new char[64];

    private void UpdateValueLabelText()
    {
        if (ShowValueLabel)
        {
            var Format = ValueLabelFormat ?? "F0";
            if (Value.TryFormat(ValueLabelFormatBuffer, out var CharsWritten, Format, ValueLabelProvider))
            {
                var Formatted = ValueLabelFormatBuffer.AsSpan(0, CharsWritten);
                if (!Formatted.SequenceEqual(ValueLabelElement.Text))
                {
                    ValueLabelElement.Text = new string(Formatted);
                }
            }
            else
            {
                ValueLabelElement.Text = Value.ToString(Format);
            }
        }
    }
    /// <summary>The text the room of the value label is measured with: the longer of the two bounds, every digit replaced by an 8, so that
    /// the track keeps its length while the value changes.</summary>
    private string _ValueLabelTemplate = string.Empty;
    /// <summary>The room taken from the track for the value label, on the right of a horizontal slider or under a vertical one.</summary>
    private int _ValueLabelExtent;

    private void UpdateValueLabelTemplate()
    {
        if (ValueLabelElement == null)
        {
            return;
        }

        var Template = string.Empty;
        if (ShowValueLabel)
        {
            var Format = ValueLabelFormat ?? "F0";
            var Low = Minimum.ToString(Format, ValueLabelProvider);
            var High = Maximum.ToString(Format, ValueLabelProvider);
            var Longer = Low.Length > High.Length ? Low : High;
            Template = string.Create(Longer.Length, Longer, static (Characters, Source) =>
            {
                for (var i = 0; i < Characters.Length; i++)
                {
                    Characters[i] = char.IsAsciiDigit(Source[i]) ? '8' : Source[i];
                }
            });
        }

        if (Template != _ValueLabelTemplate)
        {
            _ValueLabelTemplate = Template;
            LayoutChanged(this, true);
        }
    }

    /// <summary>The size of the room of the value label, empty when no value is shown.</summary>
    private Size MeasureValueLabelRoom()
    {
        if (!ShowValueLabel)
        {
            return new Size(0, 0);
        }

        var Text = ValueLabelElement.MeasureText(_ValueLabelTemplate, ValueLabelElement.IsBold, ValueLabelElement.IsItalic);
        var LabelPadding = ValueLabelElement.Padding;
        return new Size((int)Math.Ceiling(Text.X) + LabelPadding.Width, (int)Math.Ceiling(Text.Y) + LabelPadding.Height);
    }

    /// <summary>The width a horizontal slider needs for a track of <paramref name="TrackWidth"/> pixels: the track, the thumb, the room of
    /// the value label and the margin and padding. For a host that chooses a layout from widths (an Inspector row).</summary>
    internal int GetWidthForTrack(int TrackWidth)
        => TrackWidth + ActualThumbWidth + MeasureValueLabelRoom().Width + HorizontalMarginAndPadding;

    private Rectangle WithoutValueLabelRoom(Rectangle Bounds)
        => Orientation == Orientation.Horizontal
            ? new(Bounds.Left, Bounds.Top, Math.Max(0, Bounds.Width - _ValueLabelExtent), Bounds.Height)
            : new(Bounds.Left, Bounds.Top, Bounds.Width, Math.Max(0, Bounds.Height - _ValueLabelExtent));
    #endregion Show Value Label

    public MGSlider(MGWindow Window, float Minimum, float Maximum, float Value)
        : this(Window, Minimum, Maximum, Value, false, null, MGUniformBorderBrush.Black, Orientation.Horizontal) { }

    public MGSlider(MGWindow Window, float Minimum, float Maximum, float Value, bool DrawTicks, float? TickFrequency,
        IBorderBrush BorderBrush, Orientation Orientation)
        : base(Window, MGElementType.Slider)
    {
        using (BeginInitializing())
        {
            IsFocusable = true;
            var Theme = GetTheme();

            SetRange(Minimum, Maximum);
            SetValue(Value);

            FocusBrush = Theme.SliderOverlay.GetValue(true);
            Foreground = Theme.SliderForeground.GetValue(true);

            NumberLineSize = 8;
            NumberLineFillBrush = null;
            NumberLineBorderBrush = BorderBrush;
            NumberLineBorderThickness = new(1);

            this.DrawTicks = DrawTicks;
            this.TickFrequency = TickFrequency;
            UseDiscreteValues = DrawTicks;
            DiscreteValueInterval = TickFrequency;

            TickFillBrush = null;
            TickBorderBrush = BorderBrush;
            TickBorderThickness = new(0);

            ThumbFillBrush = Theme.SliderThumbFillBrush.GetValue(true);
            ThumbBorderBrush = BorderBrush;
            ThumbBorderThickness = new(1);

            this.Orientation = Orientation;
            if (Orientation == Orientation.Horizontal)
            {
                MinWidth = DefaultThumbPrimarySize * 4;
                VerticalAlignment = VerticalAlignment.Top;
            }
            else if (Orientation == Orientation.Vertical)
            {
                SetMinHeight(DefaultThumbPrimarySize * 4, UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
                HorizontalAlignment = HorizontalAlignment.Left;
            }
            else
            {
                throw new NotImplementedException($"Unrecognized {nameof(Orientation)}: {Orientation}");
            }

            AcceptsMouseScrollWheel = false;

            ValueLabelElement = new(Window, "", null, Theme.FontSettings.SmallFontSize);
            ValueLabelComponent = new(ValueLabelElement, ComponentUpdatePriority.AfterContents, ComponentDrawPriority.BeforeContents,
                true, true, false, false, false, false, false,
                (AvailableBounds, ComponentSize) => Orientation == Orientation.Vertical
                    ? ApplyAlignment(AvailableBounds, HorizontalAlignment.Center, VerticalAlignment.Bottom, ComponentSize.Size)
                    : ApplyAlignment(AvailableBounds, HorizontalAlignment.Right, VerticalAlignment.Center, ComponentSize.Size));
            ValueLabelElement.SetPadding(new(2, 1), UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            AddComponent(ValueLabelComponent);

            ValueLabelFormat = "F0";
            ShowValueLabel = false;

            MouseHandler.LMBPressedInside += (sender, e) =>
            {
                var Position = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
                _TrackPressedAt = RecentStretchedNumberLineBounds.ContainsInclusive(Position) ? e.PressedAt : null;
            };

            MouseHandler.LMBReleasedInside += (sender, e) =>
            {
                //  Only a press this slider received on its track is a click of it (ADR-0079).
                if (IsHoveringNumberLine && _TrackPressedAt == e.PressedArgs.PressedAt)
                {
                    e.SetHandledBy(this, false);
                    HandleSliderInput(ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position).ToVector2());
                }
            };

            MouseHandler.MovedOutside += (sender, e) =>
            {
                IsHoveringNumberLine = false;
                IsHoveringThumb = false;
            };

            MouseHandler.DragStart += (sender, e) =>
            {
                if (e.IsLMB && IsHoveringThumb)
                {
                    IsDraggingThumb = true;
                    e.SetHandledBy(this, false);
                }
            };

            MouseHandler.DragEnd += (sender, e) =>
            {
                if (e.IsLMB)
                {
                    IsDraggingThumb = false;
                }
            };

            MouseHandler.Dragged += (sender, e) =>
            {
                if (e.IsLMB && IsDraggingThumb)
                {
                    HandleSliderInput(ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position).ToVector2());
                }
            };

            MouseHandler.Scrolled += (sender, e) =>
            {
                if (AcceptsMouseScrollWheel && IsHoveringNumberLine && DiscreteValueInterval.HasValue)
                {
                    if (e.ScrollWheelDelta < 0 && !this.Value.IsAlmostEqual(Minimum))
                    {
                        SetValue(this.Value - DiscreteValueInterval.Value);
                        e.SetHandledBy(this, false);
                    }
                    else if (e.ScrollWheelDelta > 0 && !this.Value.IsAlmostEqual(Maximum))
                    {
                        SetValue(this.Value + DiscreteValueInterval.Value);
                        e.SetHandledBy(this, false);
                    }
                }
            };
        }
    }

    private bool TryAdjustValue(float delta)
    {
        var previousValue = Value;
        SetValue(Value + delta);
        return !Value.IsAlmostEqual(previousValue);
    }

    public override bool TryHandleNavigationAction(UINavigationAction action)
    {
        var step = GetNavigationStep(Minimum, Maximum, UseDiscreteValues, DiscreteValueInterval);
        var largeStep = step * 5f;

        return action switch
        {
            UINavigationAction.MoveLeft when IsHorizontal => TryAdjustValue(-step),
            UINavigationAction.MoveRight when IsHorizontal => TryAdjustValue(step),
            UINavigationAction.MoveUp when IsVertical => TryAdjustValue(-step),
            UINavigationAction.MoveDown when IsVertical => TryAdjustValue(step),
            UINavigationAction.Decrement => TryAdjustValue(-step),
            UINavigationAction.Increment => TryAdjustValue(step),
            UINavigationAction.PageUp => TryAdjustValue(-largeStep),
            UINavigationAction.PageDown => TryAdjustValue(largeStep),
            UINavigationAction.Home => TryAdjustValue(Minimum - Value),
            UINavigationAction.End => TryAdjustValue(Maximum - Value),
            _ => false
        };
    }

    protected override void CollectBorderBrushes(List<IBorderBrush> Brushes)
    {
        base.CollectBorderBrushes(Brushes);
        Brushes.Add(NumberLineBorderBrush);
        Brushes.Add(TickBorderBrush);
        Brushes.Add(ThumbBorderBrush);
    }

    /// <inheritdoc/>
    protected override void CollectFillBrushes(List<IFillBrush> Brushes)
    {
        base.CollectFillBrushes(Brushes);
        Brushes.Add(NumberLineFillBrush);
        Brushes.Add(TickFillBrush);
        Brushes.Add(ThumbFillBrush);
        //  Foreground is the fallback of the Actual* brushes; add it once here, never through the Actual* wrappers, so it is ticked once per frame.
        Brushes.Add(Foreground);
    }

    /// <inheritdoc/>
    protected override void CollectVisualStateFillBrushes(List<VisualStateFillBrush> Brushes)
    {
        base.CollectVisualStateFillBrushes(Brushes);
        Brushes.Add(FocusBrush);
    }

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        if (IsHitTestVisible && !RecentDrawWasClipped)
        {
            var LayoutSpacePosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, InputTracker.Mouse.CurrentPosition);
            IsHoveringNumberLine = RecentStretchedNumberLineBounds.ContainsInclusive(LayoutSpacePosition);
            IsHoveringThumb = RecentThumbBounds.GetExpanded(5).ContainsInclusive(LayoutSpacePosition);
        }
    }

    /// <summary>When the button went down on the track of this slider; null when the last press it received was beside it.</summary>
    private TimeSpan? _TrackPressedAt;

    private void HandleSliderInput(Vector2 CursorPosition)
    {
        var NumberLineBounds = ComputeNumberLineBounds(LayoutBounds);
        //  The room of the value label and the thumb can leave no track: a position on it then stands for no value.
        if (Orientation == Orientation.Horizontal ? NumberLineBounds.Width <= 0 : NumberLineBounds.Height <= 0)
        {
            return;
        }

        if (Orientation == Orientation.Horizontal)
        {
            var Percent = (CursorPosition.X - NumberLineBounds.Left) / NumberLineBounds.Width;
            SetValue(Minimum + Percent * Interval);
        }
        else if (Orientation == Orientation.Vertical)
        {
            var Percent = (CursorPosition.Y - NumberLineBounds.Top) / NumberLineBounds.Height;
            SetValue(Minimum + Percent * Interval);
        }
        else
        {
            throw new NotImplementedException($"Unrecognized {nameof(Orientation)}: {Orientation}");
        }
    }

    public override Thickness MeasureSelfOverride(Size AvailableSize, out Thickness SharedSize)
    {
        SharedSize = new(0);

        int Width;
        int Height;
        if (Orientation == Orientation.Horizontal)
        {
            Width = ActualThumbWidth * 2;
            Height = Math.Max(ActualThumbHeight, NumberLineSize);
            if (CanDrawTickMarks && DrawTicks)
            {
                Width = Math.Max(Width, ActualTickWidth * 2);
                Height = Math.Max(Height, ActualTickHeight);
            }
        }
        else if (Orientation == Orientation.Vertical)
        {
            Width = Math.Max(ActualThumbWidth, NumberLineSize);
            Height = ActualThumbHeight * 2;
            if (CanDrawTickMarks && DrawTicks)
            {
                Width = Math.Max(Width, ActualTickWidth);
                Height = Math.Max(Height, ActualTickHeight * 2);
            }
        }
        else
        {
            throw new NotImplementedException($"Unrecognized {nameof(Orientation)}: {Orientation}");
        }

        var LabelSize = MeasureValueLabelRoom();
        _ValueLabelExtent = Orientation == Orientation.Horizontal ? LabelSize.Width : LabelSize.Height;
        if (Orientation == Orientation.Horizontal)
        {
            Width += LabelSize.Width;
            Height = Math.Max(Height, LabelSize.Height);
        }
        else
        {
            Height += LabelSize.Height;
            Width = Math.Max(Width, LabelSize.Width);
        }

        return new(Width, Height, 0, 0);
    }

    private Rectangle ComputeNumberLineBounds(Rectangle LayoutBounds)
    {
        //  Apply padding
        LayoutBounds = new(LayoutBounds.Left + Padding.Left, LayoutBounds.Top + Padding.Top, LayoutBounds.Width - Padding.Width, LayoutBounds.Height - Padding.Height);
        LayoutBounds = WithoutValueLabelRoom(LayoutBounds);

        if (Orientation == Orientation.Horizontal)
        {
            //  Compute number line position
            var XPadding = Math.Max(ActualThumbWidth / 2, DrawTicks ? ActualTickWidth / 2 : 0);
            var NumberLineStartPosition = (int)Math.Clamp(LayoutBounds.Left + XPadding, LayoutBounds.Left, LayoutBounds.Right);
            var NumberLineEndPosition = (int)Math.Clamp(LayoutBounds.Right - XPadding, LayoutBounds.Left, LayoutBounds.Right);
            if (NumberLineStartPosition == NumberLineEndPosition)
            {
                NumberLineStartPosition = LayoutBounds.Center.X;
                NumberLineEndPosition = NumberLineStartPosition;
            }
            var NumberLineWidth = NumberLineEndPosition - NumberLineStartPosition;

            var NumberLineBounds = ApplyAlignment(LayoutBounds, HorizontalAlignment.Center, VerticalAlignment.Center, new Size(NumberLineWidth, NumberLineSize));
            return NumberLineBounds;
        }
        else if (Orientation == Orientation.Vertical)
        {
            //  Compute number line position
            var YPadding = Math.Max(ActualThumbHeight / 2, DrawTicks ? ActualTickHeight / 2 : 0);
            var NumberLineStartPosition = (int)Math.Clamp(LayoutBounds.Top + YPadding, LayoutBounds.Top, LayoutBounds.Bottom);
            var NumberLineEndPosition = (int)Math.Clamp(LayoutBounds.Bottom - YPadding, LayoutBounds.Top, LayoutBounds.Bottom);
            if (NumberLineStartPosition == NumberLineEndPosition)
            {
                NumberLineStartPosition = LayoutBounds.Center.Y;
                NumberLineEndPosition = NumberLineStartPosition;
            }
            var NumberLineHeight = NumberLineEndPosition - NumberLineStartPosition;

            var NumberLineBounds = ApplyAlignment(LayoutBounds, HorizontalAlignment.Center, VerticalAlignment.Center, new Size(NumberLineSize, NumberLineHeight));
            return NumberLineBounds;
        }
        else
        {
            throw new NotImplementedException($"Unrecognized {nameof(Orientation)}: {Orientation}");
        }
    }

    /// <summary>The most-recently rendered bounds of the number line, before accounting for any offset (DrawSelf.Offset)</summary>
    private Rectangle RecentNumberLineBounds = Rectangle.Empty;
    /// <summary>Same as <see cref="RecentNumberLineBounds"/>, except it is:<para/>
    /// - stretched vertically to fill the <see cref="MGElement.LayoutBounds"/> if <see cref="Orientation"/>==<see cref="Orientation.Horizontal"/><br/>
    /// - stretched horizontally to fill the <see cref="MGElement.LayoutBounds"/> if <see cref="Orientation"/>==<see cref="Orientation.Vertical"/></summary>
    private Rectangle RecentStretchedNumberLineBounds = Rectangle.Empty;
    private Rectangle RecentThumbBounds = Rectangle.Empty;

    /// <summary>Draws the focus overlay over one piece of the number line beside the thumb, unless that piece is empty.</summary>
    private void DrawNumberLineOverlayChunk(ElementDrawArgs DA, Rectangle Bounds, IFillBrush OverlayFillBrush, IBorderBrush OverlayBorderBrush)
    {
        if (Bounds != Rectangle.Empty)
        {
            OverlayFillBrush?.Draw(DA, this, Bounds);
            OverlayBorderBrush?.Draw(DA, this, Bounds, NumberLineBorderThickness);
        }
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds)
    {
        var VisualState = this.VisualState.GetSecondaryState(IsDraggingThumb, false);
        IFillBrush OverlayFillBrush = FocusBrush.GetFillOverlay(VisualState);
        IBorderBrush OverlayBorderBrush = FocusBrush.GetBorderOverlay(VisualState);

        //  Apply padding
        LayoutBounds = new(LayoutBounds.Left + Padding.Left, LayoutBounds.Top + Padding.Top, LayoutBounds.Width - Padding.Width, LayoutBounds.Height - Padding.Height);

        var NumberLineBounds = ComputeNumberLineBounds(LayoutBounds);
        RecentNumberLineBounds = NumberLineBounds;
        LayoutBounds = WithoutValueLabelRoom(LayoutBounds);

        var DrawTicks = CanDrawTickMarks && this.DrawTicks;
        if (Orientation == Orientation.Horizontal)
        {
            RecentStretchedNumberLineBounds = new(NumberLineBounds.Left, LayoutBounds.Top, NumberLineBounds.Width, LayoutBounds.Height);

            //  Draw the number line
            ActualNumberLineFillBrush.Draw(DA, this, NumberLineBounds);
            NumberLineBorderBrush?.Draw(DA, this, NumberLineBounds, NumberLineBorderThickness);

            //  Intentional rectangle-first exception: MGSlider exposes no CornerRadius / MGBoxShape chrome,
            //  so tick marks are painted as plain rectangles (VisualShape != ContentClipShape, see Docs/rendering-architecture.md)
            if (DrawTicks && NumberLineBounds.Width > 0)
            {
                Size TickSize = new(ActualTickWidth, ActualTickHeight);
                var IntervalPercent = TickFrequency.Value / Interval;
                var IntervalPixels = NumberLineBounds.Width * IntervalPercent;

                //  Draw the ticks between the min and max
                var CurrentXPosition = NumberLineBounds.Left + IntervalPixels;
                while (CurrentXPosition < NumberLineBounds.Right)
                {
                    var TickBounds = ApplyAlignment(new((int)CurrentXPosition, LayoutBounds.Top, 0, LayoutBounds.Height), HorizontalAlignment.Center, VerticalAlignment.Center, TickSize);
                    ActualTickFillBrush.Draw(DA, this, TickBounds);
                    TickBorderBrush?.Draw(DA, this, TickBounds, TickBorderThickness);
                    CurrentXPosition += IntervalPixels;
                }

                //  Draw the ticks at the min and max
                var MinTickBounds = ApplyAlignment(new(NumberLineBounds.Left, LayoutBounds.Top, 0, LayoutBounds.Height), HorizontalAlignment.Center, VerticalAlignment.Center, TickSize);
                ActualTickFillBrush.Draw(DA, this, MinTickBounds);
                TickBorderBrush?.Draw(DA, this, MinTickBounds, TickBorderThickness);
                var MaxTickBounds = ApplyAlignment(new(NumberLineBounds.Right, LayoutBounds.Top, 0, LayoutBounds.Height), HorizontalAlignment.Center, VerticalAlignment.Center, TickSize);
                ActualTickFillBrush.Draw(DA, this, MaxTickBounds);
                TickBorderBrush?.Draw(DA, this, MaxTickBounds, TickBorderThickness);
            }

            //  Compute thumb position
            float ThumbXPosition;
            if (Minimum > Maximum || Minimum.IsAlmostEqual(Maximum))
            {
                ThumbXPosition = NumberLineBounds.Center.X;
            }
            else
            {
                ThumbXPosition = NumberLineBounds.Left + NumberLineBounds.Width * (Value - Minimum) / Interval;
            }

            //  Draw the thumb
            Size ThumbSize = new(ActualThumbWidth, ActualThumbHeight);
            var ThumbBounds = ApplyAlignment(new((int)ThumbXPosition, LayoutBounds.Top, 0, LayoutBounds.Height), HorizontalAlignment.Center, VerticalAlignment.Center, ThumbSize);
            RecentThumbBounds = ThumbBounds;
            ActualThumbFillBrush.Draw(DA, this, ThumbBounds);
            ThumbBorderBrush?.Draw(DA, this, ThumbBounds, ThumbBorderThickness);

            //  Intentional rectangle-first exception: the focus/hover overlay covers logical rectangular
            //  segments of the number line and thumb; MGSlider has no rounded chrome to preserve
            //  (VisualShape != ContentClipShape, see Docs/rendering-architecture.md)
            if (!ParentWindow.HasModalWindow && (IsLMBPressed || IsHovered || IsDraggingThumb || IsHoveringThumb))
            {
                //  Divide the number line into 2 pieces, the piece left of the thumb, and the piece right of the thumb
                //  so that we don't draw overtop of the thumb with the number line overlays
                var LeftNumberLine = Rectangle.Empty;
                if (NumberLineBounds.Left < ThumbBounds.Left)
                {
                    LeftNumberLine = new(NumberLineBounds.Left, NumberLineBounds.Top, ThumbBounds.Left - NumberLineBounds.Left, NumberLineBounds.Height);
                }

                var RightNumberLine = Rectangle.Empty;
                if (NumberLineBounds.Right > ThumbBounds.Right)
                {
                    RightNumberLine = new(ThumbBounds.Right, NumberLineBounds.Top, NumberLineBounds.Right - ThumbBounds.Right, NumberLineBounds.Height);
                }

                DrawNumberLineOverlayChunk(DA, LeftNumberLine, OverlayFillBrush, OverlayBorderBrush);
                DrawNumberLineOverlayChunk(DA, RightNumberLine, OverlayFillBrush, OverlayBorderBrush);
                OverlayFillBrush?.Draw(DA, this, ThumbBounds);
                OverlayBorderBrush?.Draw(DA, this, ThumbBounds, ThumbBorderThickness);
            }
        }
        else if (Orientation == Orientation.Vertical)
        {
            RecentStretchedNumberLineBounds = new(LayoutBounds.Left, NumberLineBounds.Top, LayoutBounds.Width, NumberLineBounds.Height);

            //  Draw the number line
            ActualNumberLineFillBrush.Draw(DA, this, NumberLineBounds);
            NumberLineBorderBrush?.Draw(DA, this, NumberLineBounds, NumberLineBorderThickness);

            //  Intentional rectangle-first exception: MGSlider exposes no CornerRadius / MGBoxShape chrome,
            //  so tick marks are painted as plain rectangles (VisualShape != ContentClipShape, see Docs/rendering-architecture.md)
            if (DrawTicks && NumberLineBounds.Height > 0)
            {
                Size TickSize = new(ActualTickWidth, ActualTickHeight);
                var IntervalPercent = TickFrequency.Value / Interval;
                var IntervalPixels = NumberLineBounds.Height * IntervalPercent;

                //  Draw the ticks between the min and max
                var CurrentYPosition = NumberLineBounds.Top + IntervalPixels;
                while (CurrentYPosition < NumberLineBounds.Bottom)
                {
                    var TickBounds = ApplyAlignment(new(LayoutBounds.Left, (int)CurrentYPosition, LayoutBounds.Width, 0), HorizontalAlignment.Center, VerticalAlignment.Center, TickSize);
                    ActualTickFillBrush.Draw(DA, this, TickBounds);
                    TickBorderBrush?.Draw(DA, this, TickBounds, TickBorderThickness);
                    CurrentYPosition += IntervalPixels;
                }

                //  Draw the ticks at the min and max
                var MinTickBounds = ApplyAlignment(new(LayoutBounds.Left, NumberLineBounds.Top, LayoutBounds.Width, 0), HorizontalAlignment.Center, VerticalAlignment.Center, TickSize);
                ActualTickFillBrush.Draw(DA, this, MinTickBounds);
                TickBorderBrush?.Draw(DA, this, MinTickBounds, TickBorderThickness);
                var MaxTickBounds = ApplyAlignment(new(LayoutBounds.Right, NumberLineBounds.Top, LayoutBounds.Width, 0), HorizontalAlignment.Center, VerticalAlignment.Center, TickSize);
                ActualTickFillBrush.Draw(DA, this, MaxTickBounds);
                TickBorderBrush?.Draw(DA, this, MaxTickBounds, TickBorderThickness);
            }

            //  Compute thumb position
            float ThumbYPosition;
            if (Minimum > Maximum || Minimum.IsAlmostEqual(Maximum))
            {
                ThumbYPosition = NumberLineBounds.Center.Y;
            }
            else
            {
                ThumbYPosition = NumberLineBounds.Top + NumberLineBounds.Height * (Value - Minimum) / Interval;
            }

            //  Draw the thumb
            Size ThumbSize = new(ActualThumbWidth, ActualThumbHeight);
            var ThumbBounds = ApplyAlignment(new(LayoutBounds.Left, (int)ThumbYPosition, LayoutBounds.Width, 0), HorizontalAlignment.Center, VerticalAlignment.Center, ThumbSize);
            RecentThumbBounds = ThumbBounds;
            ActualThumbFillBrush.Draw(DA, this, ThumbBounds);
            ThumbBorderBrush?.Draw(DA, this, ThumbBounds, ThumbBorderThickness);

            //  Intentional rectangle-first exception: the focus/hover overlay covers logical rectangular
            //  segments of the number line and thumb; MGSlider has no rounded chrome to preserve
            //  (VisualShape != ContentClipShape, see Docs/rendering-architecture.md)
            if (!ParentWindow.HasModalWindow && (IsLMBPressed || IsHovered || IsDraggingThumb || IsHoveringThumb))
            {
                //  Divide the number line into 2 pieces, the piece above the thumb, and the piece below the thumb
                //  so that we don't draw overtop of the thumb with the number line overlays
                var TopNumberLine = Rectangle.Empty;
                if (NumberLineBounds.Top < ThumbBounds.Top)
                {
                    TopNumberLine = new(NumberLineBounds.Left, NumberLineBounds.Top, NumberLineBounds.Width, ThumbBounds.Top - NumberLineBounds.Top);
                }

                var BottomNumberLine = Rectangle.Empty;
                if (NumberLineBounds.Bottom > ThumbBounds.Bottom)
                {
                    BottomNumberLine = new(NumberLineBounds.Left, ThumbBounds.Bottom, NumberLineBounds.Width, NumberLineBounds.Bottom - ThumbBounds.Bottom);
                }

                DrawNumberLineOverlayChunk(DA, TopNumberLine, OverlayFillBrush, OverlayBorderBrush);
                DrawNumberLineOverlayChunk(DA, BottomNumberLine, OverlayFillBrush, OverlayBorderBrush);
                OverlayFillBrush?.Draw(DA, this, ThumbBounds);
                OverlayBorderBrush?.Draw(DA, this, ThumbBounds, ThumbBorderThickness);
            }
        }
        else
        {
            throw new NotImplementedException($"Unrecognized {nameof(Orientation)}: {Orientation}");
        }
    }
}