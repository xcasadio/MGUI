using MGUI.Core.UI;
using MGUI.Core.UI.Shapes;
using MGUI.Shared.Rendering.Clipping;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Xunit;

namespace MGUI.Tests.Architecture;

/// <summary>What an element keeps of its last rounded draw is given back only while nothing it was built from changes.</summary>
public class RoundedBoxMemoTests
{
    private static MGBoxShape Box(int x, int radius = 6)
        => new MGBoxShape(new Rectangle(x, 0, 100, 40), new Thickness(1), new MGCornerRadius(radius)).Normalize();

    [Fact]
    public void AShape_IsGivenBack_UntilTheBoxOrThePaddingChanges()
    {
        RoundedBoxMemo memo = new();
        MGBoxShape box = Box(0);
        Assert.False(memo.TryGet(box, default, true, out _, out _));
        MGBoxGeometry geometry = MGBoxGeometryBuilder.Build(box);
        memo.Store(true, box, geometry);

        Assert.True(memo.TryGet(box, default, true, out MGBoxShape shape, out MGBoxGeometry kept));
        Assert.Equal(box, shape);
        Assert.Same(geometry.Vertices, kept.Vertices);
        Assert.False(memo.TryGet(box, default, false, out _, out _));
        Assert.False(memo.TryGet(Box(1), default, true, out _, out _));
        memo.Store(true, Box(1), geometry);
        Assert.False(memo.TryGet(Box(1, radius: 8), default, true, out _, out _));
        memo.Store(true, Box(1, radius: 8), geometry);
        Assert.False(memo.TryGet(Box(1, radius: 8), new Thickness(2), true, out _, out _));
    }

    [Fact]
    public void AClip_IsGivenBack_OnlyForTheSameMeshBoundsOffsetAndName()
    {
        RoundedBoxMemo memo = new();
        MGBoxGeometry geometry = MGBoxGeometryBuilder.Build(Box(0));
        Rectangle bounds = new(0, 0, 100, 40);
        ClipDefinition clip = ClipDefinition.Rectangle(bounds);

        memo.StoreClip(clip, geometry, bounds, Point.Zero, "Contents");

        Assert.Same(clip, memo.FindClip(geometry, bounds, Point.Zero, "Contents"));
        Assert.Null(memo.FindClip(MGBoxGeometryBuilder.Build(Box(3)), bounds, Point.Zero, "Contents"));
        Assert.Null(memo.FindClip(geometry, new Rectangle(1, 0, 100, 40), Point.Zero, "Contents"));
        Assert.Null(memo.FindClip(geometry, bounds, new Point(0, 2), "Contents"));
        Assert.Null(memo.FindClip(geometry, bounds, Point.Zero, "Other"));
    }
}
