using OpenDreamClient.Resources.ResourceTypes;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws models (<see cref="View3DKind.Model"/>), a box at a time from the furthest to the nearest. A sprite with 3D textures
/// makes boxes of its own or goes on those of its atom, and any other is painted on the front of its atom's.
/// </summary>
/// <remarks>
/// The boxes of a model that holds others and of what it holds are in between each other, such as a shelf's and those of the
/// crates on it, so they wait until all of their sprites have come (<see cref="Flush"/>).
/// </remarks>
internal sealed class ModelDrawer(View3DCamera camera, ModelFaces faces) {
    /// <summary>
    /// A box of a model that holds others, or of what it holds
    /// </summary>
    /// <param name="Quad">The sprite it's a part of</param>
    /// <param name="Box">The box</param>
    /// <param name="Faces">What to put on it, or null for the sprite's 2D drawing on its front</param>
    private readonly record struct HeldBox(SpriteQuad.Saved Quad, Icon3DResource.Part Box, Icon3DResource.Part? Faces) {
        public RendererMetaData Sprite => Quad.Sprite;
    }

    /// <summary>
    /// The boxes of the sprite being drawn that are still to be drawn, and the faces to put on each
    /// </summary>
    private readonly List<(Icon3DResource.Part Box, Icon3DResource.Part Faces)> _boxes = new();

    private readonly List<HeldBox> _held = new();
    private readonly SpriteQuad _heldQuad = new();

    /// <summary>
    /// The atom the boxes in <see cref="_held"/> belong to
    /// </summary>
    private RendererMetaData? _holder;

    /// <summary>
    /// Forgets the boxes that are still to be drawn
    /// </summary>
    public void Clear() {
        _held.Clear();
        _holder = null;
    }

    public void Draw(SpriteQuad quad) {
        var model = quad.Sprite.View3D;
        for (var i = 0; i < 4; i++)
            quad.Corners[i].Y -= model.ModelRise;

        if (model.Atom is { View3D.HoldsOthers: true }) {
            Hold(quad);
            return;
        }

        var eye = EyeIn(model);
        if (model.SpriteParts is not { } parts) {
            foreach (var box in model.ModelParts!) {
                if (eye.Y < box.Footprint.Bottom)
                    faces.QueueOnFront(quad, box, model.ModelParts.Count == 1);
            }

            return;
        }

        _boxes.Clear();
        foreach (var part in parts) {
            if (!model.IsRails || Furniture.IsRail(part, model.ModelRest!.Value, eye, camera.IconSize))
                _boxes.Add((BoxFor(model, part), part));
        }

        // Each once it can't cover any that's left
        while (_boxes.Count > 0) {
            var next = 0;
            while (next < _boxes.Count && CoversOthers(next, eye))
                next++;
            if (next == _boxes.Count)
                next = 0;

            var (box, textures) = _boxes[next];
            _boxes.RemoveAt(next);
            faces.Queue(quad, box, textures, eye);
        }
    }

    /// <summary>
    /// Draws the boxes of a model and what it holds that are waiting, unless the next sprite to be drawn is another of them
    /// </summary>
    public void Flush(RendererMetaData? next = null) {
        if (_held.Count == 0 || (next is { View3D.Kind: View3DKind.Model } && next.View3D.Atom == _holder))
            return;

        _holder = null;
        while (_held.Count > 0) {
            var first = 0;
            while (first < _held.Count && HeldCoversOthers(first))
                first++;
            if (first == _held.Count)
                first = 0;

            var held = _held[first];
            _held.RemoveAt(first);
            _heldQuad.Restore(held.Quad);
            if (held.Faces != null)
                faces.Queue(_heldQuad, held.Box, held.Faces, EyeIn(held.Sprite.View3D));
            else
                faces.QueueOnFront(_heldQuad, held.Box, held.Sprite.View3D.ModelParts!.Count == 1);
        }
    }

    /// <summary>
    /// The box of its atom that one of a sprite's goes on, or makes
    /// </summary>
    private static Icon3DResource.Part BoxFor(View3DSprite model, Icon3DResource.Part part) {
        if (model.IsModelBase)
            return part;

        foreach (var box in model.ModelParts!) {
            if (box.Number == part.Number)
                return box;
        }

        return part;
    }

    /// <summary>
    /// The camera's position in a model's own coordinates: pixels right, back and up from its front-left corner, as seen
    /// from in front of it
    /// </summary>
    private Vector3 EyeIn(View3DSprite model) {
        return new Vector3(model.GroundToModel(camera.GroundPosition), camera.Position.Z - model.Lift) * camera.IconSize;
    }

    /// <summary>
    /// Whether a box in <see cref="_boxes"/> could cover some of another one there
    /// </summary>
    private bool CoversOthers(int index, Vector3 eye) {
        var box = _boxes[index].Box;

        foreach (var (other, _) in _boxes) {
            if (other != box && box.CanCover(other, eye))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Has a sprite of a model that holds others, or of what it holds, wait for the rest of them
    /// </summary>
    private void Hold(SpriteQuad quad) {
        var model = quad.Sprite.View3D;
        var saved = quad.Save();

        _holder = model.Atom;
        if (model.SpriteParts is { } parts) {
            foreach (var part in parts)
                _held.Add(new HeldBox(saved, BoxFor(model, part), part));
            return;
        }

        var eye = EyeIn(model);
        foreach (var box in model.ModelParts!) {
            if (eye.Y < box.Footprint.Bottom)
                _held.Add(new HeldBox(saved, box, null));
        }
    }

    /// <summary>
    /// Whether a box in <see cref="_held"/> could cover some of another one there. Of two that overlap, such as a mech and the
    /// seat in it, the later one does.
    /// </summary>
    private bool HeldCoversOthers(int index) {
        var held = _held[index];
        var model = held.Sprite.View3D;
        var (bottom, top) = HeightOf(held);
        var eye = EyeIn(model);
        eye.Z += model.Lift * camera.IconSize;

        for (var i = 0; i < _held.Count; i++) {
            var other = _held[i];
            if (other.Box == held.Box && other.Sprite.View3D.Lift.Equals(model.Lift))
                continue;

            var (otherBottom, otherTop) = HeightOf(other);
            if (!Icon3DResource.Part.CanCover(held.Box.Footprint, bottom, top, other.Box.Footprint, otherBottom, otherTop, eye))
                continue;
            if (index > i || !Icon3DResource.Part.CanCover(other.Box.Footprint, otherBottom, otherTop, held.Box.Footprint, bottom, top, eye))
                return true;
        }

        return false;
    }

    /// <summary>
    /// How high up a box is, in pixels from the ground. What's too high for its shelf still goes under the next one.
    /// </summary>
    private (float Bottom, float Top) HeightOf(HeldBox held) {
        var model = held.Sprite.View3D;
        var lift = model.Lift * camera.IconSize;

        return (Math.Min(held.Box.Bottom + lift, model.ModelCeiling), Math.Min(held.Box.Top + lift, model.ModelCeiling));
    }
}
