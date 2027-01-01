using System;
using MGUI.Backend.MonoGame;
using MGUI.Shared.Rendering;
using MGUI.Shared.Rendering.Clipping;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace MGUI.Tests.Integration;

/// <summary>The clip rectangles of the UI are in pixels of the view being drawn, while <see cref="GraphicsDevice.ScissorRectangle"/> is in
/// pixels of the render target and the sprites are drawn from the origin of the viewport. A view that does not start at the corner of the
/// target (the bands of a virtual resolution, a split screen) must get its clip shifted by the origin of the view when it is written to the
/// device, and brought back when it is read (ADR-0071).</summary>
[Collection(GpuDeviceCollection.Name)]
public class ClipViewSpaceGpuTests
{
    private const int TargetWidth = 256;
    private const int TargetHeight = 192;
    private static readonly Color Background = Color.CornflowerBlue;
    private static readonly Color Fill = Color.Red;

    private sealed record Result(Color[] Pixels, Rectangle Scissor, Rectangle? ClipBounds, Rectangle ScissorWithoutClip);

    private static Result Render(Viewport view)
    {
        return GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using RenderTarget2D target = new(device, TargetWidth, TargetHeight, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.Stencil, Background, 1.0f, 0);
            device.Viewport = view;

            MainRenderer renderer = MonoGameBackendBootstrap.Create(new GameRenderHost<HeadlessGame>(GpuDeviceHost.Instance.Game)).Renderer;
            Rectangle scissor;
            Rectangle? clipBounds;
            Rectangle scissorWithoutClip;
            using (DrawTransaction dt = (DrawTransaction)renderer.BeginDrawTransaction(DrawSettings.Default, DeferBegin: true, DrawContext.Sprites))
            {
                IUIRenderContext context = dt;
                using (context.PushRectangleClip(new Rectangle(8, 8, 32, 32), true))
                {
                    scissor = device.ScissorRectangle;
                    clipBounds = context.CurrentClipBounds;
                    context.FillRectangle(Vector2.Zero, new RectangleF(0, 0, TargetWidth, TargetHeight), Fill);

                    using (context.PushRectangleClip(null, false))
                    {
                        scissorWithoutClip = device.ScissorRectangle;
                    }
                }
            }

            device.SetRenderTarget(null);
            Color[] pixels = new Color[TargetWidth * TargetHeight];
            target.GetData(pixels);
            return new Result(pixels, scissor, clipBounds, scissorWithoutClip);
        });
    }

    [GpuFact]
    public void AClipInAViewOffsetFromTheOrigin_ClipsAtItsOwnPlace()
    {
        Result result = Render(new Viewport(64, 32, 128, 96));

        //  View (16, 16), inside the clip, is the pixel (80, 48) of the target; view (100, 80) is inside the view and outside the clip.
        Assert.Equal(Fill, result.Pixels[48 * TargetWidth + 80]);
        Assert.Equal(Background, result.Pixels[(32 + 80) * TargetWidth + 64 + 100]);
        Assert.Equal(new Rectangle(72, 40, 32, 32), result.Scissor);
        Assert.Equal(new Rectangle(8, 8, 32, 32), result.ClipBounds);
    }

    [GpuFact]
    public void AClipInAViewAtTheOrigin_IsUnchanged()
    {
        Result result = Render(new Viewport(0, 0, TargetWidth, TargetHeight));

        Assert.Equal(Fill, result.Pixels[16 * TargetWidth + 16]);
        Assert.Equal(Background, result.Pixels[16 * TargetWidth + 100]);
        Assert.Equal(Background, result.Pixels[100 * TargetWidth + 16]);
        Assert.Equal(new Rectangle(8, 8, 32, 32), result.Scissor);
        Assert.Equal(new Rectangle(8, 8, 32, 32), result.ClipBounds);
    }

    [GpuFact]
    public void RemovingTheClipInAnOffsetView_ClipsToTheViewInTargetPixels()
    {
        Result result = Render(new Viewport(64, 32, 128, 96));

        //  The host reports the back buffer as its view: its rectangle, moved to the origin of the viewport.
        Assert.Equal(new Point(64, 32), result.ScissorWithoutClip.Location);
    }

    /// <summary>Draws in an offset view, through a fresh transaction, and gives the pixels back by their position in the view.</summary>
    private static Func<int, int, Color> RenderInTheOffsetView(Action<IUIRenderContext> draw)
    {
        Color[] pixels = GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using RenderTarget2D target = new(device, TargetWidth, TargetHeight, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.Stencil, Background, 1.0f, 0);
            device.Viewport = new Viewport(64, 32, 128, 96);

            MainRenderer renderer = MonoGameBackendBootstrap.Create(new GameRenderHost<HeadlessGame>(GpuDeviceHost.Instance.Game)).Renderer;
            using (DrawTransaction dt = (DrawTransaction)renderer.BeginDrawTransaction(DrawSettings.Default, DeferBegin: true, DrawContext.Sprites))
            {
                draw(dt);
            }

            device.SetRenderTarget(null);
            Color[] result = new Color[TargetWidth * TargetHeight];
            target.GetData(result);
            return result;
        });

        return (x, y) => pixels[(32 + y) * TargetWidth + 64 + x];
    }

    private static void FillAll(IUIRenderContext context, Color color)
        => context.FillRectangle(Vector2.Zero, new RectangleF(0, 0, TargetWidth, TargetHeight), color);

    [GpuFact]
    public void TwoCrossedClipsInAnOffsetView_IntersectThenReturnToTheFirst()
    {
        Func<int, int, Color> pixel = RenderInTheOffsetView(context =>
        {
            using (context.PushRectangleClip(new Rectangle(8, 8, 60, 40), true))
            {
                using (context.PushRectangleClip(new Rectangle(40, 24, 60, 60), true))
                {
                    FillAll(context, Fill);
                }

                context.FillRectangle(Vector2.Zero, new RectangleF(8, 8, 16, 16), Color.Green);
                context.FillRectangle(Vector2.Zero, new RectangleF(80, 60, 16, 16), Color.Green);
            }
        });

        Assert.Equal(Fill, pixel(50, 30));
        Assert.Equal(Background, pixel(30, 30));
        Assert.Equal(Background, pixel(80, 55));
        Assert.Equal(Color.Green, pixel(12, 12));
        Assert.Equal(Background, pixel(85, 65));
    }

    [GpuFact]
    public void AStencilClipInAnOffsetView_ClipsAtItsOwnPlace()
    {
        Func<int, int, Color> pixel = RenderInTheOffsetView(context =>
        {
            Vector2[] corners = { new(30, 10), new(70, 10), new(90, 30), new(90, 60), new(70, 80), new(30, 80), new(10, 60), new(10, 30) };
            ClipGeometry geometry = new(corners, new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 7 });
            ClipDefinition rounded = ClipDefinition.RoundedRectangle(new Rectangle(10, 10, 80, 70), new ClipCornerRadius(20), geometry);
            Assert.Equal(ClipStrategy.Stencil, context.ResolveClip(rounded).Strategy);
            using (context.PushClipTemporary(rounded))
            {
                FillAll(context, Fill);
            }
        });

        Assert.Equal(Fill, pixel(50, 45));
        Assert.Equal(Fill, pixel(12, 45));
        Assert.Equal(Background, pixel(12, 12));
        Assert.Equal(Background, pixel(100, 45));
    }
}
