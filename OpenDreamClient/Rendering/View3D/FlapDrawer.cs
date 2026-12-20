using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws the flaps of counters (<see cref="View3DBox.Flap"/>)
/// </summary>
internal sealed class FlapDrawer(QuadBatch batch, View3DCamera camera, ClientView3DRulesManager rules) {
    /// <summary>
    /// How thick a flap is, and how high it stands when it's open, in tiles
    /// </summary>
    private const float Thickness = 0.1f, Length = 0.7f;

    /// <summary>
    /// A frame of the flap's icon, and the pixels that are drawn in it
    /// </summary>
    private readonly record struct Frame(Texture Source, Box2 UV, Vector2i Size, UIBox2i Drawn) {
        /// <summary>The texture coordinates of a point in pixels from the frame's top-left</summary>
        public Vector2 UVAt(float column, float row) {
            return new Vector2(UV.Left + UV.Width * column / Size.X, UV.Top - UV.Height * row / Size.Y);
        }
    }

    /// <summary>
    /// Draws a board as high as the counter, with the edges of its sprite carried down its sides. An open one stands up where
    /// its sprite shows its edge.
    /// </summary>
    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        if (sprite != sprite.View3D.Atom || sprite.MainIcon is not { DMI: { } dmi, IconState: { } iconState } icon ||
            FindFrame(dmi, iconState, icon.Direction) is not { } frame)
            return;

        var open = AtomShapes.IsOpen(sprite);
        var footprint = sprite.View3D.Footprint.Translated(sprite.View3D.AtomBase);
        var drawn = frame.Drawn;
        var top = open ? rules.Current.TableHeight + Length : rules.Current.TableHeight;
        var bottom = open ? rules.Current.TableHeight - Thickness : top - Thickness;

        // Standing up, its wide sides show what's its top when it's closed
        var closed = open ? FindFrame(dmi, iconState.Replace("open", "closed"), icon.Direction) : null;
        var isUpright = (icon.Direction & (AtomDirection.East | AtomDirection.West)) != 0; // It was lifted about the side it stands on
        var wideAlongX = footprint.Width > footprint.Height;

        if (camera.Position.Y > footprint.Top) { // The far sides are hidden, so the order doesn't matter
            QueueSide(footprint.TopRight, footprint.TopLeft, wideAlongX, frame.UVAt(drawn.Right, drawn.Top + 0.5f),
                frame.UVAt(drawn.Left, drawn.Top + 0.5f));
        }

        if (camera.Position.Y < footprint.Bottom) {
            QueueSide(footprint.BottomLeft, footprint.BottomRight, wideAlongX, frame.UVAt(drawn.Left, drawn.Bottom - 0.5f),
                frame.UVAt(drawn.Right, drawn.Bottom - 0.5f));
        }

        if (camera.Position.X < footprint.Left) {
            QueueSide(footprint.TopLeft, footprint.BottomLeft, !wideAlongX, frame.UVAt(drawn.Left + 0.5f, drawn.Top),
                frame.UVAt(drawn.Left + 0.5f, drawn.Bottom));
        }

        if (camera.Position.X > footprint.Right) {
            QueueSide(footprint.BottomRight, footprint.TopRight, !wideAlongX, frame.UVAt(drawn.Right - 0.5f, drawn.Bottom),
                frame.UVAt(drawn.Right - 0.5f, drawn.Top));
        }

        if (camera.Position.Z <= top)
            return;

        batch.SetCorner(0, new Vector3(footprint.BottomLeft, top), frame.UVAt(drawn.Left, drawn.Bottom));
        batch.SetCorner(1, new Vector3(footprint.BottomRight, top), frame.UVAt(drawn.Right, drawn.Bottom));
        batch.SetCorner(2, new Vector3(footprint.TopRight, top), frame.UVAt(drawn.Right, drawn.Top));
        batch.SetCorner(3, new Vector3(footprint.TopLeft, top), frame.UVAt(drawn.Left, drawn.Top));
        batch.Queue(frame.Source, quad.Shader, quad.Color);
        return;

        void QueueSide(Vector2 from, Vector2 to, bool isWide, Vector2 fromUV, Vector2 toUV) {
            batch.SetCorner(0, new Vector3(from, bottom), fromUV);
            batch.SetCorner(1, new Vector3(to, bottom), toUV);
            batch.SetCorner(2, new Vector3(to, top), toUV);
            batch.SetCorner(3, new Vector3(from, top), fromUV);
            if (isWide && closed is { } wide) {
                batch.UV[0] = wide.UVAt(wide.Drawn.Left, wide.Drawn.Bottom);
                batch.UV[isUpright ? 1 : 3] = wide.UVAt(wide.Drawn.Right, wide.Drawn.Bottom);
                batch.UV[2] = wide.UVAt(wide.Drawn.Right, wide.Drawn.Top);
                batch.UV[isUpright ? 3 : 1] = wide.UVAt(wide.Drawn.Left, wide.Drawn.Top);
            }

            batch.Queue(frame.Source, quad.Shader, quad.Color);
        }
    }

    private static Frame? FindFrame(DMIResource dmi, string iconState, AtomDirection direction) {
        if (!dmi.HasState(iconState) || dmi.GetState(iconState)?.GetFrames(direction) is not { Length: > 0 } frames ||
            dmi.GetFilledPixels(iconState, direction, new UIBox2i(Vector2i.Zero, dmi.IconSize)) is not { } drawn)
            return null;

        return new Frame(SourceTexture.Find(frames[0], out var uv), uv, dmi.IconSize, drawn);
    }
}
