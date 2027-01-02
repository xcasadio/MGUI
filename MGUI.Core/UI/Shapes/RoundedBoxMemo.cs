using MGUI.Shared.Rendering.Clipping;
using Microsoft.Xna.Framework;
using MonoGame.Extended;

namespace MGUI.Core.UI.Shapes;

/// <summary>
/// What an element with rounded corners computed for its last draw: the shape and mesh inside its border, and the clip of its
/// contents. An element that does not move draws every frame with the same ones, so they are kept instead of being built again.
/// </summary>
internal sealed class RoundedBoxMemo
{
    private MGBoxShape _box;
    private Thickness _padding;
    private Inside? _underBorder;
    private Inside? _insideBorder;

    private ClipDefinition _clip;
    private IReadOnlyList<Vector2> _clipVertices;
    private Rectangle _clipBounds;
    private Point _clipOffset;
    private string _clipName;

    private readonly record struct Inside(MGBoxShape Shape, MGBoxGeometry Geometry);

    /// <summary>The background shape and mesh of <paramref name="box"/>, as <see cref="Store"/> kept them.</summary>
    /// <param name="overlapUnderBorder">The mesh reaches one pixel under the border.</param>
    public bool TryGet(in MGBoxShape box, Thickness padding, bool overlapUnderBorder, out MGBoxShape shape, out MGBoxGeometry geometry)
    {
        if (box != _box || !padding.Equals(_padding))
        {
            _box = box;
            _padding = padding;
            _underBorder = null;
            _insideBorder = null;
        }

        Inside? kept = overlapUnderBorder ? _underBorder : _insideBorder;
        shape = kept?.Shape ?? default;
        geometry = kept?.Geometry ?? default;
        return kept.HasValue;
    }

    /// <summary>Keeps what was built for the box last asked to <see cref="TryGet"/>.</summary>
    public void Store(bool overlapUnderBorder, MGBoxShape shape, MGBoxGeometry geometry)
    {
        if (overlapUnderBorder)
        {
            _underBorder = new Inside(shape, geometry);
        }
        else
        {
            _insideBorder = new Inside(shape, geometry);
        }
    }

    /// <summary>The clip made by <see cref="StoreClip"/> for the same mesh, bounds, offset and name, or null.</summary>
    public ClipDefinition FindClip(in MGBoxGeometry geometry, Rectangle bounds, Point offset, string debugName)
        => _clip != null && ReferenceEquals(_clipVertices, geometry.Vertices) && _clipBounds == bounds && _clipOffset == offset
           && ReferenceEquals(_clipName, debugName)
            ? _clip
            : null;

    public ClipDefinition StoreClip(ClipDefinition clip, in MGBoxGeometry geometry, Rectangle bounds, Point offset, string debugName)
    {
        _clip = clip;
        _clipVertices = geometry.Vertices;
        _clipBounds = bounds;
        _clipOffset = offset;
        _clipName = debugName;
        return clip;
    }
}
