namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// What's on a tile, as far as the fog is concerned
/// </summary>
internal enum TileCover : byte {
    /// <summary>The player sees it</summary>
    Seen,

    /// <summary>The player sees a box on it, as high as the fog</summary>
    Box,

    /// <summary>Left black: space, or off the map</summary>
    Open,

    /// <summary>Space that hasn't been found to be open yet, see <see cref="FogCover.CoverGaps"/></summary>
    Gap,

    /// <summary>Filled in on the ground</summary>
    Dark,

    /// <summary>Fog lying on the ground</summary>
    LowFog,

    Fog
}

/// <summary>
/// The tiles around the eye, the way the camera sees them, and the shape of the fog over them
/// </summary>
/// <remarks>
/// A tile's place is how far it's to the right and ahead, from the near left corner. Its corners are counted the same way, so
/// a tile is to the right of and ahead of the corner with the same numbers. The eye's tile is in the middle.
/// </remarks>
internal sealed class FogCover {
    /// <summary>
    /// How many tiles into the fog it goes on getting darker
    /// </summary>
    public const int Fade = 3;

    /// <summary>How many tiles there are to each side of the eye's</summary>
    public int Reach { get; private set; }

    /// <summary>How many tiles there are each way</summary>
    public int Width => Reach * 2 + 1;

    private TileCover[] _cover = new TileCover[1];
    private bool[] _high = new bool[4], _ends = new bool[4];
    private byte[] _depth = new byte[4];
    private Vector2 _origin; // The near left corner, in map coordinates
    private Vector2i _forward, _right;
    private readonly Stack<int> _open = new();

    /// <summary>
    /// What's on a tile
    /// </summary>
    public ref TileCover this[int right, int ahead] => ref _cover[ahead * Width + right];

    /// <summary>
    /// Places the tiles
    /// </summary>
    /// <param name="heading">The heading of the camera, in quarter turns clockwise from north</param>
    /// <param name="reach">How many tiles to have on each side of the eye's</param>
    /// <param name="eyeCorner">The bottom-left corner of the eye's tile, in map coordinates</param>
    public void SetUp(int heading, int reach, Vector2 eyeCorner) {
        _forward = View3DTurn.HeadingStep(heading);
        _right = new Vector2i(_forward.Y, -_forward.X);
        _origin = eyeCorner + new Vector2(0.5f) - (Vector2)(_forward + _right) * (reach + 0.5f);
        if (Reach == reach)
            return;

        Reach = reach;
        _cover = new TileCover[Width * Width];
        _high = new bool[(Width + 1) * (Width + 1)];
        _ends = new bool[_high.Length];
        _depth = new byte[_high.Length];
    }

    /// <summary>
    /// How far a tile is from the eye's, on the map
    /// </summary>
    public Vector2i OffsetOf(int right, int ahead) {
        return _forward * (ahead - Reach) + _right * (right - Reach);
    }

    /// <summary>
    /// The place of the tile this far from the eye's
    /// </summary>
    /// <returns>False if it's too far</returns>
    public bool TryFind(Vector2i offset, out int right, out int ahead) {
        right = offset.X * _right.X + offset.Y * _right.Y + Reach;
        ahead = offset.X * _forward.X + offset.Y * _forward.Y + Reach;

        return right >= 0 && ahead >= 0 && right < Width && ahead < Width;
    }

    /// <summary>
    /// Where a corner is, in map coordinates
    /// </summary>
    public Vector2 CornerAt(int right, int ahead) {
        return _origin + _right * right + _forward * ahead;
    }

    /// <summary>
    /// Where the middle of a tile is, in map coordinates
    /// </summary>
    public Vector2 CenterOf(int right, int ahead) {
        return CornerAt(right, ahead) + (Vector2)(_forward + _right) * 0.5f;
    }

    /// <summary>
    /// Puts fog over <see cref="TileCover.Open"/> tiles that don't reach anything the player sees, or the edge of the tiles
    /// </summary>
    public void CoverGaps() {
        var width = Width;

        _open.Clear();
        for (var index = 0; index < _cover.Length; index++) {
            if (_cover[index] != TileCover.Open)
                continue;

            int right = index % width, ahead = index / width;
            var reached = right == 0 || ahead == 0 || right == width - 1 || ahead == width - 1 ||
                          IsSeen(index - 1) || IsSeen(index + 1) || IsSeen(index - width) || IsSeen(index + width);
            if (reached)
                _open.Push(index);
            else
                _cover[index] = TileCover.Gap;
        }

        while (_open.TryPop(out var index)) {
            int right = index % width, ahead = index / width;

            if (right > 0)
                Open(index - 1);
            if (right < width - 1)
                Open(index + 1);
            if (ahead > 0)
                Open(index - width);
            if (ahead < width - 1)
                Open(index + width);
        }

        for (var index = 0; index < _cover.Length; index++) {
            if (_cover[index] == TileCover.Gap)
                _cover[index] = TileCover.Fog;
        }

        return;

        bool IsSeen(int index) => _cover[index] is TileCover.Seen or TileCover.Box;

        void Open(int index) {
            if (_cover[index] != TileCover.Gap)
                return;

            _cover[index] = TileCover.Open;
            _open.Push(index);
        }
    }

    /// <summary>
    /// Works out the shape of the fog, once what's on every tile is settled
    /// </summary>
    public void FindCorners() {
        var corners = Width + 1;

        for (var ahead = 0; ahead < corners; ahead++) {
            for (var right = 0; right < corners; right++) {
                bool high = true, inside = true, ends = false;
                for (var i = 0; i < 4; i++) {
                    var cover = CoverAround(right, ahead, i);

                    high &= cover is TileCover.Fog or TileCover.Box;
                    inside &= cover is TileCover.Fog or TileCover.LowFog;
                    ends |= cover == TileCover.Open;
                }

                _ends[ahead * corners + right] = ends;
                _high[ahead * corners + right] = high;
                _depth[ahead * corners + right] = inside ? (byte)Fade : (byte)0;
            }
        }

        // Each corner is one further in than the nearest of those around it: first from those before it, then those after
        for (var i = 0; i < _depth.Length; i++)
            Deepen(i, -1);
        for (var i = _depth.Length - 1; i >= 0; i--)
            Deepen(i, 1);

        return;

        void Deepen(int index, int step) {
            var right = index % corners;
            var ahead = index / corners;
            var depth = _depth[index];

            for (var i = -1; i <= 1 && depth > 1; i++)
                depth = Math.Min(depth, DepthAround(right + i, ahead + step));

            _depth[index] = Math.Min(depth, DepthAround(right + step, ahead));
        }

        byte DepthAround(int right, int ahead) {
            return right < 0 || ahead < 0 || right >= corners || ahead >= corners
                ? (byte)Fade
                : (byte)(_depth[ahead * corners + right] + 1);
        }
    }

    /// <summary>
    /// Whether fog is as high as a wall at a corner, rather than coming down to the ground
    /// </summary>
    public bool IsHigh(int right, int ahead) => _high[ahead * (Width + 1) + right];

    /// <summary>
    /// Whether fog ends in space at a corner, where it fades to black
    /// </summary>
    public bool EndsAt(int right, int ahead) => _ends[ahead * (Width + 1) + right];

    /// <summary>
    /// How far into the fog a corner is, up to <see cref="Fade"/>
    /// </summary>
    public int DepthAt(int right, int ahead) => _depth[ahead * (Width + 1) + right];

    /// <summary>
    /// Whether the fog on a tile is as high as a wall all over
    /// </summary>
    /// <param name="right">The tile's place</param>
    /// <param name="ahead">The tile's place</param>
    /// <param name="darkest">It has to be as dark as it gets too</param>
    public bool IsLevel(int right, int ahead, bool darkest) {
        if (this[right, ahead] != TileCover.Fog)
            return false;

        for (var i = 0; i < 4; i++) {
            int cornerRight = right + (i & 1), cornerAhead = ahead + (i >> 1);

            if (!IsHigh(cornerRight, cornerAhead) || (darkest && DepthAt(cornerRight, cornerAhead) < Fade))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether fog on the next tile is as high as a wall all along the edge between the two, so it covers the whole side of
    /// a box there, even if it comes down further out
    /// </summary>
    /// <param name="offset">How far the tile is from the eye's</param>
    /// <param name="nextOffset">How far the next one is</param>
    public bool IsHighAgainst(Vector2i offset, Vector2i nextOffset) {
        if (!TryFind(nextOffset, out var right, out var ahead) || this[right, ahead] != TileCover.Fog)
            return false;

        var step = offset - nextOffset;
        var stepRight = step.X * _right.X + step.Y * _right.Y;
        var stepAhead = step.X * _forward.X + step.Y * _forward.Y;
        int firstRight = right + Math.Max(stepRight, 0), firstAhead = ahead + Math.Max(stepAhead, 0);

        return IsHigh(firstRight, firstAhead) && (stepRight == 0 ? IsHigh(firstRight + 1, firstAhead) : IsHigh(firstRight, firstAhead + 1));
    }

    /// <summary>
    /// Whether fog comes down to a corner of what the player sees, rather than meeting it behind a wall
    /// </summary>
    public bool IsEdge(int right, int ahead) {
        bool fog = false, seen = false;
        var boxes = 0;

        for (var i = 0; i < 4; i++) {
            var cover = CoverAround(right, ahead, i);

            fog |= cover is TileCover.Fog or TileCover.LowFog;
            seen |= cover == TileCover.Seen;
            if (cover == TileCover.Box)
                boxes++;
        }

        return fog && seen && boxes < 2;
    }

    /// <summary>
    /// What's on one of the four tiles around a corner. Past the edge of what's worked out, there's more fog.
    /// </summary>
    private TileCover CoverAround(int cornerRight, int cornerAhead, int index) {
        int right = cornerRight - (index & 1), ahead = cornerAhead - (index >> 1);

        return right < 0 || ahead < 0 || right >= Width || ahead >= Width ? TileCover.Fog : this[right, ahead];
    }
}
