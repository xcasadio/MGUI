using System;
using System.Collections.Generic;
using MGUI.Shared.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MGUI.Shared.Rendering.Clipping
{
    internal sealed class ClipManager
    {
        private readonly DrawTransaction _Owner;
        private readonly ClipBackendCapabilities _Capabilities;
        private int _ScissorClipCount;
        private int _StencilClipCount;
        private int _MaskClipCount;
        private int _MaxStencilDepth;
        private int _TemporaryRenderTargetRentCount;
        private int _TemporaryRenderTargetReuseCount;

        public ClipManager(DrawTransaction owner)
        {
            _Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _Capabilities = ClipBackendCapabilities.Default;
        }

        /// <summary>Puts the manager in the state its constructor gives it: the counts and the depths the diagnostics report are back to zero. A stencil
        /// clip left open by the previous use is forgotten: the next push clears the stencil buffer, as the first push of a new manager does.</summary>
        public void Rearm()
        {
            _ScissorClipCount = 0;
            _StencilClipCount = 0;
            _MaskClipCount = 0;
            _MaxStencilDepth = 0;
            _TemporaryRenderTargetRentCount = 0;
            _TemporaryRenderTargetReuseCount = 0;
            _StencilDepth = 0;
        }

        public ClipResolveResult Resolve(ClipDefinition definition)
            => ClipStrategyResolver.Resolve(definition, _Capabilities);

        public ClipDiagnosticsSnapshot GetDiagnostics()
            => new(_ScissorClipCount, _StencilClipCount, _MaskClipCount, _MaxStencilDepth,
                _TemporaryRenderTargetRentCount, _TemporaryRenderTargetReuseCount);

        public ClipHandle Push(ClipDefinition definition)
        {
            ClipResolveResult resolution = Resolve(definition);

            return resolution.Strategy switch
            {
                ClipStrategy.None => PushNoClip(resolution),
                ClipStrategy.Scissor => PushScissor(resolution),
                ClipStrategy.Stencil => PushStencil(resolution),
                ClipStrategy.Mask => PushMask(resolution),
                _ => throw new NotSupportedException($"Clip strategy '{resolution.Strategy}' is not available until the corresponding backend is installed.")
            };
        }

        /// <summary>Pushes the clip that <see cref="Push(ClipDefinition)"/> pushes for <see cref="ClipDefinition.Rectangle"/> (default strategy preference, scissor
        /// available), counted the same, without creating the definition.</summary>
        public ClipHandle PushRectangle(Rectangle bounds, bool intersectWithCurrentClip)
        {
            _ScissorClipCount++;
            return _Owner.PushRectangleClipCore(bounds, intersectWithCurrentClip);
        }

        private ClipHandle PushNoClip(ClipResolveResult resolution)
        {
            return _Owner.ClipSlots.Push(ClipSlotState.None(resolution));
        }

        private ClipHandle PushScissor(ClipResolveResult resolution)
        {
            _ScissorClipCount++;
            return _Owner.PushRectangleClipCore(resolution.Effective.Shape.Bounds, resolution.Effective.IntersectWithCurrentClip, resolution);
        }

        private int _StencilDepth;
        private const int MaxStencilDepth = 255;

        private ClipHandle PushStencil(ClipResolveResult resolution)
        {
            ClipGeometry geometry = resolution.Effective.Shape.Geometry ?? throw new InvalidOperationException(
                $"Clip '{resolution.Effective.DebugName ?? resolution.Effective.Kind.ToString()}' requires clip geometry for stencil rendering.");

            if (_StencilDepth == 0)
            {
                _Owner.ClearStencil(0);
            }

            if (_StencilDepth >= MaxStencilDepth)
            {
                throw new InvalidOperationException($"Maximum stencil clip nesting depth of {MaxStencilDepth} was exceeded.");
            }

            int parentDepth = _StencilDepth;
            int childDepth = _StencilDepth + 1;
            _StencilClipCount++;
            _MaxStencilDepth = Math.Max(_MaxStencilDepth, childDepth);

            using (_Owner.SetDrawSettingsTemporary(_Owner.StencilSettings.WithStencil(_Owner.CurrentSettings, BlendType.ColorWriteDisable,
                       DepthStencilType.StencilWriteIncrement, parentDepth)))
            {
                _Owner.DrawClipGeometry(geometry);
            }

            DrawSettings current = _Owner.CurrentSettings;
            DrawStateHandle stencilReadScope = _Owner.SetDrawSettingsTemporary(_Owner.StencilSettings.WithStencil(current, current.BlendType,
                DepthStencilType.StencilReadEqual, childDepth));
            _StencilDepth = childDepth;

            ClipResolveResult effectiveResolution = resolution with { StencilDepth = childDepth };

            return _Owner.ClipSlots.Push(ClipSlotState.Stencil(effectiveResolution, stencilReadScope, parentDepth, childDepth));
        }

        /// <summary>Ends the stencil clip of <paramref name="state"/>: back to the settings before it, its geometry taken off the stencil.</summary>
        public void RestoreStencil(in ClipSlotState state)
        {
            state.StencilReadScope.Dispose();

            using (_Owner.SetDrawSettingsTemporary(_Owner.StencilSettings.WithStencil(_Owner.CurrentSettings, BlendType.ColorWriteDisable,
                       DepthStencilType.StencilRestoreDecrement, state.ChildStencilDepth)))
            {
                _Owner.DrawClipGeometry(state.Resolution.Effective.Shape.Geometry.Value);
            }

            _StencilDepth = state.ParentStencilDepth;
        }

        private ClipHandle PushMask(ClipResolveResult resolution)
        {
            ClipGeometry geometry = resolution.Effective.Shape.Geometry ?? throw new InvalidOperationException(
                $"Clip '{resolution.Effective.DebugName ?? resolution.Effective.Kind.ToString()}' requires clip geometry for mask rendering.");
            // Bounds are always expressed in the current render-target space. Geometry stays in local draw space and
            // is shifted into the temporary target through the active transform so RenderScale and parent transforms stay aligned.
            Rectangle bounds = resolution.Effective.Shape.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return PushNoClip(resolution);
            }

            RenderTargetLease renderTargetLease = _Owner.RentTemporaryRenderTarget(bounds.Width, bounds.Height, false);
            RenderTarget2D maskTarget = renderTargetLease.Target;
            _MaskClipCount++;
            _TemporaryRenderTargetRentCount++;
            if (renderTargetLease.WasReused)
            {
                _TemporaryRenderTargetReuseCount++;
            }

            MaskScope scope = _FreeMaskScopes.Count > 0 ? _FreeMaskScopes.Pop() : new MaskScope(this);
            scope.Target = maskTarget;
            scope.Bounds = bounds;
            scope.DepthStencilDisable = _Owner.SetDrawSettingsTemporary(Derive(_Owner.CurrentSettings.BlendType));
            scope.RenderTarget = _Owner.SetRenderTargetTemporary(maskTarget, Color.Transparent);
            scope.ClipDisable = _Owner.PushRectangleClip(null, false);
            scope.Transform = _Owner.SetTransformTemporary(_Owner.CurrentSettings.Transform * Matrix.CreateTranslation(-bounds.Left, -bounds.Top, 0));

            using (_Owner.SetDrawSettingsTemporary(Derive(BlendType.Opaque)))
            {
                for (int i = 0; i + 2 < geometry.Indices.Count; i += 3)
                {
                    Vector2 v0 = geometry.Vertices[geometry.Indices[i]];
                    Vector2 v1 = geometry.Vertices[geometry.Indices[i + 1]];
                    Vector2 v2 = geometry.Vertices[geometry.Indices[i + 2]];
                    _Owner.FillTriangle(Vector2.Zero, v0, Color.Black, v1, Color.Black, v2, Color.Black);
                }
            }

            scope.MaskedContent = _Owner.SetDrawSettingsTemporary(Derive(BlendType.DestinationAlphaMask));

            return _Owner.ClipSlots.Push(ClipSlotState.WithCallback(ClipStrategy.Mask, resolution, scope.Restore));
        }

        /// <summary>The current settings without depth and stencil test and with <paramref name="blendType"/>, kept by the cache the stencil clips use.</summary>
        private DrawSettings Derive(BlendType blendType)
            => _Owner.StencilSettings.WithStencil(_Owner.CurrentSettings, blendType, DepthStencilType.None, _Owner.CurrentSettings.StencilReference);

        //  The mask clips that ended, reused by the next ones. A clip left open by a previous use keeps its scope, and its render target.
        private readonly Stack<MaskScope> _FreeMaskScopes = new();

        /// <summary>What a mask clip in force restores: its delegate is created once, so a push creates no closure.</summary>
        private sealed class MaskScope
        {
            private readonly ClipManager _Manager;

            public MaskScope(ClipManager manager)
            {
                _Manager = manager;
                Restore = End;
            }

            public Action Restore { get; }
            public RenderTarget2D Target;
            public Rectangle Bounds;
            public DrawStateHandle DepthStencilDisable;
            public DrawStateHandle RenderTarget;
            public ClipHandle ClipDisable;
            public DrawStateHandle Transform;
            public DrawStateHandle MaskedContent;

            private void End()
            {
                MaskedContent.Dispose();
                Transform.Dispose();
                RenderTarget.Dispose();
                ClipDisable.Dispose();
                DepthStencilDisable.Dispose();

                DrawTransaction owner = _Manager._Owner;
                owner.DrawTextureTo(Target, null, Bounds);
                owner.ReturnTemporaryRenderTarget(Target);
                Target = null;
                _Manager._FreeMaskScopes.Push(this);
            }
        }
    }
}