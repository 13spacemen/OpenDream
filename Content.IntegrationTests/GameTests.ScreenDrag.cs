using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Input;
using OpenDreamClient.Rendering;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Dream;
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
    private const int ScreenDragViewTiles = 11; // DummyDreamInterfaceManager's, and world.view's default

    private DreamObjectMovable _screenDragItem;
    private DreamObjectMob _screenDragMob;

    /// <summary>
    /// A drag that starts on an unseen screen object over the whole view, which hides itself from the mouse when pressed,
    /// goes from the turf that was pressed to the turf where the mouse is let go of. However fast it's done: the client hears
    /// of what MouseDown() and MouseDrag() change some ticks later. See Tests/screen_drag.dm.
    /// </summary>
    [Test, Combinatorial]
    public async Task DragsFromTurfToTurfOverScreenObject([Values(0, 1, 2, 3, 4, 10)] int ticksPressed, [Values(0, 1, 2, 3, 4, 10)] int ticksDragged) {
        await StartScreenDrag();
        try {
            await ScreenDragMouse(MouseAction.Press, 4, 3);
            await RunTicksSync(_client, _server, ticksPressed);
            await ScreenDragMouse(MouseAction.Drag, 5, 4);
            await RunTicksSync(_client, _server, ticksDragged);
            await ScreenDragMouse(MouseAction.Release, 5, 4);
            await RunTicksSync(_client, _server, 10);

            await AssertScreenDrag("down drop ", (4, 3), (5, 4));
        } finally {
            await EndScreenDrag();
        }
    }

    /// <summary>
    /// MouseDrag() is called for each turf the mouse gets over while the button is held, as floor tiles and rods need
    /// </summary>
    [Test]
    public async Task DragsAcrossTurfsUnderScreenObject() {
        await StartScreenDrag();
        try {
            await ScreenDragMouse(MouseAction.Press, 3, 3);
            await RunTicksSync(_client, _server, 10);
            await ScreenDragMouse(MouseAction.Drag, 4, 3); // Hides the object that waits for a single click
            await RunTicksSync(_client, _server, 10);

            foreach (var x in new[] { 5, 4, 1 }) {
                await ScreenDragMouse(MouseAction.Drag, x, 3);
                await RunTicksSync(_client, _server, 10);
                await _server.WaitAssertion(() => Assert.That(GetTurfVariable("dragged_over"), Is.EqualTo((x, 3))));
            }

            await ScreenDragMouse(MouseAction.Release, 1, 3);
            await RunTicksSync(_client, _server, 10);
            await AssertScreenDrag("down drop ", (3, 3), (1, 3));
        } finally {
            await EndScreenDrag();
        }
    }

    /// <summary>
    /// Over something on the map, the location is the turf it's on. Also if the client hasn't heard yet that nothing is in front of it.
    /// </summary>
    [Test]
    public async Task DropsOnMapObjectUnderScreenObject([Values(0, 10)] int ticks) {
        await StartScreenDrag();
        try {
            DreamObjectMovable crate = null;
            await _server.WaitAssertion(() => {
                Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((5, 4), 1, out var turf));
                crate = CreateMovable("/obj/screen_drag_crate", turf);
            });
            await RunTicksSync(_client, _server, 10);

            await ScreenDragMouse(MouseAction.Press, 4, 3);
            await RunTicksSync(_client, _server, ticks);
            await ScreenDragMouse(MouseAction.Drag, 5, 4);
            await RunTicksSync(_client, _server, ticks);
            await ScreenDragMouse(MouseAction.Release, 5, 4);
            await RunTicksSync(_client, _server, 10);

            await AssertScreenDrag("down drop ", (4, 3), (5, 4));
            await _server.WaitAssertion(() => {
                using var droppedOn = _screenDragItem.GetVariable("dropped_on");
                Assert.That(droppedOn, Is.EqualTo(new DreamValue(crate)));
                crate.Delete();
            });
        } finally {
            await EndScreenDrag();
        }
    }

    [Test]
    public async Task ClickOnScreenObjectIsNoDrag() {
        await StartScreenDrag();
        try {
            await ScreenDragMouse(MouseAction.Press, 4, 3);
            await RunTicksSync(_client, _server, 10);
            await ScreenDragMouse(MouseAction.Release, 4, 3);
            await RunTicksSync(_client, _server, 10);

            await AssertScreenDrag("down click ", (4, 3), null);
        } finally {
            await EndScreenDrag();
        }
    }

    private async Task StartScreenDrag() {
        await _server.WaitAssertion(() => {
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);

            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((3, 3), 1, out var turf));
            _screenDragMob = (DreamObjectMob)CreateMovable("/mob/test", turf);
            _screenDragItem = CreateMovable("/obj/screen_drag_item", _screenDragMob);
            connection.Mob = _screenDragMob;
            connection.Eye = _screenDragMob;
            _screenDragItem.SpawnProc("show_turfs").Dispose();
            _screenDragItem.SpawnProc("start", _screenDragMob, new DreamValue(_screenDragMob)).Dispose();
        });
        await RunTicksSync(_client, _server, 15);

        // It's over all of the view, to the corners
        await _client.WaitAssertion(() => {
            foreach (var corner in new[] { new Vector2(0, 0), new(ScreenDragViewTiles * 32 - 1, ScreenDragViewTiles * 32 - 1) }) {
                var under = GetMouseSystem().GetAtomUnderMouse(DrawScreenDragView(corner));
                Assert.That(under?.IsScreen, Is.True, $"At {corner}");
            }
        });
    }

    private async Task EndScreenDrag() {
        await _server.WaitPost(() => {
            _screenDragItem.SpawnProc("reset_turfs").Dispose();
            _screenDragItem.Delete();
        });
        await RunTicksSync(_client, _server, 5);
    }

    private async Task AssertScreenDrag(string events, (int, int) pressed, (int, int)? dropped) {
        await _server.WaitAssertion(() => {
            using var happened = _screenDragItem.GetVariable("events");
            using var active = _screenDragItem.GetVariable("active");

            Assert.Multiple(() => {
                Assert.That(happened.MustGetValueAsString(), Is.EqualTo(events));
                Assert.That(GetTurfVariable("pressed"), Is.EqualTo(pressed));
                Assert.That(GetTurfVariable("dropped"), Is.EqualTo(dropped));
                Assert.That(active.IsNull, "The screen object is still there");
            });
        });
        await _client.WaitAssertion(() => {
            var under = GetMouseSystem().GetAtomUnderMouse(DrawScreenDragView(ToView(4, 3)));
            Assert.That(under?.Atom, Is.EqualTo(new ClientObjectReference(new Vector2i(4, 3), 1)), "The map can't be clicked");
        });
    }

    private (int, int)? GetTurfVariable(string name) {
        using var value = _screenDragItem.GetVariable(name);

        return value.TryGetValueAsDreamObject<DreamObjectTurf>(out var turf) ? (turf.X, turf.Y) : null;
    }

    private MouseInputSystem GetMouseSystem() => _client.ResolveDependency<IEntityManager>().System<MouseInputSystem>();

    private enum MouseAction { Press, Drag, Release }

    /// <summary>
    /// Does something with the mouse over the middle of a turf, as it was last drawn
    /// </summary>
    private async Task ScreenDragMouse(MouseAction action, int x, int y) {
        await _client.WaitAssertion(() => {
            var system = GetMouseSystem();
            var mouse = DrawScreenDragView(ToView(x, y));
            var under = system.GetAtomUnderMouse(mouse);

            switch (action) {
                case MouseAction.Press:
                    Assert.That(under, Is.Not.Null);
                    system.Press(mouse, under!.Value, mouse.ControlId!, false, false);
                    break;
                case MouseAction.Drag:
                    system.Drag(mouse, under);
                    break;
                case MouseAction.Release:
                    system.Release(mouse, under, false, false);
                    break;
            }
        });
    }

    /// <summary>The middle of a turf in the view, in pixels down from its top-left. The eye is at 3,3.</summary>
    private static Vector2 ToView(int x, int y) {
        return new Vector2(x - 3 + ScreenDragViewTiles / 2f, 3 - y + ScreenDragViewTiles / 2f) * 32;
    }

    /// <summary>
    /// Draws a frame, which a headless client doesn't do by itself, and puts the mouse somewhere on it
    /// </summary>
    private MouseInputSystem.MousePosition DrawScreenDragView(Vector2 mouse) {
        var entityManager = _client.ResolveDependency<IEntityManager>();
        var eye = _client.ResolveDependency<IPlayerManager>().LocalEntity!.Value;
        var position = entityManager.System<TransformSystem>().GetMapCoordinates(eye);
        var view = Box2.CenteredAround(position.Position, new Vector2(ScreenDragViewTiles));
        var size = new Vector2i(ScreenDragViewTiles, ScreenDragViewTiles) * 32;

        using var viewport = _client.ResolveDependency<IClyde>().CreateViewport(size, null, null);
        viewport.RenderScale = Vector2.One;
        var args = MakeDrawArgs(OverlaySpace.WorldSpaceBelowWorld, null, viewport, new HeadlessRenderHandle(),
            new UIBox2i(Vector2i.Zero, size), EntityUid.Invalid, position.MapId, view, new Box2Rotated(view));
        DrawOverlay(_client.ResolveDependency<IOverlayManager>().GetOverlay<DreamViewOverlay>(), args);

        return new(new ScreenCoordinates(mouse, WindowId.Main), mouse, size,
            new MapCoordinates(view.Left + mouse.X / 32, view.Top - mouse.Y / 32, position.MapId), "map");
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
