using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using OpenDreamClient.Rendering;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    private const int ViewTiles = 11; // DummyDreamInterfaceManager's, and world.view's default

    /// <summary>
    /// Draws a frame, which a headless client doesn't do by itself. Nothing shows, but what's in view is known afterwards.
    /// </summary>
    /// <returns>What it shows of the map</returns>
    private (Box2 View, MapId MapId) DrawView() {
        var entityManager = _client.ResolveDependency<IEntityManager>();
        var eye = _client.ResolveDependency<IPlayerManager>().LocalEntity!.Value;
        var position = entityManager.System<TransformSystem>().GetMapCoordinates(eye);
        var view = Box2.CenteredAround(position.Position, new Vector2(ViewTiles));
        var size = new Vector2i(ViewTiles, ViewTiles) * 32;

        using var viewport = _client.ResolveDependency<IClyde>().CreateViewport(size, null, null);
        viewport.RenderScale = Vector2.One;
        var args = MakeDrawArgs(OverlaySpace.WorldSpaceBelowWorld, null, viewport, new HeadlessRenderHandle(),
            new UIBox2i(Vector2i.Zero, size), EntityUid.Invalid, position.MapId, view, new Box2Rotated(view));
        DrawOverlay(_client.ResolveDependency<IOverlayManager>().GetOverlay<DreamViewOverlay>(), args);
        return (view, position.MapId);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern OverlayDrawArgs MakeDrawArgs(OverlaySpace space, IViewportControl viewportControl, IClydeViewport viewport,
        IRenderHandle renderHandle, in UIBox2i viewportBounds, in EntityUid mapUid, in MapId mapId, in Box2 worldAabb, in Box2Rotated worldBounds);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Draw")]
    private static extern void DrawOverlay(DreamViewOverlay overlay, in OverlayDrawArgs args);

    /// <summary>
    /// Draws nothing, but does everything that comes with drawing
    /// </summary>
    private sealed class HeadlessRenderHandle : IRenderHandle {
        public DrawingHandleScreen DrawingHandleScreen => null;
        public DrawingHandleWorld DrawingHandleWorld { get; } = new HeadlessDrawingHandle();

        public void RenderInRenderTarget(IRenderTarget target, Action a, Color? clearColor) => a();
        public void SetScissor(UIBox2i? scissorBox) { }

        public void DrawEntity(EntityUid entity, Vector2 position, Vector2 scale, Angle? worldRot, Angle eyeRotation = default,
            Direction? overrideDirection = null, SpriteComponent sprite = null, TransformComponent xform = null,
            SharedTransformSystem xformSystem = null, IReadOnlyList<SpriteComponent.PostShaderEntry> postShaders = null) { }
    }

    private sealed class HeadlessDrawingHandle() : DrawingHandleWorld(Texture.White) {
        private Matrix3x2 _transform = Matrix3x2.Identity;
        private ShaderInstance _shader;

        public override void SetTransform(in Matrix3x2 matrix) => _transform = matrix;
        public override Matrix3x2 GetTransform() => _transform;
        public override void UseShader(ShaderInstance shader) => _shader = shader;
        public override ShaderInstance GetShader() => _shader;
        public override void RenderInRenderTarget(IRenderTarget target, Action a, Color? clearColor) => a();

        public override void DrawPrimitives(DrawPrimitiveTopology primitiveTopology, Texture texture, ReadOnlySpan<DrawVertexUV2DColor> vertices) { }
        public override void DrawPrimitives(DrawPrimitiveTopology primitiveTopology, Texture texture, ReadOnlySpan<ushort> indices, ReadOnlySpan<DrawVertexUV2DColor> vertices) { }
        public override void DrawCircle(Vector2 position, float radius, Color color, bool filled = true) { }
        public override void DrawLine(Vector2 from, Vector2 to, Color color) { }
        public override void DrawRect(Box2 rect, Color color, bool filled = true) { }
        public override void DrawRects(ReadOnlySpan<WorldRect> rects) { }
        public override void DrawRectsUnmodulated(ReadOnlySpan<WorldRect> rects) { }
        public override void DrawRect(in Box2Rotated rect, Color color, bool filled = true) { }
        public override void DrawTextureRectRegion(Texture texture, Box2 quad, Color? modulate = null, UIBox2? subRegion = null) { }
        public override void DrawTextureRectRegion(Texture texture, in Box2Rotated quad, Color? modulate = null, UIBox2? subRegion = null) { }
        public override void DrawTextureRects(Texture texture, ReadOnlySpan<WorldTextureRect> rects) { }
        public override void DrawTextureRectsUnmodulated(Texture texture, ReadOnlySpan<WorldTextureRect> rects) { }
        public override void RenderSpritePostShaders(Entity<SpriteComponent> sprite, IReadOnlyList<SpriteComponent.PostShaderEntry> postShaders,
            Angle eyeRotation, Angle worldRotation, Vector2 worldPosition, Direction? overrideDirection) { }
    }
}
