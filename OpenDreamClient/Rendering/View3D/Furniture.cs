using OpenDreamClient.Resources.ResourceTypes;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Puts what's on a table or a bed on top of it
/// </summary>
internal sealed class Furniture(IView3DOverlay overlay, View3DCamera camera, ClientView3DRulesManager rules, View3DTiles tiles) {
    /// <summary>
    /// The beds with someone lying on them
    /// </summary>
    private readonly HashSet<RendererMetaData> _usedBeds = new();

    /// <summary>
    /// Forgets the last frame's beds
    /// </summary>
    public void Clear() {
        _usedBeds.Clear();
    }

    /// <summary>
    /// Lays someone lying down on top of the bed or table on their tile, along the way the bed is turned
    /// </summary>
    public void LieOnBed(RendererMetaData sprite) {
        if (sprite.View3D.Atom is not { } atom || !AtomShapes.IsOnItsSide(atom.TransformToApply) ||
            FindTopUnder(atom, out var height) is not { } bed)
            return;

        var offset = (atom.MainIcon?.Appearance?.TotalPixelOffset ?? Vector2i.Zero) / (float)camera.IconSize;

        sprite.View3D.Kind = View3DKind.Lying;
        sprite.View3D.Seen = bed.View3D.Seen;
        sprite.View3D.Lift = height;
        sprite.View3D.LyingShift = -offset;
        sprite.View3D.ModelOrigin = atom.Position - offset;
        sprite.View3D.ModelPivot = new Vector2(0.5f);
        sprite.View3D.ModelFacing = bed.View3D.ModelFacing;
        PutOnBed(sprite, bed);
        if (bed.View3D.ModelRest != null)
            _usedBeds.Add(bed);
    }

    /// <summary>
    /// Stands a card or model on top of the table or bed on its tile, if it's drawn above that in 2D, and draws it
    /// after that
    /// </summary>
    public void StandOnTable(RendererMetaData sprite) {
        if (sprite.View3D.Atom is not { } atom || FindTopUnder(atom, out var height) is not { } table)
            return;

        sprite.View3D.Lift = height;

        // A bedsheet goes along the bed, over who's in it
        if (sprite.View3D.Kind == View3DKind.Model && table.View3D.ModelRest != null) {
            sprite.View3D.ModelFacing = table.View3D.ModelFacing;
            sprite.View3D.Heading = table.View3D.ModelFacing;
            PutOnBed(sprite, table);
            return;
        }

        // A card's lowest filled pixel is on the table, instead of the bottom edge of its icon
        if (sprite.View3D.Kind == View3DKind.Upright && atom.MainIcon is { DMI: { } dmi } icon && dmi.GetFilledPixels(icon.IconState,
                View3DTurn.TurnDirection(icon.Direction, -camera.Quarter), new UIBox2i(Vector2i.Zero, dmi.IconSize)) is { } filled)
            sprite.View3D.Anchor2D.Y += (dmi.IconSize.Y - filled.Bottom) / (float)camera.IconSize;

        // The table is drawn by how far away its middle is. What stands on its far half still goes after it, far to near.
        // So does what's right on its middle, where rounding could put it either way.
        var behind = sprite.View3D.Depth - camera.DepthOf(table.View3D.Ground);
        if (behind > -0.01f)
            sprite.View3D.Depth -= behind + 0.01f * (1 - Math.Clamp(behind, 0f, 0.9f));
    }

    /// <summary>
    /// Draws the boxes of each bed that are in front of who's lying on it again, over them
    /// </summary>
    public void AddRails() {
        foreach (var bed in _usedBeds)
            AddRails(bed);
    }

    private void AddRails(RendererMetaData bed) {
        var rails = overlay.RentRendererMetaData();

        rails.MainIcon = bed.MainIcon;
        rails.Flick = bed.Flick;
        rails.Position = bed.Position;
        rails.Plane = bed.Plane;
        rails.Layer = bed.Layer;
        rails.Uid = bed.Uid;
        rails.RootUid = bed.RootUid;
        rails.ClickUid = bed.ClickUid;
        rails.TieBreaker = bed.TieBreaker;
        rails.AttachedTo = bed.AttachedTo;
        rails.AttachedDepth = bed.AttachedDepth;
        rails.AttachedAs = bed.AttachedAs;
        rails.FloatLayer = bed.FloatLayer;
        rails.ColorToApply = bed.ColorToApply;
        rails.ColorMatrixToApply = bed.ColorMatrixToApply;
        rails.AlphaToApply = bed.AlphaToApply;
        rails.TransformToApply = bed.TransformToApply;
        rails.AppearanceFlags = bed.AppearanceFlags;
        rails.BlendMode = bed.BlendMode;
        rails.MouseOpacity = bed.MouseOpacity;
        rails.ShadowMasked = bed.ShadowMasked;
        rails.View3D.Kind = View3DKind.Model;
        rails.View3D.AtomBase = bed.View3D.AtomBase;
        rails.View3D.AtomTile = bed.View3D.AtomTile;
        rails.View3D.Atom = bed;
        rails.View3D.Anchor2D = bed.View3D.Anchor2D;
        rails.View3D.Ground = bed.View3D.Ground;
        rails.View3D.Lift = bed.View3D.Lift;
        rails.View3D.Seen = bed.View3D.Seen;
        rails.View3D.Heading = bed.View3D.Heading;
        rails.View3D.ModelParts = bed.View3D.ModelParts;
        rails.View3D.SpriteParts = bed.View3D.SpriteParts;
        rails.View3D.IsModelBase = true;
        rails.View3D.ModelOrigin = bed.View3D.ModelOrigin;
        rails.View3D.ModelPivot = bed.View3D.ModelPivot;
        rails.View3D.ModelFacing = bed.View3D.ModelFacing;
        rails.View3D.ModelRest = bed.View3D.ModelRest;
        rails.View3D.IsRails = true;
        PutOnBed(rails, bed);
        rails.View3D.Depth -= 0.0005f + (bed.View3D.Seen == View3DSeen.Walls ? SpritePlacer.SeenDepth : 0);
        overlay.Sprites.Add(rails);
    }

    /// <summary>
    /// Whether a box of a bed is in front of who's lying on it. They lie on top of what's where they are, such as a pillow.
    /// </summary>
    /// <param name="box">The box</param>
    /// <param name="rest">Where they lie</param>
    /// <param name="eye">The camera, in the bed's own coordinates</param>
    /// <param name="iconSize">Pixels per tile</param>
    public static bool IsRail(Icon3DResource.Part box, Icon3DResource.Rest rest, Vector3 eye, int iconSize) {
        var body = new Box2(rest.Left, iconSize / 4f, rest.Right, iconSize * 3 / 4f);
        var isUnder = box.Footprint.Left < body.Right && box.Footprint.Right > body.Left &&
                      box.Footprint.Bottom < body.Top && box.Footprint.Top > body.Bottom;

        return box.Top > rest.Height && !isUnder && box.CanCover(body, rest.Height, rest.Height + 1, eye);
    }

    /// <summary>
    /// The table or bed on an atom's tile, if the atom is drawn above it in 2D
    /// </summary>
    /// <param name="atom">The atom's own sprite</param>
    /// <param name="height">How high up its top is, in tiles</param>
    private RendererMetaData? FindTopUnder(RendererMetaData atom, out float height) {
        if (tiles.Beds.TryGetValue(atom.View3D.AtomTile, out var bed) && IsAbove(bed)) {
            height = bed.View3D.ModelRest!.Value.Height / camera.IconSize;
            return bed;
        }

        height = rules.Current.TableHeight;
        return tiles.Tables.TryGetValue(atom.View3D.AtomTile, out var table) && IsAbove(table) ? table : null;

        bool IsAbove(RendererMetaData other) {
            return atom != other && (atom.Plane > other.Plane || (atom.Plane == other.Plane && atom.Layer > other.Layer));
        }
    }

    /// <summary>
    /// Draws a sprite right after the bed or table it's on, in the same order as in 2D among what's on it
    /// </summary>
    private void PutOnBed(RendererMetaData sprite, RendererMetaData bed) {
        sprite.View3D.Depth = camera.DepthOf(bed.View3D.Ground) - 0.01f;
        sprite.View3D.Lateral = camera.LateralOf(bed.View3D.Ground);
    }
}
