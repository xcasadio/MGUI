using MGUI.Shared.Helpers;
using MGUI.Shared.Assets;
using MGUI.Shared.Rendering.Clipping;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using MGUI.Backend.MonoGame;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using MonoGame.Extended.Triangulation;
using MonoGame.Extended.VectorDraw;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
//using XNAColor = Microsoft.Xna.Framework.Color;
using WindingOrder = MonoGame.Extended.Triangulation.WindingOrder;

namespace MGUI.Shared.Rendering
{
    //TODO: Maybe a 'SetEffect'/'SetEffectTemporary'? Could put the Effect in DrawSettings, default value = null
    //Anytime the effect is being changed, must call SetDrawSettings/SetDrawSettingsTemporary just like SetTransform/SetTransformTemporary do
    // --> SetEffect/SetEffectTemporary are now implemented via DrawSettings.Effect; see SetEffect() and SetEffectTemporary() below.

    internal sealed class DrawTransaction : IMonoGameDrawContext, IClipSlotRestorer
    {
        private MainRenderer Backend { get; }
        private DerivedDrawSettingsCache DerivedSettings => Backend.DerivedSettings;
        internal DerivedDrawSettingsCache StencilSettings => Backend.StencilSettings;
        IUIDesktopRuntime IUIRenderContext.Renderer => Backend;
        Rectangle? IUIRenderContext.CurrentClipBounds => CurrentClipBounds;
        DrawStateHandle IUIRenderContext.SetDrawSettingsTemporary(DrawSettings Settings)
            => SetDrawSettingsTemporary(Settings);
        DrawStateHandle IUIRenderContext.SetRenderTargetTemporary(IUIRenderTarget New, Color? ClearColor)
            => SetRenderTargetTemporary(New, ClearColor);
        void IUIDrawContext.FillRectangle(Vector2 Origin, RectangleF Destination, Color Color)
            => FillRectangle(Origin, Destination, Color, null);
        void IUIDrawContext.FillPoint(Vector2 Center, Color Color, float Width)
            => FillPoint(Center, Color, Width, PointShape.Circle, null);
        void IUIDrawContext.StrokeRectangle(Vector2 Origin, RectangleF Destination, Color Color, Thickness Thickness)
            => StrokeRectangle(Origin, Destination, Color, Thickness, null);
        void IUIDrawContext.StrokeAndFillRectangle(Vector2 Origin, RectangleF Destination, Color StrokeColor, Color FillColor, Thickness StrokeThickness)
            => StrokeAndFillRectangle(Origin, Destination, StrokeColor, FillColor, StrokeThickness, null);
        void IUIDrawContext.StrokeAndFillPolygon(Vector2 Origin, IEnumerable<Vector2> Vertices, Color StrokeColor, Color FillColor, float StrokeThickness)
            => StrokeAndFillPolygon(Origin, Vertices as IReadOnlyList<Vector2> ?? Vertices.ToList(), StrokeColor, FillColor, StrokeThickness);
        void IUIDrawContext.StrokeLineSegment(Vector2 Origin, Vector2 Start, Vector2 End, Color Color, float Thickness)
            => StrokeLineSegment(Origin, Start, End, Color, Thickness, null);
        void IUIDrawContext.FillCircle(Vector2 Center, Color Color, float Radius, int NumSides)
            => FillCircle(Center, Color, Radius, NumSides, null);
        void IUIDrawContext.StrokeCircle(Vector2 Center, Color Color, float Radius, float Thickness, int NumSides)
            => StrokeCircle(Center, Color, Radius, Thickness, NumSides, null);
        void IUIDrawContext.StrokeAndFillCircle(Vector2 Center, Color StrokeColor, Color FillColor, float Radius, float StrokeThickness, int NumSides)
            => StrokeAndFillCircle(Center, StrokeColor, FillColor, Radius, StrokeThickness, NumSides, null);
        /// <summary>Delegates to <see cref="MainRenderer.TextEngine"/>.</summary>
        public ITextMeasurementEngine TextEngine => Backend.TextEngine;
        private ITextDrawEngine TextRenderer => Backend.GetTextRenderer();
        private GraphicsDevice GraphicsDevice => Backend.GraphicsDevice;
        SpriteBatch IMonoGameDrawContext.SpriteBatch => Backend.SpriteBatch;
        private SpriteBatch SpriteBatch => Backend.SpriteBatch;
        private PrimitiveBatch PrimitiveBatch => Backend.PrimitiveBatch;
        public PrimitiveDrawing PrimitiveDrawing { get; }

        public SolidColorTexture BlackPixel => Backend.GetOrCreateSolidColorTexture(Color.Black);
        /// <summary>A solid white, 1 pixel wide/tall Texture. Useful for drawing Colored squares. 
        /// (Color can be specified in the 'Color' mask parameter of SpriteBatch.Draw(...))</summary>
        public SolidColorTexture WhitePixel => Backend.GetOrCreateSolidColorTexture(Color.White);

        private DrawContext CurrentContext = DrawContext.None;

        private Matrix PrimitiveProjectionMatrix { get; set; }
        private ClipManager ClipManager { get; }
        /// <summary>The current clip rectangle in pixels of the view being drawn (the space the clips are computed in), or null without a clip.
        /// The device scissor is in pixels of the render target, so it is brought back by the origin of the viewport (ADR-0071).</summary>
        private Rectangle? CurrentClipBounds => CurrentSettings.UsesScissorTest ? ToViewSpace(GraphicsDevice.ScissorRectangle) : null;

        /// <summary>Moves a rectangle of the view to the pixels of the render target, where the device scissor lives: the sprites are drawn
        /// from the origin of the viewport, the scissor is not (ADR-0071).</summary>
        private Rectangle ToDeviceSpace(Rectangle ViewBounds)
        {
            Viewport View = GraphicsDevice.Viewport;
            return new Rectangle(ViewBounds.X + View.X, ViewBounds.Y + View.Y, ViewBounds.Width, ViewBounds.Height);
        }

        private Rectangle ToViewSpace(Rectangle DeviceBounds)
        {
            Viewport View = GraphicsDevice.Viewport;
            return new Rectangle(DeviceBounds.X - View.X, DeviceBounds.Y - View.Y, DeviceBounds.Width, DeviceBounds.Height);
        }
        private RasterizerState CurrentRasterizerState => MonoGameRenderInterop.GetRasterizerState(CurrentSettings);
        private BlendState CurrentBlendState => MonoGameRenderInterop.GetBlendState(CurrentSettings);
        private SamplerState CurrentSamplerState => MonoGameRenderInterop.GetSamplerState(CurrentSettings);
        private DepthStencilState CurrentDepthStencilState => MonoGameRenderInterop.GetDepthStencilState(CurrentSettings);

        public DrawSettings CurrentSettings { get; private set; }
        public DrawSettings PreviousSettings { get; private set; }
        //  Kept: DrawSettings.Default builds a new object at each read, and a re-arm hands this one out at every frame.
        private readonly DrawSettings _DefaultPreviousSettings = DrawSettings.Default;
        public ClipDiagnosticsSnapshot ClipDiagnostics => ClipManager.GetDiagnostics();

        /// <param name="Settings">See also: <see cref="DrawSettings.Default"/></param>
        /// <param name="DeferBegin">If true, <see cref="SpriteBatch.Begin(SpriteSortMode, BlendState, SamplerState, DepthStencilState, RasterizerState, Effect, Matrix?)"/> or <see cref="PrimitiveBatch.Begin(ref Matrix, ref Matrix, BlendState)"/><para/>
        /// will not be invoked until you call a draw-related function within <see cref="DrawTransaction"/>, such as <see cref="DrawTextureTo(Texture2D, Rectangle?, Rectangle)"/></param>
        /// <param name="DefaultContext">Only relevant if <paramref name="DeferBegin"/>==false. The default drawing context to immediately start.</param>
        internal DrawTransaction(MainRenderer backend, DrawSettings Settings, bool DeferBegin, DrawContext DefaultContext = DrawContext.Sprites)
        {
            this.Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            CaptureDeviceState();
            PrimitiveDrawing = new PrimitiveDrawing(PrimitiveBatch);
            CurrentSettings = Settings ?? throw new ArgumentNullException(nameof(Settings));
            PreviousSettings = _DefaultPreviousSettings;
            ClipManager = new(this);
            _ClipSlots = new ClipSlots(this);

            PrimitiveProjectionMatrix = CreatePrimitiveProjectionMatrix();

            if (!DeferBegin)
            {
                BeginDraw(DefaultContext);
            }
        }

        /// <summary>Puts the transaction in the state a new <see cref="DrawTransaction"/> built with the same arguments would be in at this moment: the
        /// initial settings, no previous settings, no batch open, the projection of the primitives from the current viewport, the clip diagnostics at
        /// zero, and the context started unless <paramref name="DeferBegin"/> (ADR-0032). The state of the <see cref="GraphicsDevice"/> at this moment is the one
        /// <see cref="Dispose"/> gives back, as for a new transaction (ADR-0069).<para/>
        /// The previous use must have ended its batch (<see cref="Dispose"/>): an open batch is not ended here. The temporary changes and the clips
        /// that the previous use did not dispose are forgotten, and their handles restore nothing (ADR-0031). A mask clip left open keeps the render
        /// target it rented.</summary>
        internal void Rearm(DrawSettings Settings, bool DeferBegin, DrawContext DefaultContext = DrawContext.Sprites)
        {
            ArgumentNullException.ThrowIfNull(Settings);

            CaptureDeviceState();
            PrimitiveProjectionMatrix = CreatePrimitiveProjectionMatrix();
            CurrentContext = DrawContext.None;
            CurrentSettings = Settings;
            PreviousSettings = _DefaultPreviousSettings;
            _TemporarySettings.ReleaseAll();
            _TemporaryTargets.ReleaseAll();
            _ClipSlots.ReleaseAll();
            ClipManager.Rearm();

            //  The pair is kept only for the settings this use starts with: a pair made from other settings could not be found again, and would keep
            //  those settings and their effect alive.
            if (!ReferenceEquals(Settings, _RasterizerVariantA) && !ReferenceEquals(Settings, _RasterizerVariantB))
            {
                _RasterizerVariantA = null;
                _RasterizerVariantB = null;
            }

            if (!DeferBegin)
            {
                BeginDraw(DefaultContext);
            }
        }

        //  What the caller had on the device when it opened the transaction, given back by Dispose (ADR-0069).
        private readonly RenderTargetBinding[] _OpeningTarget = new RenderTargetBinding[1];
        private RenderTargetBinding[] _OpeningTargets;
        private Viewport _OpeningViewport;
        private Rectangle _OpeningScissor;
        private RasterizerState _OpeningRasterizerState;
        private BlendState _OpeningBlendState;
        private DepthStencilState _OpeningDepthStencilState;
        private SamplerState _OpeningSamplerState;
        private SamplerState _OpeningSamplerState1;
        private SamplerState _OpeningSamplerState2;
        private bool _HasOpeningState;

        private void CaptureDeviceState()
        {
            GraphicsDevice device = GraphicsDevice;
            //  The array GetRenderTargets() returns is only needed with several targets, which the UI does not set.
            switch (device.RenderTargetCount)
            {
                case 0:
                    _OpeningTargets = null;
                    break;
                case 1:
                    device.GetRenderTargets(_OpeningTarget);
                    _OpeningTargets = _OpeningTarget;
                    break;
                default:
                    _OpeningTargets = device.GetRenderTargets();
                    break;
            }

            _OpeningViewport = device.Viewport;
            _OpeningScissor = device.ScissorRectangle;
            _OpeningRasterizerState = device.RasterizerState;
            _OpeningBlendState = device.BlendState;
            _OpeningDepthStencilState = device.DepthStencilState;
            _OpeningSamplerState = device.SamplerStates[0];
            _OpeningSamplerState1 = device.SamplerStates[1];
            _OpeningSamplerState2 = device.SamplerStates[2];
            _HasOpeningState = true;
        }

        private void RestoreDeviceState()
        {
            if (!_HasOpeningState)
            {
                return;
            }

            _HasOpeningState = false;
            GraphicsDevice device = GraphicsDevice;

            //  The targets first: binding one resets the viewport and the scissor rectangle. Binding what is bound already does nothing.
            if (_OpeningTargets == null)
            {
                device.SetRenderTarget(null);
            }
            else
            {
                device.SetRenderTargets(_OpeningTargets);
            }

            device.Viewport = _OpeningViewport;
            device.ScissorRectangle = _OpeningScissor;
            device.RasterizerState = _OpeningRasterizerState;
            device.BlendState = _OpeningBlendState;
            device.DepthStencilState = _OpeningDepthStencilState;
            device.SamplerStates[0] = _OpeningSamplerState;
            device.SamplerStates[1] = _OpeningSamplerState1;
            device.SamplerStates[2] = _OpeningSamplerState2;

            _OpeningTargets = null;
            _OpeningTarget[0] = default;
        }

        private Matrix CreatePrimitiveProjectionMatrix()
            => Matrix.CreateOrthographicOffCenter(0, GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height, 0, 0, 1);

        /// <summary>Should only be invoked if you intend to make a draw-related call that isn't already funneled through <see cref="DrawTransaction"/>.<para/>
        /// Draw-related calls that are funneled through <see cref="DrawTransaction"/> (such as <see cref="DrawTransaction.StrokeRectangle(Vector2, RectangleF, Color, Thickness, DrawContext?)"/>) will already call the begin methods if necessary.</summary>
        public void ForceBeginDraw(DrawContext Context) => BeginDraw(Context);
        public void ForceEndDraw(DrawContext Context) => EndDraw(Context);

        private void BeginDraw(DrawContext Context)
        {
            if (Context == DrawContext.None)
            {
                EndDraw(CurrentContext);
            }
            else if (CurrentContext != Context)
            {
                if (CurrentContext != DrawContext.None)
                {
                    EndDraw(CurrentContext);
                }

                switch (Context)
                {
                    case DrawContext.Sprites:
                        SpriteBatch.Begin(MonoGameRenderInterop.GetSortMode(CurrentSettings), CurrentBlendState, CurrentSamplerState,
                            CurrentDepthStencilState, CurrentRasterizerState, MonoGameRenderInterop.GetEffect(CurrentSettings), CurrentSettings.Transform);
                        break;
                    case DrawContext.Primitives:
                        ApplyPrimitiveDeviceStates();
                        PrimitiveBatch.Begin(PrimitiveProjectionMatrix, CurrentSettings.Transform, CurrentBlendState);
                        break;
                    default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {Context}");
                }

                CurrentContext = Context;
            }
        }

        private void EndDraw(DrawContext Context)
        {
            if (Context != DrawContext.None && CurrentContext == Context)
            {
                switch (CurrentContext)
                {
                    case DrawContext.Sprites: SpriteBatch.End(); break;
                    case DrawContext.Primitives: PrimitiveBatch.End(); break;
                    default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {CurrentContext}");
                }

                CurrentContext = DrawContext.None;
            }
        }

        private void ApplyPrimitiveDeviceStates()
        {
            GraphicsDevice.BlendState = CurrentBlendState;
            GraphicsDevice.DepthStencilState = CurrentDepthStencilState;
            GraphicsDevice.RasterizerState = CurrentRasterizerState;
            GraphicsDevice.SamplerStates[0] = CurrentSamplerState;
        }

        #region Draw
        #region Draw Texture
        /// <summary>Draw a texture to a given <paramref name="Destination"/> <see cref="Rectangle"/></summary>
        public void DrawTextureTo(Texture2D Texture, Rectangle? Source, Rectangle Destination)
        {
            DrawTextureTo(Texture, Source, Destination, Color.White);
        }

        /// <summary>Draw a texture to a given <paramref name="Destination"/> <see cref="Rectangle"/></summary>
        public void DrawTextureTo(Texture2D Texture, Rectangle? Source, Rectangle Destination, Color ColorMask)
        {
            if (Destination.Width < 1 || Destination.Height < 1)
            {
                return;
            }

            BeginDraw(DrawContext.Sprites);
            SpriteBatch.Draw(Texture, Destination, Source, ColorMask);
        }

        public void DrawTextureTo(IUIImageResource Texture, Rectangle? Source, Rectangle Destination, Color ColorMask)
            => DrawTextureTo(Texture.GetTexture2D(), Source, Destination, ColorMask);

        public void DrawTextureTo(IUIImageResource Texture, Rectangle? Source, Rectangle Destination, Color ColorMask,
            Vector2 Origin, float Rotation = 0f, float Depth = 0f, UIDrawFlip Flip = UIDrawFlip.None)
            => DrawTextureTo(Texture.GetTexture2D(), Source, Destination, ColorMask, Origin, Rotation, Depth, MonoGameRenderInterop.ToSpriteEffects(Flip));

        /// <summary>Draw a texture to a given <paramref name="Destination"/> <see cref="Rectangle"/></summary>
        public void DrawTextureTo(Texture2D Texture, Rectangle? Source, Rectangle Destination, Color ColorMask,
            Vector2 Origin, float Rotation = 0f, float Depth = 0f, SpriteEffects Effects = SpriteEffects.None)
        {
            if (Destination.Width < 1 || Destination.Height < 1)
            {
                return;
            }

            BeginDraw(DrawContext.Sprites);
            SpriteBatch.Draw(Texture, Destination, Source, ColorMask, Rotation, Origin, Effects, Depth);
        }

        /// <summary>Draw a texture at a given <paramref name="Destination"/> point</summary>
        public void DrawTextureAt(Texture2D Texture, Rectangle? Source, Vector2 Destination)
        {
            DrawTextureAt(Texture, Source, Destination, Color.White);
        }

        /// <summary>Draw a texture at a given <paramref name="Destination"/> point</summary>
        public void DrawTextureAt(Texture2D Texture, Rectangle? Source, Vector2 Destination, Color ColorMask)
        {
            BeginDraw(DrawContext.Sprites);
            SpriteBatch.Draw(Texture, Destination, Source, ColorMask);
        }

        public void DrawTextureAt(IUIImageResource Texture, Rectangle? Source, Vector2 Destination, Color ColorMask,
            Vector2 Origin, float Rotation = 0f, float ScaleX = 1f, float ScaleY = 1f, float Depth = 0f, UIDrawFlip Flip = UIDrawFlip.None)
            => DrawTextureAt(Texture.GetTexture2D(), Source, Destination, ColorMask, Origin, Rotation, ScaleX, ScaleY, Depth, MonoGameRenderInterop.ToSpriteEffects(Flip));

        /// <summary>Draw a texture at a given <paramref name="Destination"/> point</summary>
        public void DrawTextureAt(Texture2D Texture, Rectangle? Source, Vector2 Destination, Color ColorMask,
            Vector2 Origin, float Rotation = 0f, float ScaleX = 1f, float ScaleY = 1f, float Depth = 0f, SpriteEffects Effects = SpriteEffects.None)
        {
            BeginDraw(DrawContext.Sprites);
            if (ScaleX == ScaleY)
            {
                SpriteBatch.Draw(Texture, Destination, Source, ColorMask, Rotation, Origin, ScaleX, Effects, Depth);
            }
            else
            {
                SpriteBatch.Draw(Texture, Destination, Source, ColorMask, Rotation, Origin, new Vector2(ScaleX, ScaleY), Effects, Depth);
            }
        }
        #endregion Draw Texture

        #region Draw Text

        /// <summary>
        /// Draws <paramref name="Text"/> using the active <see cref="ITextEngine"/>, while
        /// ensuring the correct <see cref="DrawContext"/> has been started on this transaction.
        /// The <see cref="Microsoft.Xna.Framework.Graphics.SpriteBatch"/> (<see cref="SpriteBatch"/>) owned by this transaction is passed
        /// automatically and is therefore not a parameter here, unlike the lower-level
        /// <see cref="IMonoGameTextRenderer.DrawText"/> overload.
        /// </summary>
        public void DrawTextViaEngine(
            MGUI.Shared.Text.ResolvedFont Font,
            string Text,
            Vector2 Position,
            Color Color,
            Vector2 Origin,
            float Scale,
            float Rotation = 0f,
            float Depth    = 0f,
            UIDrawFlip Flip = UIDrawFlip.None)
        {
            if (string.IsNullOrEmpty(Text) || Font?.IsAvailable != true)
            {
                return;
            }

            BeginDraw(DrawContext.Sprites);
            TextRenderer.DrawText(this, Font, Text, Position, Color, Origin, Scale, Rotation, Depth, Flip);
        }

        /// <summary>Draws a span of characters through the active text engine, without building a string.</summary>
        public void DrawTextViaEngine(
            MGUI.Shared.Text.ResolvedFont Font,
            ReadOnlySpan<char> Text,
            Vector2 Position,
            Color Color,
            Vector2 Origin,
            float Scale,
            float Rotation = 0f,
            float Depth    = 0f,
            UIDrawFlip Flip = UIDrawFlip.None)
        {
            if (Text.IsEmpty || Font?.IsAvailable != true)
            {
                return;
            }

            BeginDraw(DrawContext.Sprites);
            TextRenderer.DrawText(this, Font, Text, Position, Color, Origin, Scale, Rotation, Depth, Flip);
        }

        /// <param name="Family">The font to use</param>
        /// <param name="DesiredFontSize">The desired size of the text, in points. The text is drawn at the scale it is measured with (ADR-0023).</param>
        public Vector2 DrawShadowedText(string Family, string Text, Vector2 Position, Color TextColor, Color ShadowColor,
            int DesiredFontSize, float XOffset = 1, float YOffset = 1)
            => DrawShadowedText(Family, CustomFontStyles.Normal, Text, Position, TextColor, ShadowColor, DesiredFontSize, XOffset, YOffset);

        // Both DrawShadowedText and MeasureText guard with `resolved.NativeFont == null`
        // (not `&& resolved.IsFallback`) so the null-check is consistent across all
        // text-rendering paths in DrawTransaction.  Verified as part of PR #35 review.
        /// <param name="Family">The font to use</param>
        /// <param name="DesiredFontSize">The desired size of the text, in points. The text is drawn at the scale it is measured with (ADR-0023).</param>
        /// <returns>The measured size of <paramref name="Text"/>, which is also its drawn size.</returns>
        public Vector2 DrawShadowedText(string Family, CustomFontStyles Style, string Text, Vector2 Position, Color TextColor, Color ShadowColor,
            int DesiredFontSize, float XOffset = 1, float YOffset = 1)
        {
            // Resolve and measure once; draw twice (shadow + text) to avoid redundant font resolves
            var resolved = TextEngine.ResolveFont(new FontSpec(Family, DesiredFontSize, Style));
            if (!resolved.IsAvailable)
            {
                return Vector2.Zero;
            }

            float scale = resolved.ExactScale;
            Vector2 size = TextEngine.MeasureText(resolved, Text);
            Vector2 drawPosition = Position + (resolved.DrawOrigin * scale);

            BeginDraw(DrawContext.Sprites);
            TextRenderer.DrawText(this, resolved, Text, drawPosition + new Vector2(XOffset, YOffset), ShadowColor, resolved.DrawOrigin, scale);
            TextRenderer.DrawText(this, resolved, Text, drawPosition, TextColor, resolved.DrawOrigin, scale);
            return size;
        }

        /// <returns>The size of <paramref name="Text"/> at the scale it is drawn with (ADR-0023).</returns>
        public Vector2 MeasureText(string Family, CustomFontStyles Style, string Text, int DesiredFontSize)
        {
            if (string.IsNullOrEmpty(Text))
            {
                return Vector2.Zero;
            }

            var resolved = TextEngine.ResolveFont(new FontSpec(Family, DesiredFontSize, Style));
            if (!resolved.IsAvailable)
            {
                return Vector2.Zero;
            }

            return TextEngine.MeasureText(resolved, Text);
        }

        /// <summary>Renders the given <paramref name="Text"/> using <see cref="CustomFontStyles.Normal"/> style.</summary>
        /// <param name="Family">The font to use</param>
        /// <param name="DesiredFontSize">The desired size of the text, in points. The text is drawn at the scale it is measured with (ADR-0023).</param>
        public Vector2 DrawText(string Family, string Text, Vector2 Position, Color Color, int DesiredFontSize)
            => DrawText(Family, CustomFontStyles.Normal, Text, Position, Color, DesiredFontSize);

        /// <param name="Family">The font to use</param>
        /// <param name="DesiredFontSize">The desired size of the text, in points. The text is drawn at the scale it is measured with (ADR-0023).</param>
        /// <returns>The measured size of <paramref name="Text"/>, which is also its drawn size.</returns>
        public Vector2 DrawText(string Family, CustomFontStyles Style, string Text, Vector2 Position, Color Color, int DesiredFontSize)
        {
            var resolved = TextEngine.ResolveFont(new FontSpec(Family, DesiredFontSize, Style));
            if (!resolved.IsAvailable)
            {
#if DEBUG
                throw new KeyNotFoundException($"No font found for Family={Family} and Style={Style}");
#else
                return Vector2.Zero;
#endif
            }

            // Measure before drawing so we return the correct size without a second engine call.
            float scale = resolved.ExactScale;
            Vector2 size = TextEngine.MeasureText(resolved, Text);

            BeginDraw(DrawContext.Sprites);
            TextRenderer.DrawText(this, resolved, Text, Position + (resolved.DrawOrigin * scale), Color, resolved.DrawOrigin, scale);
            return size;
        }
        #endregion Draw Text

        #region Draw Geometry
        /// <summary>Returns the first of the three contexts that is set and is not <see cref="DrawContext.None"/>. Three parameters, not a
        /// <see langword="params"/> array: this runs for every shape drawn, and an array per call was 48 bytes.</summary>
        private static DrawContext GetFirstValidDrawContext(DrawContext? First, DrawContext Second, DrawContext Third)
        {
            if (First.HasValue && First.Value != DrawContext.None)
            {
                return First.Value;
            }

            if (Second != DrawContext.None)
            {
                return Second;
            }

            if (Third != DrawContext.None)
            {
                return Third;
            }

            throw new InvalidOperationException("Sequence contains no matching element");
        }

        #region Rectangles
        public void StrokeAndFillRectangle(Vector2 Origin, RectangleF Destination, Color StrokeColor, Color FillColor, int StrokeThickness, DrawContext? PreferredContext = null)
            => StrokeAndFillRectangle(Origin, Destination, StrokeColor, FillColor, new Thickness(StrokeThickness), PreferredContext);
        public void StrokeAndFillRectangle(Vector2 Origin, RectangleF Destination, Color StrokeColor, Color FillColor, Thickness StrokeThickness, DrawContext? PreferredContext = null)
        {
            FillRectangle(Origin, Destination.GetCompressed(StrokeThickness), FillColor, PreferredContext);
            StrokeRectangle(Origin, Destination, StrokeColor, StrokeThickness, PreferredContext);
        }

        public void StrokeRectangle(Vector2 Origin, RectangleF Destination, Color Color, Thickness Thickness, DrawContext? PreferredContext = null)
        {
            if (Destination.Width.IsAlmostZero() || Destination.Height.IsAlmostZero() || Thickness.IsEmpty())
            {
                return;
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            float LeftEdgeWidth = Math.Min(Thickness.Left, Destination.Width);
            float TopEdgeHeight = Math.Min(Thickness.Top, Destination.Height);
            float RightEdgeWidth = Math.Min(Thickness.Right, Destination.Width);
            float BottomEdgeHeight = Math.Min(Thickness.Bottom, Destination.Height);

            if (LeftEdgeWidth > 0.0f && !LeftEdgeWidth.IsAlmostZero())
            {
                RectangleF LeftEdge = new(Destination.Left, Destination.Top + TopEdgeHeight, LeftEdgeWidth, Destination.Height - TopEdgeHeight - BottomEdgeHeight);
                FillRectangle(Origin, LeftEdge, Color, Ctx);
            }

            if (TopEdgeHeight > 0.0f && !TopEdgeHeight.IsAlmostZero())
            {
                RectangleF TopEdge = new(Destination.Left, Destination.Top, Destination.Width, TopEdgeHeight);
                FillRectangle(Origin, TopEdge, Color, Ctx);
            }

            if (RightEdgeWidth > 0.0f && !RightEdgeWidth.IsAlmostZero())
            {
                RectangleF RightEdge = new(Destination.Right - RightEdgeWidth, Destination.Top + TopEdgeHeight, RightEdgeWidth, Destination.Height - TopEdgeHeight - BottomEdgeHeight);
                FillRectangle(Origin, RightEdge, Color, Ctx);
            }

            if (BottomEdgeHeight > 0.0f && !BottomEdgeHeight.IsAlmostZero())
            {
                RectangleF BottomEdge = new(Destination.Left, Destination.Bottom - BottomEdgeHeight, Destination.Width, BottomEdgeHeight);
                FillRectangle(Origin, BottomEdge, Color, Ctx);
            }
        }

        public void FillRectangle(Vector2 Origin, RectangleF Destination, Color Color, DrawContext? PreferredContext = null)
        {
            if (Destination.Width.IsAlmostZero() || Destination.Height.IsAlmostZero() || Color.A == 0)
            {
                return;
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            switch (Ctx)
            {
                case DrawContext.Sprites:
                    SpriteBatch.FillRectangle(Destination.GetTranslated(Origin), Color);
                    break;
                case DrawContext.Primitives:
                    RectangleVertices[0] = new Vector2(0, 0);
                    RectangleVertices[1] = new Vector2(Destination.Width, 0);
                    RectangleVertices[2] = new Vector2(Destination.Width, Destination.Height);
                    RectangleVertices[3] = new Vector2(0, Destination.Height);
                    FillPolygonPrimitive(Destination.Position + Origin, RectangleVertices, Color);
                    //PD.DrawSolidRectangle(Origin + Destination.Position, Destination.Width, Destination.Height, Color); // This defaults to DrawSolidPolygon(outline: true) which renders differently
                    //https://github.com/craftworkgames/MonoGame.Extended/blob/a3373ac26d90c9801b71b55679f1199fa4ec22a6/src/cs/MonoGame.Extended/VectorDraw/PrimitiveDrawing.cs
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {Ctx}");
            }
        }
        #endregion Rectangles

        #region Circle / Ellipse
        /// <summary>The maximum number of edges to use when approximating the geometry of a circle.<para/>
        /// This value is arbitrarily chosen to maintain reasonable performance and it's unlikely that a circle will ever be drawn with this many sides.</summary>
        private const int CircleMaxSides = 256;

        /// <param name="NumSides">How many sides to use when approximating the geometry of the circle. Recommended: 16-32. Max value = <see cref="CircleMaxSides"/></param>
        public void StrokeAndFillCircle(Vector2 Center, Color StrokeColor, Color FillColor, float Radius, float StrokeThickness = 1.0f, int NumSides = 32, DrawContext? PreferredContext = null)
        {
            if (Radius <= 0.0f || Radius.IsAlmostZero())
            {
                return;
            }

            if (Radius.IsAlmostEqual(StrokeThickness))
            {
                FillCircle(Center, StrokeColor, Radius, NumSides, PreferredContext);
            }
            else
            {
                FillCircle(Center, FillColor, Radius, NumSides, PreferredContext);
                StrokeCircle(Center, StrokeColor, Radius, StrokeThickness, NumSides, PreferredContext);
            }
        }

        /// <param name="NumSides">How many sides to use when approximating the geometry of the circle. Recommended: 16-32. Max value = <see cref="CircleMaxSides"/></param>
        public void StrokeCircle(Vector2 Center, Color Color, float Radius, float Thickness = 1.0f, int NumSides = 32, DrawContext? PreferredContext = null)
        {
            if (Radius <= 0.0f || Radius.IsAlmostZero() || Thickness <= 0.0f || Thickness.IsAlmostZero())
            {
                return;
            }

            if (NumSides > CircleMaxSides)
            {
                throw new ArgumentException($"{nameof(StrokeCircle)}.{nameof(NumSides)} cannot exceed {CircleMaxSides}.");
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            switch (Ctx)
            {
                case DrawContext.Sprites:
                    SpriteBatch.DrawCircle(Center, Radius, NumSides, Color, Thickness, 0.0f);
                    break;
                case DrawContext.Primitives:
                    //  The vertices of the circle, each moved towards the center by half of the thickness. Walked by index in a kept buffer:
                    //  a contour allocates nothing.
                    Span<Vector2> Vertices = GetOutlineBuffer(NumSides);
                    FillEllipseVertices(Vertices, Center, Radius, Radius);
                    for (int i = 0; i < Vertices.Length; i++)
                    {
                        Vertices[i] += (Center - Vertices[i]).NormalizedCopy().Scale(Thickness / 2f);
                    }

                    for (int i = 0; i < Vertices.Length; i++)
                    {
                        Vector2 CurrentStart = Vertices[i];
                        Vector2 CurrentEnd = Vertices[(i + 1) % Vertices.Length];
                        Vector2 PreviousStart = Vertices[(i - 1 + Vertices.Length) % Vertices.Length];

                        StrokeLineSegment(Vector2.Zero, CurrentStart, CurrentEnd, Color, Thickness, Ctx);

                        //  Draw a small triangle to fill in the empty space on the outer portion of the circle
                        Vector2 v0 = CurrentStart;
                        Vector2 v1 = v0 + (CurrentEnd - CurrentStart).RightNormal().NormalizedCopy().Scale(Thickness / 2f);
                        Vector2 v2 = v0 + (PreviousStart - CurrentStart).LeftNormal().NormalizedCopy().Scale(Thickness / 2f);
                        FillTrianglePrimitive(Vector2.Zero, v0, v1, v2, Color);
                    }
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {Ctx}");
            }
        }

        /// <param name="NumSides">How many sides to use when approximating the geometry of the circle. Recommended: 16-32. Max value = <see cref="CircleMaxSides"/></param>
        public void FillCircle(Vector2 Center, Color Color, float Radius, int NumSides = 32, DrawContext? PreferredContext = null)
        {
            if (Radius <= 0.0f || Radius.IsAlmostZero())
            {
                return;
            }

            if (NumSides > CircleMaxSides)
            {
                throw new ArgumentException($"{nameof(FillCircle)}.{nameof(NumSides)} cannot exceed {CircleMaxSides}.");
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            switch (Ctx)
            {
                case DrawContext.Sprites:
                    Texture2D CircleTexture = Backend.GetOrCreateWhiteCircleTexture(Radius, null, null);
                    float Scale = Radius * 2 / CircleTexture.Width;
                    DrawTextureAt(CircleTexture, null, Center - new Vector2(Radius), Color, Vector2.Zero, 0, Scale, Scale);
                    break;
                case DrawContext.Primitives:
                    PrimitiveDrawing.DrawSolidEllipse(Center, new Vector2(Radius), NumSides, Color, false);
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {Ctx}");
            }
        }

        //TODO: StrokeAndFillEllipse StrokeEllipse FillEllipse

        /// <param name="NumSides">How many sides to use when approximating the geometry of the ellipse. Recommended: 16-32. Max value = <see cref="CircleMaxSides"/></param>
        public void FillEllipse(Vector2 Center, float RadiusX, float RadiusY, Color Color, int NumSides = 32, DrawContext? PreferredContext = null)
        {
            if (RadiusX <= 0.0f || RadiusX.IsAlmostZero() || RadiusY <= 0.0f || RadiusY.IsAlmostZero())
            {
                return;
            }

            if (NumSides > CircleMaxSides)
            {
                throw new ArgumentException($"{nameof(FillEllipse)}.{nameof(NumSides)} cannot exceed {CircleMaxSides}.");
            }

            //  FillEllipse always uses the Primitives context because PD.DrawSolidEllipse is the most efficient path.
            //  No equivalent filled-ellipse primitive exists in SpriteBatch.
            BeginDraw(DrawContext.Primitives);
            PrimitiveDrawing.DrawSolidEllipse(Center, new Vector2(RadiusX, RadiusY), NumSides, Color, false);
        }

        /// <param name="NumSides">How many sides to use when approximating the geometry of the ellipse. Recommended: 16-32. Max value = <see cref="CircleMaxSides"/></param>
        public void StrokeEllipse(Vector2 Center, float RadiusX, float RadiusY, Color Color, float Thickness = 1.0f, int NumSides = 32, DrawContext? PreferredContext = null)
        {
            if (RadiusX <= 0.0f || RadiusX.IsAlmostZero() || RadiusY <= 0.0f || RadiusY.IsAlmostZero() || Thickness <= 0.0f || Thickness.IsAlmostZero())
            {
                return;
            }

            if (NumSides > CircleMaxSides)
            {
                throw new ArgumentException($"{nameof(StrokeEllipse)}.{nameof(NumSides)} cannot exceed {CircleMaxSides}.");
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            Span<Vector2> Vertices = GetOutlineBuffer(NumSides);
            FillEllipseVertices(Vertices, Center, RadiusX, RadiusY);
            for (int i = 0; i < NumSides; i++)
            {
                StrokeLineSegment(Vector2.Zero, Vertices[i], Vertices[(i + 1) % NumSides], Color, Thickness, Ctx);
            }
        }

        /// <param name="NumSides">How many sides to use when approximating the geometry of the ellipse. Recommended: 16-32. Max value = <see cref="CircleMaxSides"/></param>
        public void StrokeAndFillEllipse(Vector2 Center, float RadiusX, float RadiusY, Color StrokeColor, Color FillColor, float StrokeThickness = 1.0f, int NumSides = 32, DrawContext? PreferredContext = null)
        {
            if (RadiusX <= 0.0f || RadiusX.IsAlmostZero() || RadiusY <= 0.0f || RadiusY.IsAlmostZero())
            {
                return;
            }

            if (RadiusX.IsAlmostEqual(StrokeThickness) || RadiusY.IsAlmostEqual(StrokeThickness))
            {
                FillEllipse(Center, RadiusX, RadiusY, StrokeColor, NumSides, PreferredContext);
            }
            else
            {
                FillEllipse(Center, RadiusX, RadiusY, FillColor, NumSides, PreferredContext);
                StrokeEllipse(Center, RadiusX, RadiusY, StrokeColor, StrokeThickness, NumSides, PreferredContext);
            }
        }

        //Adapted from:
        //https://github.com/craftworkgames/MonoGame.Extended/blob/a3373ac26d90c9801b71b55679f1199fa4ec22a6/src/cs/MonoGame.Extended/Math/ShapeExtensions.cs
        //https://github.com/craftworkgames/MonoGame.Extended/blob/a3373ac26d90c9801b71b55679f1199fa4ec22a6/src/cs/MonoGame.Extended/VectorDraw/PrimitiveDrawing.cs
        public static Vector2[] GetCircleVertices(Vector2 origin, double radius, int sides, double angleOffset = 0.0)
        {
            const double max = 2.0 * Math.PI;
            var points = new Vector2[sides];
            var step = max / sides;
            var theta = 0.0 + angleOffset;

            for (var i = 0; i < sides; i++)
            {
                points[i] = origin + new Vector2((float)(radius * Math.Cos(theta)), (float)(radius * Math.Sin(theta)));
                theta += step;
            }

            return points;
        }

        /// <summary>The points of the circle or ellipse being stroked, kept from one call to the next.</summary>
        private Vector2[] _OutlineBuffer;

        private Span<Vector2> GetOutlineBuffer(int NumSides) => (_OutlineBuffer ??= new Vector2[CircleMaxSides]).AsSpan(0, NumSides);

        /// <summary>Writes the points of an ellipse, one per slot of <paramref name="vertices"/>; equal radii give the points of <see cref="GetCircleVertices"/>.</summary>
        private static void FillEllipseVertices(Span<Vector2> vertices, Vector2 origin, float radiusX, float radiusY)
        {
            var t = 0.0;
            var dt = 2.0 * Math.PI / vertices.Length;
            for (var i = 0; i < vertices.Length; i++, t += dt)
            {
                var x = (float)(radiusX * Math.Cos(t));
                var y = (float)(radiusY * Math.Sin(t));
                vertices[i] = origin + new Vector2(x, y);
            }
        }
        #endregion Circle / Ellipse

        #region Polygons
        public void StrokeAndFillPolygon(Vector2 Origin, IReadOnlyList<Vector2> Vertices, Color StrokeColor, Color FillColor, float StrokeThickness = 1.0f,
            bool CenterLinesOnVertices = true, WindingOrder? Order = null)
        {
            if (Vertices == null || Vertices.Count == 0)
            {
                throw new ArgumentException(null, $"{nameof(Vertices)}");
            }

            if (!CenterLinesOnVertices && StrokeColor == FillColor)
            {
                FillPolygon(Origin, Vertices, StrokeColor);
            }
            else
            {
                FillPolygon(Origin, Vertices, FillColor);
                StrokePolygon(Origin, Vertices, StrokeColor, StrokeThickness, CenterLinesOnVertices, Order, DrawContext.Primitives);
            }
        }

        /// <param name="CenterLinesOnVertices">If true, the <paramref name="Vertices"/> will represent the center of the line strokes. (I.E. the stroke will extend left of the vertex by half the <paramref name="Thickness"/>, and right of the vertex by half the <paramref name="Thickness"/>)<br/>
        /// If false, the <paramref name="Vertices"/> will represent the outer portion of the line strokes, meaning that the line stroke will extend inwards towards the center of the polygon by the <paramref name="Thickness"/> amount.</param>
        /// <param name="Order">The <see cref="WindingOrder"/> of the <paramref name="Vertices"/>.<para/>
        /// Will be dynamically computed if null. (Only used if <paramref name="CenterLinesOnVertices"/> is false)</param>
        public void StrokePolygon(Vector2 Origin, IReadOnlyList<Vector2> Vertices, Color Color, float Thickness = 1.0f, bool CenterLinesOnVertices = true, WindingOrder? Order = null, DrawContext? PreferredContext = null)
        {
            if (Thickness <= 0.0f || Thickness.IsAlmostZero())
            {
                return;
            }
            else if (Vertices == null || Vertices.Count == 0)
            {
                throw new ArgumentException(null, $"{nameof(Vertices)}");
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            //  The edges are the consecutive pairs of vertices, and the last vertex paired with the first one when there are more than two vertices
            //  (what GeneralUtils.SelectConsecutivePairs(true) enumerates), walked by index: a contour allocates nothing.
            int Count = Vertices.Count;
            int EdgeCount = Count < 3 ? Count - 1 : Count;

            if (CenterLinesOnVertices)
            {
                for (int i = 0; i < EdgeCount; i++)
                {
                    StrokeLineSegment(Origin, Vertices[i], Vertices[i + 1 == Count ? 0 : i + 1], Color, Thickness, Ctx);
                }
            }
            else
            {
                switch (Ctx)
                {
                    case DrawContext.Sprites:
                        //  DrawPolygon draws the polygon counter-clockwise: the polygon of the caller as it is, or a view of it in the opposite order. It reads the polygon during the call and neither modifies nor keeps it.
                        if (GetWindingOrder(Vertices, false) == WindingOrder.CounterClockwise)
                        {
                            SpriteBatch.DrawPolygon(Origin, Vertices, Color, Thickness, 0.0f);
                        }
                        else
                        {
                            ReversedPolygon.Source = Vertices;
                            SpriteBatch.DrawPolygon(Origin, ReversedPolygon, Color, Thickness, 0.0f);
                            ReversedPolygon.Source = null;
                        }
                        break;
                    case DrawContext.Primitives:
                        switch (Order ?? GetWindingOrder(Vertices, true))
                        {
                            //  Note: We offset the vertices towards the center by the thickness amount when drawing the triangles,
                            //  so that the vertices represent the outer bounds of the shape and the line is drawn inwards
                            case WindingOrder.Clockwise:
                                for (int i = 0; i < EdgeCount; i++)
                                {
                                    Vector2 Start = Vertices[i];
                                    Vector2 End = Vertices[i + 1 == Count ? 0 : i + 1];
                                    Vector2 Offset = (End - Start).RightNormal().NormalizedCopy().Scale(Thickness);
                                    FillTrianglePrimitive(Origin, Start, End, End + Offset, Color);
                                    FillTrianglePrimitive(Origin, End + Offset, Start + Offset, Start, Color);
                                }
                                break;
                            case WindingOrder.CounterClockwise:
                                for (int i = 0; i < EdgeCount; i++)
                                {
                                    Vector2 Start = Vertices[i];
                                    Vector2 End = Vertices[i + 1 == Count ? 0 : i + 1];
                                    Vector2 Offset = (End - Start).LeftNormal().NormalizedCopy().Scale(Thickness);
                                    FillTrianglePrimitive(Origin, Start, End, End + Offset, Color);
                                    FillTrianglePrimitive(Origin, End + Offset, Start + Offset, Start, Color);
                                }
                                break;
                            default: throw new NotImplementedException($"Unrecognized {nameof(WindingOrder)}: {Order}");
                        }
                        break;
                    default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {Ctx}");
                }
            }
        }

        /// <summary>The winding order that <see cref="Triangulator.DetermineWindingOrder"/> gives, by the same sum in the same order, without the array it takes.
        /// <paramref name="Closed"/> true: the polygon closed by its first vertex, as <c>Triangulator.DetermineWindingOrder(Vertices.Append(Vertices[0]).ToArray())</c> (the winding of the lines inside the vertices).
        /// <paramref name="Closed"/> false: the polygon as it is, as <c>Triangulator.DetermineWindingOrder(Vertices.ToArray())</c> (the winding that <c>EnsureWindingOrder</c> tests in the sprites context).</summary>
        private static WindingOrder GetWindingOrder(IReadOnlyList<Vector2> Vertices, bool Closed)
        {
            int Count = Vertices.Count;
            Vector2 Previous = Closed ? Vertices[0] : Vertices[Count - 1];
            float Sum = 0f;
            for (int i = 0; i <= (Closed ? Count : Count - 1); i++)
            {
                Vector2 Current = i == Count ? Vertices[0] : Vertices[i];
                Sum += (Current.X - Previous.X) * (Current.Y + Previous.Y);
                Previous = Current;
            }

            return Sum > 0f ? WindingOrder.Clockwise : WindingOrder.CounterClockwise;
        }

        /// <summary>The polygon that <c>Triangulator.ReverseWindingOrder</c> gives (the first vertex, then the others in the opposite order), read through the polygon it reverses instead of copied.
        /// The transaction keeps one: <see cref="StrokePolygon"/> sets <see cref="Source"/> for the duration of one call.</summary>
        private sealed class ReversedPolygonView : IReadOnlyList<Vector2>
        {
            public IReadOnlyList<Vector2> Source;

            public int Count => Source.Count;
            public Vector2 this[int index] => index == 0 ? Source[0] : Source[Source.Count - index];

            public IEnumerator<Vector2> GetEnumerator()
            {
                for (int i = 0; i < Count; i++)
                {
                    yield return this[i];
                }
            }

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private readonly ReversedPolygonView ReversedPolygon = new();

        /// <summary>Triangulates the polygons that <see cref="FillPolygon"/> and <see cref="FillRectangle"/> (primitives context) fill: it keeps its buffers, so a fill allocates nothing
        /// once they have grown to the biggest polygon seen (MGUI ADR-0038). It gives the triangles that <c>PrimitiveDrawing.DrawSolidPolygon</c> would give.</summary>
        private readonly PolygonTriangulator FillTriangulator = new();

        /// <summary>The four vertices of the rectangle that <see cref="FillRectangle"/> fills in the primitives context. Rewritten at each call, read during it.</summary>
        private readonly Vector2[] RectangleVertices = new Vector2[4];

        /// <summary>The array of <see cref="FillPolygonPrimitive"/> for a polygon of two vertices that does not come as an array (<c>DrawSolidPolygon</c> takes an array).</summary>
        private readonly Vector2[] TwoVertices = new Vector2[2];

        public void FillPolygon(Vector2 Origin, IEnumerable<Vector2> Vertices, Color Color)
        {
            IReadOnlyList<Vector2> Polygon = GetPolygonVertices(Vertices);

            BeginDraw(DrawContext.Primitives);
            //Vector2[] CCWVertices = Triangulator.EnsureWindingOrder(Vertices.ToArray(), WindingOrder.CounterClockwise);
            //PD.DrawSolidPolygon(Origin, CCWVertices, Color, false);
            FillPolygonPrimitive(Origin, Polygon, Color);
        }

        /// <summary>An array or a list is returned as it is, and only another enumeration is copied to a new array.</summary>
        private static IReadOnlyList<Vector2> GetPolygonVertices(IEnumerable<Vector2> Vertices)
        {
            if (Vertices is IReadOnlyList<Vector2> VertexList)
            {
                if (VertexList.Count == 0)
                {
                    throw new ArgumentException(null, $"{nameof(Vertices)}");
                }

                return VertexList;
            }

            if (Vertices == null || !Vertices.Any())
            {
                throw new ArgumentException(null, $"{nameof(Vertices)}");
            }

            return Vertices.ToArray();
        }

        /// <summary>What <c>PrimitiveDrawing.DrawSolidPolygon(Origin, Polygon, Color, false)</c> of MonoGame.Extended does, without its allocations (it triangulates with a
        /// <c>Triangulator</c> that allocates at each call): the same guard when the batch is not ready, the same outline for a polygon of two vertices (it is still delegated to
        /// <c>DrawSolidPolygon</c>), otherwise the same triangles, each vertex added to the batch as <c>DrawSolidPolygon</c> adds it (<c>FillPolygonGpuTests</c> reads the batch to prove it).</summary>
        private void FillPolygonPrimitive(Vector2 Origin, IReadOnlyList<Vector2> Polygon, Color Color)
        {
            if (!PrimitiveBatch.IsReady())
            {
                throw new InvalidOperationException("BeginCustomDraw must be called before drawing anything.");
            }

            if (Polygon is Vector2[] PolygonArray)
            {
                if (PolygonArray.Length == 2)
                {
                    PrimitiveDrawing.DrawSolidPolygon(Origin, PolygonArray, Color, false);
                    return;
                }

                FillTriangulator.Triangulate(PolygonArray);
            }
            else
            {
                if (Polygon.Count == 2)
                {
                    TwoVertices[0] = Polygon[0];
                    TwoVertices[1] = Polygon[1];
                    PrimitiveDrawing.DrawSolidPolygon(Origin, TwoVertices, Color, false);
                    return;
                }

                FillTriangulator.Triangulate(Polygon);
            }

            ReadOnlySpan<Vector2> OrderedVertices = FillTriangulator.Vertices;
            ReadOnlySpan<int> Indices = FillTriangulator.Indices;
            for (int i = 0; i < Indices.Length; i++)
            {
                Vector2 Vertex = OrderedVertices[Indices[i]];
                PrimitiveBatch.AddVertex(new Vector2(Vertex.X + Origin.X, Vertex.Y + Origin.Y), Color, PrimitiveType.TriangleList);
            }
        }
        #endregion Polygons

        #region Points
        public enum PointShape
        {
            Square,
            Circle
        }

        public void StrokeAndFillPoint(Vector2 Position, Color StrokeColor, Color FillColor, float Radius = 3.0f, int StrokeThickness = 1, PointShape Shape = PointShape.Circle, DrawContext? PreferredContext = null)
        {
            if (Radius.IsAlmostEqual(StrokeThickness))
            {
                FillPoint(Position, StrokeColor, Radius, Shape, PreferredContext);
            }
            else
            {
                FillPoint(Position, FillColor, Radius, Shape, PreferredContext);
                StrokePoint(Position, StrokeColor, Radius, StrokeThickness, Shape, PreferredContext);
            }
        }

        public void StrokePoint(Vector2 Position, Color Color, float Radius = 1.0f, int Thickness = 1, PointShape Shape = PointShape.Circle, DrawContext? PreferredContext = null)
        {
            if (Radius <= 0.0f || Radius.IsAlmostZero() || Thickness <= 0)
            {
                return;
            }

            if (Radius.IsAlmostEqual(Thickness))
            {
                FillPoint(Position, Color, Radius, Shape, PreferredContext);
            }
            else
            {
                switch (Shape)
                {
                    case PointShape.Circle:
                        StrokeCircle(Position, Color, Radius, Thickness, 32, PreferredContext);
                        break;
                    case PointShape.Square:
                        StrokeRectangle(Vector2.Zero, new RectangleF(Position.X - Radius, Position.Y - Radius, Radius * 2, Radius * 2), Color, new Thickness(Thickness), PreferredContext);
                        break;
                    default: throw new NotImplementedException($"Unrecognized {nameof(PointShape)}: {Shape}");
                }
            }
        }

        public void FillPoint(Vector2 Position, Color Color, float Radius = 1.0f, PointShape Shape = PointShape.Circle, DrawContext? PreferredContext = null)
        {
            if (Radius <= 0.0f || Radius.IsAlmostZero())
            {
                return;
            }

            switch (Shape)
            {
                case PointShape.Circle:
                    FillCircle(Position, Color, Radius, 32, PreferredContext);
                    break;
                case PointShape.Square:
                    FillRectangle(Vector2.Zero, new RectangleF(Position.X - Radius, Position.Y - Radius, Radius * 2, Radius * 2), Color, PreferredContext);
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(PointShape)}: {Shape}");
            }
        }
        #endregion Points

        public void StrokeLineSegment(Vector2 Origin, Vector2 Start, Vector2 End, Color Color, float Thickness = 1.0f, DrawContext? PreferredContext = null)
        {
            if (Start.IsAlmostEqualTo(End) || Thickness <= 0.0f || Thickness.IsAlmostZero())
            {
                return;
            }

            DrawContext Ctx = GetFirstValidDrawContext(PreferredContext, CurrentContext, DrawContext.Sprites);
            BeginDraw(Ctx);

            switch (Ctx)
            {
                case DrawContext.Sprites:
                    SpriteBatch.DrawLine(Origin + Start, Origin + End, Color, Thickness, 0.0f);
                    break;
                case DrawContext.Primitives:
                    Vector2 Offset = (End - Start).LeftNormal().NormalizedCopy().Scale(Thickness / 2f);
                    FillTrianglePrimitive(Origin, Start - Offset, End + Offset, End - Offset, Color);
                    FillTrianglePrimitive(Origin, Start + Offset, End + Offset, Start - Offset, Color);
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {Ctx}");
            }
        }

        private void FillTrianglePrimitive(Vector2 Origin, Vector2 v0, Vector2 v1, Vector2 v2, Color Color)
        {
            if (!PrimitiveBatch.IsReady() || CurrentContext != DrawContext.Primitives)
            {
                throw new InvalidOperationException($"{nameof(MonoGame.Extended.VectorDraw.PrimitiveBatch)}.{nameof(MonoGame.Extended.VectorDraw.PrimitiveBatch.Begin)} must be called before drawing anything.");
            }
            else if (CurrentRasterizerState.CullMode != CullMode.None)
            {
                string ErrorMessage = $"{nameof(DrawTransaction)}.{nameof(FillTrianglePrimitive)} does not account for the winding order of the vertices and may not work correctly " +
                    $"if the {nameof(RasterizerState)}'s {nameof(CullMode)} is not set to '{nameof(CullMode.None)}'.";
                throw new NotImplementedException(ErrorMessage);
            }

            PrimitiveBatch.AddVertex(v0 + Origin, Color, PrimitiveType.TriangleList);
            PrimitiveBatch.AddVertex(v1 + Origin, Color, PrimitiveType.TriangleList);
            PrimitiveBatch.AddVertex(v2 + Origin, Color, PrimitiveType.TriangleList);
        }

        public void FillTriangle(Vector2 Origin, Vector2 v0, Color c0, Vector2 v1, Color c1, Vector2 v2, Color c2)
        {
            if (CurrentRasterizerState.CullMode != CullMode.None)
            {
                string ErrorMessage = $"{nameof(DrawTransaction)}.{nameof(FillTriangle)} does not account for the winding order of the vertices and may not work correctly " +
                    $"if the {nameof(RasterizerState)}'s {nameof(CullMode)} is not set to '{nameof(CullMode.None)}'.";
                throw new NotImplementedException(ErrorMessage);
            }

            BeginDraw(DrawContext.Primitives);
            PrimitiveBatch.AddVertex(v0 + Origin, c0, PrimitiveType.TriangleList);
            PrimitiveBatch.AddVertex(v1 + Origin, c1, PrimitiveType.TriangleList);
            PrimitiveBatch.AddVertex(v2 + Origin, c2, PrimitiveType.TriangleList);
        }

        private VertexPositionColorTexture[] TexturedVertexBuffer = Array.Empty<VertexPositionColorTexture>();
        private short[] TexturedIndexBuffer = Array.Empty<short>();

        /// <summary>Textured triangle-list path: the counterpart of <see cref="FillTriangle"/> for textured paints on rounded geometry.
        /// Issues its own GPU call through <see cref="MainRenderer.TexturedPrimitiveEffect"/> with the same projection and transform as the
        /// <see cref="DrawContext.Primitives"/> context and the same device states, so it composes with the scissor/stencil clip pipeline and
        /// honours <see cref="DrawSettings.SamplerType"/> (a Wrap sampler tiles the texture).</summary>
        public void DrawTexturedTriangleList(Vector2 Origin, IUIImageResource Texture, IReadOnlyList<Vector2> Vertices, IReadOnlyList<Vector2> TextureCoordinates,
            IReadOnlyList<int> Indices, Color ColorMask)
        {
            if (Texture == null || Texture.IsDisposed || Vertices == null || Vertices.Count == 0 || Indices == null || Indices.Count < 3)
            {
                return;
            }

            if (TextureCoordinates == null || TextureCoordinates.Count != Vertices.Count)
            {
                throw new ArgumentException($"{nameof(TextureCoordinates)} must contain exactly one entry per vertex.", nameof(TextureCoordinates));
            }

            if (Vertices.Count > short.MaxValue)
            {
                throw new NotSupportedException($"{nameof(DrawTexturedTriangleList)} supports at most {short.MaxValue} vertices per call (16-bit index buffer).");
            }

            if (CurrentRasterizerState.CullMode != CullMode.None)
            {
                string ErrorMessage = $"{nameof(DrawTransaction)}.{nameof(DrawTexturedTriangleList)} does not account for the winding order of the vertices and may not work correctly " +
                    $"if the {nameof(RasterizerState)}'s {nameof(CullMode)} is not set to '{nameof(CullMode.None)}'.";
                throw new NotImplementedException(ErrorMessage);
            }

            Texture2D texture = Texture.GetTexture2D();
            int primitiveCount = Indices.Count / 3;
            int indexCount = primitiveCount * 3;

            if (TexturedVertexBuffer.Length < Vertices.Count)
            {
                TexturedVertexBuffer = new VertexPositionColorTexture[Math.Max(Vertices.Count, TexturedVertexBuffer.Length * 2)];
            }

            if (TexturedIndexBuffer.Length < indexCount)
            {
                TexturedIndexBuffer = new short[Math.Max(indexCount, TexturedIndexBuffer.Length * 2)];
            }

            for (int i = 0; i < Vertices.Count; i++)
            {
                Vector2 position = Vertices[i] + Origin;
                TexturedVertexBuffer[i] = new VertexPositionColorTexture(new Vector3(position.X, position.Y, 0f), ColorMask, TextureCoordinates[i]);
            }

            for (int i = 0; i < indexCount; i++)
            {
                TexturedIndexBuffer[i] = checked((short)Indices[i]);
            }

            //  Flush whichever batch is open, then draw immediately with the primitive device states; the next call re-begins a batch as needed.
            EndDraw(CurrentContext);
            ApplyPrimitiveDeviceStates();

            BasicEffect effect = Backend.TexturedPrimitiveEffect;
            effect.Projection = PrimitiveProjectionMatrix;
            effect.View = CurrentSettings.Transform;
            effect.World = Matrix.Identity;
            effect.Texture = texture;

            foreach (EffectPass pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                GraphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, TexturedVertexBuffer, 0, Vertices.Count, TexturedIndexBuffer, 0, primitiveCount);
            }
        }

        /// <summary>Fills the given quadrilateral using <see cref="SamplerType.LinearClamp"/> to produce gradient color interpolation.</summary>
        public void FillQuadrilateralLinearClamp(Vector2 Origin, Vector2 v0, Color c0, Vector2 v1, Color c1, Vector2 v2, Color c2, Vector2 v3, Color c3)
        {
            if (CurrentRasterizerState.CullMode != CullMode.None)
            {
                string ErrorMessage = $"{nameof(DrawTransaction)}.{nameof(FillQuadrilateralLinearClamp)} does not account for the winding order of the vertices and may not work correctly " +
                    $"if the {nameof(RasterizerState)}'s {nameof(CullMode)} is not set to '{nameof(CullMode.None)}'.";
                throw new NotImplementedException(ErrorMessage);
            }

            using (SetDrawSettingsTemporary(DerivedSettings.WithSampler(CurrentSettings, SamplerType.LinearClamp)))
            {
                BeginDraw(DrawContext.Primitives);

                PrimitiveBatch.AddVertex(v0 + Origin, c0, PrimitiveType.TriangleList);
                PrimitiveBatch.AddVertex(v1 + Origin, c1, PrimitiveType.TriangleList);
                PrimitiveBatch.AddVertex(v2 + Origin, c2, PrimitiveType.TriangleList);

                PrimitiveBatch.AddVertex(v2 + Origin, c2, PrimitiveType.TriangleList);
                PrimitiveBatch.AddVertex(v3 + Origin, c3, PrimitiveType.TriangleList);
                PrimitiveBatch.AddVertex(v0 + Origin, c0, PrimitiveType.TriangleList);
            }
        }

        /*
        #if DEBUG
                    if (DateTime.Now.Second % 2 == 0)
                        Ctx = DrawContext.Primitives;
                    else
                    {
                        Ctx = DrawContext.Sprites;
                        Color = Color * 0.9f;
                    }
        #endif
        */

        //Assume Transform.M11/Transform.M12 are the scale
        //if both values are the same, then you can convert a scalar to another scaled/unscaled scalar value
        #endregion Draw Geometry
        #endregion Draw

        private readonly RenderTargetBinding[] _SingleRenderTargetBinding = new RenderTargetBinding[1];

        /// <summary>The first render target bound to the device, or null for the back buffer. Read without the array that
        /// <see cref="GraphicsDevice.GetRenderTargets()"/> creates when one target is bound, which is the case of every target this transaction sets.</summary>
        private RenderTarget2D GetCurrentRenderTarget()
        {
            int count = GraphicsDevice.RenderTargetCount;
            if (count == 0)
            {
                return null;
            }

            if (count == 1)
            {
                GraphicsDevice.GetRenderTargets(_SingleRenderTargetBinding);
                RenderTarget2D target = _SingleRenderTargetBinding[0].RenderTarget as RenderTarget2D;
                _SingleRenderTargetBinding[0] = default;
                return target;
            }

            return GraphicsDevice.GetRenderTargets()[0].RenderTarget as RenderTarget2D;
        }

        /// <param name="ClearColor">Optional. If not null, the new render target will be immediately cleared with this color. Only used if the render target actually changed.</param>
        public void SetRenderTarget(RenderTarget2D New, Color? ClearColor)
        {
            RenderTarget2D CurrentTarget = GetCurrentRenderTarget();
            if (New != CurrentTarget)
            {
                EndDraw(CurrentContext);
                GraphicsDevice.SetRenderTarget(New);
                if (ClearColor.HasValue)
                {
                    GraphicsDevice.Clear(ClearColor.Value);
                }
            }
        }

        /// <summary>
        /// Drawing to a temporary render target example:<para/>
        /// <code xml:space="preserve">
        /// <see cref="RenderTarget2D"/> Temp = <see cref="RenderUtils.CreateRenderTarget(Microsoft.Xna.Framework.Graphics.GraphicsDevice, Rectangle, bool)"/>;<br/>
        /// using (Temp)<br/>
        /// {<br/>
        /// ⠀⠀⠀⠀using (<see cref="SetRenderTargetTemporary(RenderTarget2D, Color?)"/>)<br/>
        /// ⠀⠀⠀⠀{<br/>
        /// ⠀⠀⠀⠀⠀⠀⠀⠀//Draw something<br/>
        /// ⠀⠀⠀⠀}<para/>
        /// ⠀⠀⠀⠀//  Optionally, draw the temporary render target to the backbuffer<br/>
        /// ⠀⠀⠀⠀<see cref="DrawTextureAt(Texture2D, Rectangle?, Vector2)"/>;<br/>
        /// }</code>
        /// </summary>
        /// <param name="ClearColor">Optional. If not null, the new render target will be immediately cleared with this color. Only used if the render target actually changed.</param>
        public DrawStateHandle SetRenderTargetTemporary(RenderTarget2D New, Color? ClearColor)
        {
            RenderTarget2D CurrentTarget = GetCurrentRenderTarget();

            int slot = _TemporaryTargets.Acquire(CurrentTarget, out int generation);
            SetRenderTarget(New, ClearColor);
            return new DrawStateHandle(_TemporaryTargetOwner ??= new TemporaryTargetOwner(this), slot, generation);
        }

        public DrawStateHandle SetRenderTargetTemporary(IUIRenderTarget New, Color? ClearColor)
            => SetRenderTargetTemporary(New.GetRenderTarget2D(), ClearColor);

        internal RenderTargetLease RentTemporaryRenderTarget(int width, int height, bool preserveContents)
            => Backend.RentRenderTarget(width, height, preserveContents);

        internal void ReturnTemporaryRenderTarget(RenderTarget2D renderTarget)
            => Backend.ReturnRenderTarget(renderTarget);

        /// <param name="New">To change current settings, consider using '<see cref="CurrentSettings"/> with { ... }' record syntax.</param>
        public void SetDrawSettings(DrawSettings New)
        {
            if (New != null && New != CurrentSettings)
            {
                PreviousSettings = CurrentSettings;
                CurrentSettings = New;
                EndDraw(CurrentContext);
            }
        }

        /// <param name="New">To change current settings, consider using '<see cref="CurrentSettings"/> with { ... }' record syntax.</param>
        public DrawStateHandle SetDrawSettingsTemporary(DrawSettings New)
        {
            int slot = _TemporarySettings.Acquire(CurrentSettings, out int generation);
            SetDrawSettings(New);
            return new DrawStateHandle(_TemporarySettingsOwner ??= new TemporarySettingsOwner(this), slot, generation);
        }

        public DrawStateHandle SetTransformTemporary(Matrix Transform)
        {
            return SetDrawSettingsTemporary(DerivedSettings.WithTransform(CurrentSettings, Transform));
        }

        //  What each temporary change in force restores, one slot per change (ADR-0031).
        private readonly GenerationSlots<DrawSettings> _TemporarySettings = new();
        private readonly GenerationSlots<RenderTarget2D> _TemporaryTargets = new();
        private TemporarySettingsOwner _TemporarySettingsOwner;
        private TemporaryTargetOwner _TemporaryTargetOwner;

        private sealed class TemporarySettingsOwner : IDrawStateHandleOwner
        {
            private readonly DrawTransaction _Transaction;

            public TemporarySettingsOwner(DrawTransaction Transaction)
            {
                _Transaction = Transaction;
            }

            public void ReleaseDrawState(int Slot, int Generation)
            {
                if (_Transaction._TemporarySettings.TryRelease(Slot, Generation, out DrawSettings previous))
                {
                    _Transaction.SetDrawSettings(previous);
                }
            }
        }

        private sealed class TemporaryTargetOwner : IDrawStateHandleOwner
        {
            private readonly DrawTransaction _Transaction;

            public TemporaryTargetOwner(DrawTransaction Transaction)
            {
                _Transaction = Transaction;
            }

            public void ReleaseDrawState(int Slot, int Generation)
            {
                if (_Transaction._TemporaryTargets.TryRelease(Slot, Generation, out RenderTarget2D previous))
                {
                    _Transaction.SetRenderTarget(previous, null);
                }
            }
        }

        public ClipResolveResult ResolveClip(ClipDefinition Definition)
            => ClipManager.Resolve(Definition);

        public ClipHandle PushClipTemporary(ClipDefinition Definition)
            => ClipManager.Push(Definition);

        public string GetClipDiagnosticsDebugText()
            => ClipDiagnostics.ToDebugString();

        public ClipHandle PushRectangleClip(Rectangle? Bounds, bool IntersectWithCurrentClipTarget)
        {
            if (!Bounds.HasValue)
            {
                return PushScissorClip(null, false, NoClipResolution);
            }

            return ClipManager.PushRectangle(Bounds.Value, IntersectWithCurrentClipTarget);
        }

        internal ClipHandle PushRectangleClipCore(Rectangle Bounds, bool IntersectWithCurrentClipTarget, ClipResolveResult Resolution)
            => PushScissorClip(Bounds, IntersectWithCurrentClipTarget, Resolution);

        /// <summary>A scissor push whose handle reports the rectangle clip it was asked for, without creating the <see cref="ClipDefinition"/> that says so.</summary>
        internal ClipHandle PushRectangleClipCore(Rectangle Bounds, bool IntersectWithCurrentClipTarget)
            => PushScissorClip(Bounds, IntersectWithCurrentClipTarget, null);

        private ClipHandle PushScissorClip(Rectangle? Bounds, bool IntersectWithCurrentClipTarget, ClipResolveResult? Resolution)
        {
            Rectangle previousBounds = SpriteBatch.GraphicsDevice.ScissorRectangle;
            bool previousScissorState = CurrentSettings.UsesScissorTest;

            SetClipTarget(Bounds, IntersectWithCurrentClipTarget);
            Rectangle currentBounds = SpriteBatch.GraphicsDevice.ScissorRectangle;
            bool currentScissorState = CurrentSettings.UsesScissorTest;
            bool clipChanged = currentBounds != previousBounds || currentScissorState != previousScissorState;

            return _ClipSlots.Push(Resolution.HasValue
                ? ClipSlotState.Scissor(Resolution.Value, previousBounds, previousScissorState, clipChanged)
                : ClipSlotState.ScissorRectangle(Bounds.Value, IntersectWithCurrentClipTarget, previousBounds, previousScissorState, clipChanged));
        }

        /// <summary>The clips in force of this transaction: scissor, stencil and mask clips each take a slot, which holds what their release restores
        /// (ADR-0031).</summary>
        internal ClipSlots ClipSlots => _ClipSlots;

        void IClipSlotRestorer.RestoreClip(in ClipSlotState State)
        {
            if (State.Strategy == ClipStrategy.Scissor)
            {
                if (State.ScissorChanged)
                {
                    RestoreScissor(State.PreviousScissorBounds, State.PreviousScissorState);
                }
            }
            else if (State.Strategy == ClipStrategy.Stencil && State.Restore == null)
            {
                ClipManager.RestoreStencil(in State);
            }
            else
            {
                State.Restore?.Invoke();
            }
        }

        private void RestoreScissor(Rectangle PreviousBounds, bool PreviousScissorState)
        {
            EndDraw(CurrentContext);
            SpriteBatch.GraphicsDevice.ScissorRectangle = PreviousBounds;

            bool activeScissorState = CurrentSettings.UsesScissorTest;
            if (PreviousScissorState && !activeScissorState)
            {
                SetDrawSettings(WithRasterizerType(RasterizerType.SolidScissorTest));
            }
            else if (!PreviousScissorState && activeScissorState)
            {
                SetDrawSettings(WithRasterizerType(RasterizerType.Solid));
            }
        }

        /// <summary>The current settings with another rasterizer type. The last pair of settings that differed by that alone is kept, so that a clip that
        /// turns the scissor test off and a restore that turns it back on find each other's settings instead of creating new ones.</summary>
        private DrawSettings WithRasterizerType(RasterizerType Type)
        {
            DrawSettings current = CurrentSettings;
            if (ReferenceEquals(current, _RasterizerVariantA) && _RasterizerVariantB.RasterizerType == Type)
            {
                return _RasterizerVariantB;
            }
            if (ReferenceEquals(current, _RasterizerVariantB) && _RasterizerVariantA.RasterizerType == Type)
            {
                return _RasterizerVariantA;
            }

            DrawSettings changed = current with { RasterizerType = Type };
            _RasterizerVariantA = current;
            _RasterizerVariantB = changed;
            return changed;
        }

        /// <summary>What <see cref="PushRectangleClip"/> reports when it is given no bounds.</summary>
        private static readonly ClipResolveResult NoClipResolution = CreateNoClipResolution();

        private static ClipResolveResult CreateNoClipResolution()
        {
            ClipDefinition none = ClipDefinition.None(false);
            return new ClipResolveResult(none, none, ClipStrategy.None, false);
        }

        private readonly ClipSlots _ClipSlots;
        private DrawSettings _RasterizerVariantA;
        private DrawSettings _RasterizerVariantB;

        /// <summary>Sets the shader <see cref="Effect"/> applied during sprite batch rendering.</summary>
        public void SetEffect(Effect Effect)
            => SetDrawSettings(CurrentSettings with { BackendEffect = Effect });

        /// <summary>Sets the shader <see cref="Effect"/> applied during sprite batch rendering, and restores the previous effect when the returned handle is disposed.</summary>
        public DrawStateHandle SetEffectTemporary(Effect Effect)
            => SetDrawSettingsTemporary(DerivedSettings.WithEffect(CurrentSettings, Effect));

        internal void ClearStencil(int StencilValue = 0)
        {
            EndDraw(CurrentContext);
            GraphicsDevice.Clear(ClearOptions.Stencil, Color.Transparent, 0.0f, StencilValue);
        }

        internal void DrawClipGeometry(ClipGeometry Geometry)
        {
            if (Geometry.IsEmpty)
            {
                return;
            }

            for (int i = 0; i + 2 < Geometry.Indices.Count; i += 3)
            {
                Vector2 v0 = Geometry.Vertices[Geometry.Indices[i]];
                Vector2 v1 = Geometry.Vertices[Geometry.Indices[i + 1]];
                Vector2 v2 = Geometry.Vertices[Geometry.Indices[i + 2]];
                FillTriangle(Vector2.Zero, v0, Color.White, v1, Color.White, v2, Color.White);
            }
        }

        /// <param name="IntersectWithCurrentClipTarget">If true, rather than replacing the clip target with the given <paramref name="Bounds"/>,<br/>
        /// the clip target will be the intersection of the current clip target and the given <paramref name="Bounds"/></param>
        public void SetClipTarget(Rectangle? Bounds, bool IntersectWithCurrentClipTarget)
        {
            // The device scissor is in pixels of the render target; Bounds is in pixels of the view (ADR-0071).
            Rectangle CurrentBounds = SpriteBatch.GraphicsDevice.ScissorRectangle;

            bool IsScissorTesting = CurrentSettings.UsesScissorTest;
            bool ShouldScissorTest = Bounds.HasValue;

            Rectangle? DeviceBounds = Bounds.HasValue ? ToDeviceSpace(Bounds.Value) : null;

            if (IsScissorTesting && DeviceBounds.HasValue && IntersectWithCurrentClipTarget)
            {
                DeviceBounds = Rectangle.Intersect(DeviceBounds.Value, CurrentBounds);
            }

            if (DeviceBounds != CurrentBounds || IsScissorTesting != ShouldScissorTest)
            {
                EndDraw(CurrentContext);
                SpriteBatch.GraphicsDevice.ScissorRectangle = DeviceBounds ?? ToDeviceSpace(Backend.GetViewport(0));
                if (ShouldScissorTest && !IsScissorTesting)
                {
                    SetDrawSettings(WithRasterizerType(RasterizerType.SolidScissorTest));
                }
                else if (!ShouldScissorTest && IsScissorTesting)
                {
                    SetDrawSettings(WithRasterizerType(RasterizerType.Solid));
                }
            }
        }

        /// <summary>Compatibility wrapper kept for rectangle-only migration paths.</summary>
        /// <param name="IntersectWithCurrentClipTarget">If true, rather than replacing the clip target with the given <paramref name="Bounds"/>,<br/>
        /// the clip target will be the intersection of the current clip target and the given <paramref name="Bounds"/></param>
        public ClipHandle SetClipTargetTemporary(Rectangle? Bounds, bool IntersectWithCurrentClipTarget)
        {
            return PushRectangleClip(Bounds, IntersectWithCurrentClipTarget);
        }

        public void DisableClipTarget()
        {
            if (CurrentSettings.UsesScissorTest)
            {
                EndDraw(CurrentContext);
                SetDrawSettings(CurrentSettings with { RasterizerType = RasterizerType.Solid });
            }
        }

        /// <summary>Ends the batch, gives the <see cref="GraphicsDevice"/> back the render targets, viewport, scissor rectangle and rasterizer, blend,
        /// depth and sampler states it had when the transaction was opened (ADR-0069), and closes the transaction: the renderer hands this same object
        /// to its next draw, so it is not to be used after this call. This holds whether ending the batch succeeds or throws.</summary>
        public void Dispose()
        {
            try
            {
                EndDraw(CurrentContext);
            }
            finally
            {
                try
                {
                    RestoreDeviceState();
                }
                finally
                {
                    Backend.CloseDrawTransaction(this);
                }
            }
        }
    }
}
