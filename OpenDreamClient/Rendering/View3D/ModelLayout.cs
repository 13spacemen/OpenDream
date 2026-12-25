using OpenDreamClient.Resources.ResourceTypes;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Works out where the boxes of a model go, which way it faces, and what stands in or on it. <see cref="ModelDrawer"/> draws
/// them.
/// </summary>
internal sealed class ModelLayout(IView3DOverlay overlay, ClientView3DRulesManager rules, View3DTiles tiles, ModelIcons icons) {
    private readonly ModelFacings _facings = new(tiles);

    /// <summary>
    /// Starts another frame
    /// </summary>
    public void Begin() {
        _facings.Begin();
    }

    /// <summary>
    /// Forgets the last frame too
    /// </summary>
    public void Clear() {
        _facings.Clear();
    }

    /// <summary>
    /// Works out where a model's boxes go, and how its sprites go on them
    /// </summary>
    /// <param name="firstSprite">The index of the model's first sprite. They run to the end of the list.</param>
    /// <param name="atom">The model's own sprite</param>
    /// <param name="model">Its boxes</param>
    public void SetUp(int firstSprite, RendererMetaData atom, List<Icon3DResource.Part> model) {
        var sprites = overlay.Sprites;
        model = icons.TakeFlick(atom, model);

        var footprint = model[0].Footprint;
        for (var i = 1; i < model.Count; i++)
            footprint = footprint.Union(model[i].Footprint);

        var tile = atom.View3D.AtomTile;
        var icon = atom.MainIcon!;
        var dmi = icon.DMI!;
        var icon3D = icons.Find(dmi);
        var facing = FindFacing(atom, icon3D?.IsFixed(icon.IconState) == true);
        var width = dmi.IconSize.X / (float)overlay.IconSize;
        var depth = Math.Min(width, dmi.IconSize.Y / (float)overlay.IconSize);

        if (icon3D?.GetRest(icon.IconState) is { } rest) {
            atom.View3D.ModelRest = rest;
            tiles.Beds[tile] = atom;
        }

        for (var i = firstSprite; i < sprites.Count; i++) {
            var sprite = sprites[i];
            var isBase = sprite == atom;

            sprite.View3D.ModelParts = model;
            sprite.View3D.IsModelBase = isBase;
            sprite.View3D.SpriteParts = isBase ? model : icons.FindParts(sprite);
            sprite.View3D.ModelOrigin = atom.Position;
            sprite.View3D.ModelPivot = new Vector2(width / 2, depth / 2);
            sprite.View3D.ModelFacing = facing;
            sprite.View3D.Ground = sprite.View3D.ModelToGround(footprint.Center / overlay.IconSize);

            // Its 2D sprites are seen from in front, whichever way the box faces
            sprite.View3D.Heading = facing;
        }

        SetUpHeld(firstSprite, atom);
    }

    /// <param name="atom">The model's own sprite</param>
    /// <param name="isFixed">Its 3D textures say not to turn it</param>
    private int FindFacing(RendererMetaData atom, bool isFixed) {
        var icon = atom.MainIcon!;
        if (rules.Current.Curtains.Match(atom))
            return tiles.CurtainRunsNorthSouth(atom.View3D.AtomTile) ? 1 : 0;
        if (atom.View3D.Box is View3DBox.Door or View3DBox.Doorway) // Turned once what's around it is known, by SpritePlacer
            return 0;

        // An icon state drawn in one direction doesn't say which way it faces
        if (icon.DMI!.Description.GetStateOrDefault(icon.IconState)?.Directions.Count > 1)
            return View3DTurn.FacingOf(icon.Direction);

        return isFixed ? 0 : _facings.Find(atom.ClickUid, atom.View3D.AtomTile);
    }

    /// <summary>
    /// Gives what a model holds its own boxes, and stands it where it's drawn in 2D. That's what's in its vis_contents and
    /// has 3D textures of its own, such as the crates on a crate shelf.
    /// </summary>
    private void SetUpHeld(int firstSprite, RendererMetaData atom) {
        var sprites = overlay.Sprites;

        for (var i = firstSprite; i < sprites.Count; i++) {
            var held = sprites[i];

            // Its overlays have the same entity, and some come before it
            if (!held.IsVisContent || overlay.FindIcon(held.Uid) is not { } icon || icon != held.MainIcon ||
                icons.FindParts(held) is not { } boxes)
                continue;

            boxes = icons.TakeFlick(held, boxes);
            atom.View3D.HoldsOthers = true;
            held.View3D.IsModelBase = true;
            held.View3D.SpriteParts = boxes;

            var rise = held.Position.Y - atom.Position.Y;
            var (lift, ceiling) = FindShelf(atom, rise);
            for (var j = firstSprite; j < sprites.Count; j++) {
                var sprite = sprites[j];
                if (sprite.Uid != held.Uid)
                    continue;

                sprite.View3D.ModelParts = boxes;
                sprite.View3D.ModelRise = rise;
                sprite.View3D.ModelCeiling = ceiling;
                sprite.View3D.Lift = lift;
            }
        }
    }

    /// <summary>
    /// How high up something held stands, and the shelf above it: as far up as its pixel offset moves it, or on the shelf at
    /// that height
    /// </summary>
    /// <param name="holder">The model's own sprite</param>
    /// <param name="rise">How far up it's drawn in 2D, in tiles</param>
    private (float Lift, float Ceiling) FindShelf(RendererMetaData holder, float rise) {
        if (holder.View3D.ModelRest is not { } rest)
            return (rise, float.MaxValue);

        var level = Math.Clamp((int)(rise * rest.Levels.Length), 0, rest.Levels.Length - 1);

        return (rest.Levels[level] / overlay.IconSize, level + 1 < rest.Levels.Length ? rest.Levels[level + 1] - 1 : float.MaxValue);
    }
}
