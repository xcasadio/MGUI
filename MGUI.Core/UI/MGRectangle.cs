using Microsoft.Xna.Framework;
using MonoGame.Extended;
using System.Diagnostics;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Shapes;

namespace MGUI.Core.UI;

public class MGRectangle : MGElement
{
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _Width;
    public int Width
    {
        get => _Width;
        set
        {
            if (_Width != value)
            {
                _Width = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(Width));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _Height;
    public int Height
    {
        get => _Height;
        set
        {
            if (_Height != value)
            {
                _Height = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(Height));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Color _Stroke;
    /// <summary>The <see cref="Color"/> to use for the border of this <see cref="MGRectangle"/>.<para/>
    /// See also: <see cref="StrokeThickness"/></summary>
    public Color Stroke
    {
        get => _Stroke;
        set
        {
            if (_Stroke != value)
            {
                _Stroke = value;
                NotifyPropertyChanged(nameof(Stroke));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _StrokeThickness;
    /// <summary>The uniform thickness of each side of this <see cref="MGRectangle"/>'s border.<para/>
    /// See also: <see cref="Stroke"/></summary>
    public int StrokeThickness
    {
        get => _StrokeThickness;
        set
        {
            if (_StrokeThickness != value)
            {
                _StrokeThickness = value;
                NotifyPropertyChanged(nameof(StrokeThickness));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IFillBrush _Fill;
    /// <summary>The brush to use to fill the space occupied by this <see cref="MGRectangle"/>.<para/>
    /// See also: <see cref="Width"/>, <see cref="Height"/></summary>
    public IFillBrush Fill
    {
        get => _Fill;
        set
        {
            if (_Fill != value)
            {
                _Fill = value;
                NotifyPropertyChanged(nameof(Fill));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGCornerRadius _CornerRadius;
    public MGCornerRadius CornerRadius
    {
        get => _CornerRadius;
        set
        {
            if (!_CornerRadius.Equals(value))
            {
                _CornerRadius = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(CornerRadius));
            }
        }
    }

    public MGRectangle(MGWindow Window, int Width, int Height, Color Stroke, int StrokeThickness, Color Fill)
        : this(Window, Width, Height, Stroke, StrokeThickness, Fill.AsFillBrush()) { }

    public MGRectangle(MGWindow Window, int Width, int Height, Color Stroke, int StrokeThickness, IFillBrush Fill)
        : base(Window, MGElementType.Rectangle)
    {
        using (BeginInitializing())
        {
            this.Width = Width;
            this.Height = Height;

            this.Stroke = Stroke;
            this.StrokeThickness = StrokeThickness;
            this.Fill = Fill;
            this.CornerRadius = MGCornerRadius.Zero;

            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Center;
        }
    }

    /// <inheritdoc/>
    protected override void CollectFillBrushes(List<IFillBrush> Brushes)
    {
        base.CollectFillBrushes(Brushes);
        Brushes.Add(Fill);
    }

    public override Thickness MeasureSelfOverride(Size AvailableSize, out Thickness SharedSize)
    {
        SharedSize = new(0);
        return new(Width, Height, 0, 0);
    }

    //  The border brush of the stroke colour last drawn.
    private MGUniformBorderBrush _strokeBrush;
    private Color _strokeBrushColor;

    public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds)
    {
        var ActualBounds = ApplyAlignment(LayoutBounds, HorizontalAlignment, VerticalAlignment, new Size(Width, Height));
        if (ActualBounds.Width <= 0 || ActualBounds.Height <= 0)
        {
            return;
        }

        var shape = new MGBoxShape(ActualBounds, new Thickness(StrokeThickness), CornerRadius).Normalize();
        var geometry = MGBoxGeometryBuilder.Build(shape);

        Fill?.Draw(DA, this, shape, geometry);
        if (StrokeThickness > 0)
        {
            if (_strokeBrush == null || _strokeBrushColor != Stroke)
            {
                _strokeBrushColor = Stroke;
                _strokeBrush = new MGUniformBorderBrush(Stroke.AsFillBrush());
            }

            _strokeBrush.Draw(DA, this, shape, geometry);
        }
    }
}