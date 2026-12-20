using OpenDreamClient.Interface.Controls;
using OpenDreamShared.Dream;
using Robust.Shared.Graphics;

namespace OpenDreamClient.Rendering;

/// <summary>
/// A map control other than the default one, such as the one tgui's ByondUi puts in a camera console.
/// As in BYOND, it shows only the screen objects whose screen_loc names it ("mapname:1,1"), in a view that fits them.
/// </summary>
public sealed class SecondaryMapView(ControlMap control) {
    /// <summary>The map control's id, which screen_locs name</summary>
    public string MapId => Control.Id.Value;

    public readonly ControlMap Control = control;

    /// <summary>
    /// The eye of the map's viewport. Only its viewport has it, which is how the renderer knows what it's drawing.
    /// It follows the client's eye, as the viewport only draws on a map that exists.
    /// </summary>
    public readonly Eye Eye = new() { DrawFov = false, DrawLight = false, Zoom = Vector2.One }; // An Eye's zoom is 2 otherwise

    /// <summary>The screen tile shown in the view's bottom-left corner, 0-based like <see cref="ScreenLocation.X"/></summary>
    public Vector2i Origin;

    /// <summary>The view's size in tiles</summary>
    public Vector2i Size = Vector2i.One;

    /// <summary>
    /// The tiles the screen objects on a secondary map cover, which BYOND sizes the map's view to.
    /// Objects placed relative to the view's center or edges are left out, as where they are depends on the view.
    /// </summary>
    /// <param name="screenObjects">Each object's screen_loc, and its icon's size in tiles</param>
    /// <returns>The lowest tile covered, and the size of the box covered. A single tile if nothing is covered.</returns>
    public static (Vector2i Origin, Vector2i Size) GetExtent(IEnumerable<(ScreenLocation Location, Vector2i IconTiles)> screenObjects) {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;

        foreach (var (location, iconTiles) in screenObjects) {
            if (location.HorizontalAnchor is not (HorizontalAnchor.West or HorizontalAnchor.Left) ||
                location.VerticalAnchor is not (VerticalAnchor.South or VerticalAnchor.Bottom))
                continue;

            minX = Math.Min(minX, location.X);
            minY = Math.Min(minY, location.Y);
            // The end of a range may also be relative to the view, which then only has to fit the rest
            var repeat = location.GetRepeat(new ViewRange(1, 1));
            maxX = Math.Max(maxX, location.X + repeat.X - 1 + Math.Max(iconTiles.X, 1) - 1);
            maxY = Math.Max(maxY, location.Y + repeat.Y - 1 + Math.Max(iconTiles.Y, 1) - 1);
        }

        if (minX > maxX || minY > maxY)
            return (Vector2i.Zero, Vector2i.One);

        return (new Vector2i(minX, minY), new Vector2i(maxX - minX + 1, maxY - minY + 1));
    }
}
