using OpenDreamShared.Dream;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// What's in the player's line of sight: opendream.pixel_shadows in the 3D view
/// </summary>
/// <remarks>
/// The 2D view mixes two drawings of the map through a mask, see DreamViewOverlay.Shadows.cs. Here, what stands up covers
/// the ground behind it on the screen, so a mask would cut off the heads of people with hidden floor behind them.
/// Instead, what's hidden of each tile is covered on the ground itself, between what lies flat and what stands up
/// (<see cref="ShadeDrawer"/>). The lighting there is left alone, as what stands in front is lit by it too.
///
/// What stands up is drawn whole or not at all, by whether there's line of sight to where it stands. As in 2D, opaque
/// tiles follow BYOND's view, and so does darkness.
/// </remarks>
internal sealed class View3DSight(View3DTiles tiles) {
    /// <summary>
    /// Where on its tile a card has to be seen to be drawn, from the tile's bottom-left corner: any one of these
    /// </summary>
    private static readonly Vector2[] SeenPoints = [
        new(0.5f, 0.5f), new(0.2f, 0.2f), new(0.8f, 0.2f), new(0.2f, 0.8f), new(0.8f, 0.8f)
    ];

    /// <summary>
    /// What's out of sight is hidden this frame, as <see cref="Lines"/> has it
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// The player sees turfs out of sight, so the ground isn't covered
    /// </summary>
    public bool SeesTurfs { get; private set; }

    public SightLines Lines { get; } = new();

    /// <summary>
    /// The bottom-left corner of the eye's tile, in map coordinates
    /// </summary>
    public Vector2 Origin { get; private set; }

    /// <summary>
    /// Whether map atoms in the middle of these tiles are seen, for those asked about this frame. The tiles are from the eye's.
    /// </summary>
    private readonly Dictionary<Vector2i, bool> _seen = new();

    public void Deactivate() {
        IsActive = false;
    }

    /// <summary>
    /// Works out what's in sight this frame
    /// </summary>
    /// <param name="isActive">What's out of sight is hidden</param>
    /// <param name="seesTurfs">The player's sight flags show them turfs anywhere</param>
    /// <param name="visibility">The tiles' visibility</param>
    /// <param name="eyeTileCorner">The bottom-left corner of the eye's turf, in map coordinates</param>
    /// <param name="eyePosition">The eye's centre, mid-glide included</param>
    public void Update(bool isActive, bool seesTurfs, ViewAlgorithm.Tile?[,] visibility, Vector2 eyeTileCorner, Vector2 eyePosition) {
        IsActive = isActive;
        SeesTurfs = seesTurfs;
        if (!isActive)
            return;

        Origin = eyeTileCorner;
        _seen.Clear();
        Lines.Update(visibility, tiles.Range.Center + Vector2i.One, eyePosition - eyeTileCorner);
    }

    /// <summary>
    /// Whether a map atom isn't drawn if it's out of sight. What lies flat usually is, as the ground is covered there.
    /// </summary>
    public bool Hides(RendererMetaData atom, View3DKind kind) {
        if (!atom.ShadowMasked)
            return false;

        return kind switch {
            View3DKind.Flat => SeesTurfs,
            View3DKind.Light => atom.Plane > tiles.LightingPlane, // Drawn after the ground is covered
            _ => true
        };
    }

    /// <summary>
    /// Whether any of a tile is in sight
    /// </summary>
    public bool SeesSomeOf(Vector2i tile) {
        return Lines[tile - tiles.EyeTile] != SightLines.Sight.Hidden;
    }

    /// <inheritdoc cref="SeesSomeOf(Vector2i)"/>
    public bool SeesSomeOf(ViewAlgorithm.Tile tile) {
        return Lines[new Vector2i(tile.DeltaX, tile.DeltaY)] != SightLines.Sight.Hidden;
    }

    /// <summary>
    /// Whether what stands on a tile is in sight
    /// </summary>
    /// <param name="corner">The tile's bottom-left corner, in map coordinates. Off the grid for something mid-glide.</param>
    public bool SeesMiddleOf(Vector2 corner) {
        var offset = corner - Origin;
        var tile = new Vector2i((int)MathF.Round(offset.X), (int)MathF.Round(offset.Y));
        var gliding = (offset - tile).LengthSquared() > 0.0001f;
        if (!gliding && _seen.TryGetValue(tile, out var seen))
            return seen;

        seen = false;
        foreach (var point in SeenPoints) {
            if (!Lines.Sees(offset + point))
                continue;

            seen = true;
            break;
        }

        if (!gliding)
            _seen.Add(tile, seen);
        return seen;
    }
}
