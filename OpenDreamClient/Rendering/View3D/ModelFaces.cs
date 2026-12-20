using OpenDreamClient.Resources.ResourceTypes;
using Robust.Client.Graphics;
using Robust.Shared.Timing;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws the faces of a model's boxes
/// </summary>
/// <remarks>
/// A model's own coordinates are pixels to the right (X), back (Y) and up (Z) from its front-left corner, as seen from in
/// front of it. Each texture is as seen from straight in front of its face, upright, at one pixel per pixel of the map's
/// icons.
/// </remarks>
internal sealed class ModelFaces(QuadBatch batch, View3DCamera camera, IGameTiming timing) {
    /// <summary>
    /// A texture to put on a face
    /// </summary>
    private readonly record struct Image(Texture Source, Box2 UV, Vector2 Size) {
        public Image(Texture texture) : this(SourceTexture.Find(texture, out var uv), uv, texture.Size) { }

        /// <summary>
        /// The texture coordinates of a point of the image, in pixels from its top-left
        /// </summary>
        public Vector2 UVAt(Vector2 pixel) {
            return new Vector2(UV.Left + UV.Width * pixel.X / Size.X, UV.Top - UV.Height * pixel.Y / Size.Y);
        }
    }

    /// <summary>
    /// The left or right edge of a side of a box, as someone in front of that side sees it
    /// </summary>
    /// <param name="X">Where it is, in the model's own coordinates</param>
    /// <param name="Y"><inheritdoc cref="X"/></param>
    /// <param name="Column">The column of the side's texture that's there, in pixels from its left</param>
    private readonly record struct Edge(float X, float Y, float Column);

    // A face's corners, in the model's own coordinates, and the pixels of its texture there
    private readonly Vector3[] _corners = new Vector3[4];
    private readonly Vector2[] _pixels = new Vector2[4];

    /// <summary>
    /// Queues the faces of one of a model's boxes that the camera sees
    /// </summary>
    /// <param name="quad">The model's sprite</param>
    /// <param name="box">The box</param>
    /// <param name="textures">What to put on it: the box itself, or an overlay's 3D textures</param>
    /// <param name="eye">The camera's position, in the model's own coordinates</param>
    public void Queue(SpriteQuad quad, Icon3DResource.Part box, Icon3DResource.Part textures, Vector3 eye) {
        float x0 = box.Footprint.Left, x1 = box.Footprint.Right, y0 = box.Footprint.Bottom, y1 = box.Footprint.Top;
        var isOwn = box == textures;
        var flick = quad.Sprite.View3D.IsModelBase ? quad.Sprite.Flick : null;
        var time = timing.CurTime - (flick?.StartTime ?? TimeSpan.Zero);

        var front = textures[Icon3DFace.Front];
        Image? frontImage = front != null ? ImageOf(front) : null;

        // What fills the sides without a texture. Those of a box an overlay is painted on show the box.
        Image? fill = null;
        if (isOwn)
            fill = frontImage ?? (textures.Number == 1 ? new Image(quad.Source, quad.UV, quad.Size) : null);

        if (eye.Y < y0) { // Front
            if (front != null)
                QueueSide(front, new Edge(x0, y0, x0), new Edge(x1, y0, x1));
            else if (quad.Sprite.View3D.IsModelBase && textures.Number == 1)
                QueueOnFront(quad, box, true);
        }

        var side = textures[Icon3DFace.Side];
        if (eye.X > x1) { // Right
            if ((textures[Icon3DFace.Right] ?? side) is { } right)
                QueueSide(right, new Edge(x1, y0, y0), new Edge(x1, y1, y1));
            else
                QueueFill(new Edge(x1, y0, x1 - 0.5f), new Edge(x1, y1, x1 - 0.5f));
        }

        if (eye.X < x0) { // Left
            if (textures[Icon3DFace.Left] is { } left)
                QueueSide(left, new Edge(x0, y1, WidthOf(left) - y1), new Edge(x0, y0, WidthOf(left) - y0));
            else if (side != null) // The right side, mirrored
                QueueSide(side, new Edge(x0, y1, y1), new Edge(x0, y0, y0));
            else
                QueueFill(new Edge(x0, y1, x0 + 0.5f), new Edge(x0, y0, x0 + 0.5f));
        }

        if (eye.Y > y1) { // Back
            if (textures[Icon3DFace.Back] is { } back)
                QueueSide(back, new Edge(x1, y1, WidthOf(back) - x1), new Edge(x0, y1, WidthOf(back) - x0));
            else if (isOwn && side != null) // The right side, as wide as the back
                QueueSide(side, new Edge(x1, y1, y0), new Edge(x0, y1, y1));
            else
                QueueFill(new Edge(x1, y1, x0 + 0.5f), new Edge(x0, y1, x0 + 0.5f));
        }

        if (eye.Z > box.Top) // Top
            QueueTop();

        return;

        Image ImageOf(Icon3DResource.Face face) => new(face.GetFrame(time, loop: flick == null));

        float WidthOf(Icon3DResource.Face face) => face.Frames[0].Size.X;

        void QueueSide(Icon3DResource.Face face, Edge left, Edge right) {
            var image = ImageOf(face);

            SetSide(box, image, left, right);
            if (isOwn || !IsHiddenByOthers(quad.Sprite.View3D, box, face, eye))
                QueueFace(quad, image);
        }

        // With one column of the front, carried across
        void QueueFill(Edge left, Edge right) {
            if (fill is not { } image)
                return;

            SetSide(box, image, left, right);
            QueueFace(quad, image);
        }

        void QueueTop() {
            var top = textures[Icon3DFace.Top];
            if ((top != null ? ImageOf(top) : fill) is not { } image)
                return;

            // Without a texture, it's the front's top row, carried back
            var row = Math.Clamp(image.Size.Y - box.Top + 0.5f, 0.5f, image.Size.Y - 0.5f);
            float near = top != null ? image.Size.Y - y0 : row, far = top != null ? image.Size.Y - y1 : row;

            SetCorner(0, new Vector3(x0, y0, box.Top), new Vector2(x0, near));
            SetCorner(1, new Vector3(x1, y0, box.Top), new Vector2(x1, near));
            SetCorner(2, new Vector3(x1, y1, box.Top), new Vector2(x1, far));
            SetCorner(3, new Vector3(x0, y1, box.Top), new Vector2(x0, far));
            if (isOwn || !IsHiddenByOthers(quad.Sprite.View3D, box, top!, eye))
                QueueFace(quad, image);
        }
    }

    /// <summary>
    /// Paints a 2D sprite on the front of one of a model's boxes, where it would be drawn in 2D
    /// </summary>
    /// <param name="quad">The sprite</param>
    /// <param name="box">The box</param>
    /// <param name="whole">Paint all of it, even past the edges of the front</param>
    public void QueueOnFront(SpriteQuad quad, Icon3DResource.Part box, bool whole) {
        var model = quad.Sprite.View3D;
        var front = box.Footprint.Bottom / camera.IconSize;
        var corner = quad.Corners[0] - model.ModelOrigin;
        var across = quad.Corners[1] - quad.Corners[0];
        var up = quad.Corners[3] - quad.Corners[0];

        if (whole || (across.X != 0 && across.Y != 0)) { // Turned sprites aren't cut, they go on the first box
            if (!whole && box != model.ModelParts![0])
                return;

            for (var i = 0; i < 4; i++)
                batch.World[i] = OnFront(quad.Corners[i] - model.ModelOrigin);

            batch.QueueWhole(quad);
            return;
        }

        if (across == Vector2.Zero || up == Vector2.Zero)
            return;

        var opposite = corner + across + up;
        var low = Vector2.Min(corner, opposite);
        var high = Vector2.Max(corner, opposite);
        foreach (var seen in box.FrontSeen) {
            var left = Math.Max(low.X, seen.Left / camera.IconSize);
            var right = Math.Min(high.X, seen.Right / camera.IconSize);
            var bottom = Math.Max(low.Y, seen.Bottom / camera.IconSize);
            var top = Math.Min(high.Y, seen.Top / camera.IconSize);
            if (left >= right || bottom >= top)
                continue;

            for (var i = 0; i < 4; i++) {
                var point = new Vector2(i is 0 or 3 ? left : right, i is 0 or 1 ? bottom : top);
                var into = point - corner;

                batch.SetCorner(i, OnFront(point), quad.CornerUVs[0] +
                    (quad.CornerUVs[1] - quad.CornerUVs[0]) * (Vector2.Dot(into, across) / across.LengthSquared()) +
                    (quad.CornerUVs[3] - quad.CornerUVs[0]) * (Vector2.Dot(into, up) / up.LengthSquared()));
            }

            batch.Queue(quad);
        }

        return;

        // A point of the model's 2D drawing, in tiles from its bottom-left corner
        Vector3 OnFront(Vector2 point) => new(model.ModelToGround(point with { Y = front }), point.Y + model.Lift);
    }

    private void SetSide(Icon3DResource.Part box, Image image, Edge left, Edge right) {
        float bottom = image.Size.Y - box.Bottom, top = image.Size.Y - box.Top;

        SetCorner(0, new Vector3(left.X, left.Y, box.Bottom), new Vector2(left.Column, bottom));
        SetCorner(1, new Vector3(right.X, right.Y, box.Bottom), new Vector2(right.Column, bottom));
        SetCorner(2, new Vector3(right.X, right.Y, box.Top), new Vector2(right.Column, top));
        SetCorner(3, new Vector3(left.X, left.Y, box.Top), new Vector2(left.Column, top));
    }

    private void SetCorner(int corner, Vector3 position, Vector2 pixel) {
        _corners[corner] = position;
        _pixels[corner] = pixel;
    }

    /// <summary>
    /// Queues the face in <see cref="_corners"/>
    /// </summary>
    private void QueueFace(SpriteQuad quad, Image image) {
        var model = quad.Sprite.View3D;

        for (var i = 0; i < 4; i++) {
            var corner = _corners[i];
            var ground = model.ModelToGround(new Vector2(corner.X, corner.Y) / camera.IconSize);

            batch.SetCorner(i, new Vector3(ground, corner.Z / camera.IconSize + model.Lift), image.UVAt(_pixels[i]));
        }

        batch.Queue(image.Source, quad.Shader, quad.Color);
    }

    /// <summary>
    /// Whether the face in <see cref="_corners"/>, painted on one of its atom's boxes by an overlay, is mostly behind the
    /// others. Overlays are drawn after all of the boxes, or on another plane like the glow of screens.
    /// </summary>
    private bool IsHiddenByOthers(View3DSprite model, Icon3DResource.Part box, Icon3DResource.Face face, Vector3 eye) {
        if (model.ModelParts!.Count == 1 || face.Opaque is not { } opaque)
            return false;

        var hidden = 0;
        for (var i = 0; i < 5; i++) { // Its middle, and halfway from there to each corner
            var pixel = new Vector2(
                MathHelper.Lerp(opaque.Left, opaque.Right, i == 0 ? 0.5f : i % 2 == 0 ? 0.25f : 0.75f),
                MathHelper.Lerp(opaque.Top, opaque.Bottom, i == 0 ? 0.5f : i < 3 ? 0.25f : 0.75f));
            var across = (pixel.X - _pixels[0].X) / (_pixels[1].X - _pixels[0].X);
            var up = (pixel.Y - _pixels[0].Y) / (_pixels[3].Y - _pixels[0].Y);
            var point = _corners[0] + (_corners[1] - _corners[0]) * across + (_corners[3] - _corners[0]) * up;

            foreach (var other in model.ModelParts) {
                if (other != box && other.IsBetween(eye, point)) {
                    hidden++;
                    break;
                }
            }
        }

        return hidden >= 3;
    }
}
