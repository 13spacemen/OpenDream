namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Places the text that floats over atoms, such as what they say
/// </summary>
internal sealed class FloatingTexts(IView3DOverlay overlay, View3DCamera camera, ClientView3DRulesManager rules) {
    private static readonly Comparison<RendererMetaData> NearestFirst = (a, b) => {
        var byDepth = a.View3D.Depth.CompareTo(b.View3D.Depth);
        return byDepth != 0 ? byDepth : a.Position.X.CompareTo(b.Position.X);
    };

    /// <summary>This frame's texts</summary>
    private readonly List<RendererMetaData> _texts = new();

    /// <summary>Where the lines of those placed so far show, in the 2D view's map coordinates</summary>
    private readonly List<(RendererMetaData Atom, Box2 Lines)> _placed = new();

    /// <summary>
    /// Forgets the last frame's texts
    /// </summary>
    public void Clear() {
        _texts.Clear();
        _placed.Clear();
    }

    public void Add(RendererMetaData text) {
        _texts.Add(text);
    }

    /// <summary>
    /// Puts each text right above where its atom shows, once those are in their places. Text over something nearer stays
    /// where it is, and what would overlap it moves up, out of the way.
    /// </summary>
    public void Place() {
        _texts.Sort(NearestFirst);
        foreach (var text in _texts)
            Place(text);
    }

    private void Place(RendererMetaData text) {
        var pixel = 1f / camera.IconSize;
        var atom = text.View3D.Atom!;
        if (!camera.Project(new Vector3(atom.View3D.Ground, atom.View3D.Lift + HeightOf(atom)), out var top, out _)) {
            text.View3D.TextShift = new Vector2(0, SpritePlacer.SeenDepth); // Behind the camera
            return;
        }

        // In 2D it's placed over the atom's icon
        var iconSize = (Vector2)(atom.MainIcon?.DMI?.IconSize ?? new Vector2i(camera.IconSize, camera.IconSize)) / camera.IconSize;
        var shift = top - atom.Position - iconSize with { X = iconSize.X / 2 };

        // The lines are at the bottom of the text's box, in the middle
        var measured = overlay.MeasureMaptext(text);
        var lineSize = (Vector2)measured.Lines / camera.IconSize;
        var corner = text.Position + shift + new Vector2((measured.Box.X * pixel - lineSize.X) / 2, 0);
        var placed = corner;
        if (camera.View.Contains(top)) {
            placed.X = Math.Clamp(placed.X, camera.View.Left, Math.Max(camera.View.Left, camera.View.Right - lineSize.X));
            placed.Y = Math.Min(placed.Y, camera.View.Top - lineSize.Y);
        }

        placed = MoveOutOfTheWay(atom, placed, lineSize, pixel);
        _placed.Add((atom, Box2.FromDimensions(placed, lineSize)));

        // On whole pixels, or some of them would be drawn wider than others
        shift += placed - corner;
        var fromCorner = (text.Position + shift - camera.View.BottomLeft) * camera.IconSize;
        text.View3D.TextShift = shift + (new Vector2(MathF.Round(fromCorner.X), MathF.Round(fromCorner.Y)) - fromCorner) * pixel;
    }

    /// <summary>
    /// Moves an atom's text up until it's over none of those of other atoms
    /// </summary>
    /// <param name="atom">The atom</param>
    /// <param name="corner">The bottom-left corner of the text's lines</param>
    /// <param name="size">Their size</param>
    /// <param name="gap">How far apart to keep them</param>
    private Vector2 MoveOutOfTheWay(RendererMetaData atom, Vector2 corner, Vector2 size, float gap) {
        for (var i = 0; i < _placed.Count; i++) {
            var (otherAtom, other) = _placed[i];
            if (otherAtom == atom || corner.X >= other.Right || corner.X + size.X <= other.Left ||
                corner.Y >= other.Top || corner.Y + size.Y <= other.Bottom)
                continue;

            corner.Y = other.Top + gap;
            i = -1; // It may be in the way of another one now. It only ever goes up, so this ends.
        }

        return corner;
    }

    /// <summary>
    /// How far an atom's top is above what it stands on, in tiles
    /// </summary>
    private float HeightOf(RendererMetaData atom) {
        switch (atom.View3D.Kind) {
            case View3DKind.Model when atom.View3D.ModelParts is { } parts:
                var top = 0f;
                foreach (var part in parts)
                    top = MathF.Max(top, part.Top);

                return top / camera.IconSize;
            case View3DKind.Block:
                return atom.View3D.Box is View3DBox.Table or View3DBox.Flap ? rules.Current.TableHeight : rules.Current.WallHeight;
            case View3DKind.Panel or View3DKind.Grating:
                return rules.Current.WallHeight;
            case View3DKind.Fence:
                return 1;
            case View3DKind.Upright or View3DKind.Mounted:
                return (atom.MainIcon?.DMI?.IconSize.Y ?? camera.IconSize) / (float)camera.IconSize;
            default:
                return 0.5f;
        }
    }
}
