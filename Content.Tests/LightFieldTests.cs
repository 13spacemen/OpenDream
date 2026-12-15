using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using OpenDreamRuntime.Rendering;
using OpenDreamShared.Rendering;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// How bright the server works out tiles are for DM code (opendream_lumcount()), which has to be what clients draw
/// </summary>
[TestFixture]
public sealed class LightFieldTests {
    private const float Bounce = 0.6f;
    private static readonly Vector2i MapSize = new(96, 96);

    private sealed record Light(Vector2 Position, float Range, Vector3 Color);

    /// <summary>
    /// The light on every tile of a view, worked out the way DreamViewOverlay.Lights.cs does it on clients: walls, lights and
    /// the sky around the view, bounced light around it, then the light on each tile with the bounced light and the sky's
    /// smoothed as it's drawn
    /// </summary>
    /// <param name="viewOrigin">The view's bottom-left tile</param>
    /// <param name="sky">The sky's light on each tile, if it's outdoors</param>
    private static Vector3[,] ClientLight(Func<Vector2i, bool> opaque, Func<Vector2i, Vector3> tint, List<Light> lights,
        Vector2i viewOrigin, Vector2i viewSize, Func<Vector2i, Vector3>? sky = null) {
        const int margin = LightGrid.MaxRange;
        var origin = viewOrigin - new Vector2i(margin, margin);
        var size = viewSize + new Vector2i(margin * 2, margin * 2);
        var grid = new LightGrid();
        var tints = new Vector3[size.X * size.Y];
        var skyLight = new Vector3[size.X * size.Y];
        grid.Begin(size.X, size.Y);
        for (var y = 0; y < size.Y; y++) {
            for (var x = 0; x < size.X; x++) {
                var tile = origin + new Vector2i(x, y);
                if (tile.X < 0 || tile.Y < 0 || tile.X >= MapSize.X || tile.Y >= MapSize.Y)
                    continue; // No tile there

                if (opaque(tile))
                    grid.SetOpaque(new(x, y));
                else if (sky != null)
                    skyLight[y * size.X + x] = sky(tile);
                tints[y * size.X + x] = tint(tile);
            }
        }

        var area = UIBox2i.FromDimensions(new Vector2i(margin - LightGrid.BounceMargin, margin - LightGrid.BounceMargin),
            viewSize + new Vector2i(LightGrid.BounceMargin * 2, LightGrid.BounceMargin * 2));
        var lit = Box2.FromDimensions(new Vector2(margin - LightGrid.BounceMargin),
            viewSize + new Vector2i(LightGrid.BounceMargin * 2, LightGrid.BounceMargin * 2));
        var direct = new Vector3[size.X * size.Y];
        var bounced = new Vector3[size.X * size.Y];
        var depths = new float[LightGrid.Directions];
        foreach (var light in lights) {
            var range = Math.Min(light.Range, LightGrid.MaxRange);
            var reach = LightGrid.Reach(range);
            var position = light.Position - origin;
            var nearest = Vector2.Clamp(position, lit.BottomLeft, lit.TopRight);
            if (reach <= 0 || (nearest - position).LengthSquared() >= reach * reach)
                continue;

            var tileReach = LightGrid.TileReach(range);
            var width = tileReach * 2 + 1;
            var tiles = new float[width * width];
            grid.Shine(position, range, depths, tiles);

            var corner = LightGrid.TileOf(position) - new Vector2i(tileReach, tileReach);
            for (var y = Math.Max(corner.Y, area.Top); y < Math.Min(corner.Y + width, area.Bottom); y++) {
                for (var x = Math.Max(corner.X, area.Left); x < Math.Min(corner.X + width, area.Right); x++)
                    direct[y * size.X + x] += light.Color * tiles[(y - corner.Y) * width + x - corner.X];
            }
        }

        var bounceSource = new Vector3[size.X * size.Y];
        for (var i = 0; i < bounceSource.Length; i++)
            bounceSource[i] = direct[i] + skyLight[i];

        grid.Bounce(bounceSource, tints, Bounce, area, bounced);
        for (var i = 0; i < bounced.Length; i++)
            bounced[i] = LightGrid.Ambient(bounced[i], skyLight[i]);

        var result = new Vector3[viewSize.X, viewSize.Y];
        for (var y = 0; y < viewSize.Y; y++) {
            for (var x = 0; x < viewSize.X; x++) {
                var tile = new Vector2i(x + margin, y + margin);
                if (!grid.IsOpaque(tile))
                    result[x, y] = LightGrid.Shown(direct[tile.Y * size.X + tile.X] + grid.SmoothedOnTile(bounced, tile));
            }
        }

        return result;
    }

    /// <summary>
    /// Rooms 9 tiles across with a doorway in the middle of each wall
    /// </summary>
    private static bool IsStationWall(Vector2i tile) {
        var wallX = tile.X % 10 == 0;
        var wallY = tile.Y % 10 == 0;
        var door = (wallX && tile.Y % 10 == 5) || (wallY && tile.X % 10 == 5);

        return (wallX || wallY) && !door;
    }

    private static Vector3 StationTint(Vector2i tile) {
        // Some rooms have colored floors
        return (tile.X / 10 + tile.Y / 10) % 3 == 0 ? new Vector3(0.6f, 0.8f, 1f) : Vector3.One;
    }

    [Test]
    public void SameAsClientsDrawIt() {
        var lights = new List<Light>();
        var random = new Random(1);
        for (var y = 3; y < 7; y++) {
            for (var x = 3; x < 7; x++) {
                if (random.Next(3) == 0)
                    continue; // A dark room

                // A lamp on the south wall of the room, as vgstation13 has them, sometimes colored
                var color = random.Next(4) == 0 ? new Vector3(1f, 0.5f, 0.3f) : Vector3.One;
                lights.Add(new(new(x * 10 + 5.5f, y * 10 + 1.5f - 13 / 32f), 6 + random.Next(3), color * 1.5f));
            }
        }

        // And someone walking about with a flashlight, mid-tile
        lights.Add(new(new(47.3f, 52.8f), 4, Vector3.One));

        var field = new LightField(MapSize, new TestTiles(IsStationWall, StationTint), Bounce);
        for (var i = 0; i < lights.Count; i++)
            field.SetLight(i + 1, lights[i].Position, lights[i].Range, lights[i].Color);

        var viewOrigin = new Vector2i(38, 41);
        var viewSize = new Vector2i(21, 15);
        var client = ClientLight(IsStationWall, StationTint, lights, viewOrigin, viewSize);

        var worst = 0f;
        var lit = 0;
        for (var y = 0; y < viewSize.Y; y++) {
            for (var x = 0; x < viewSize.X; x++) {
                var tile = viewOrigin + new Vector2i(x, y);
                if (IsStationWall(tile))
                    continue;

                var server = field.LightAt(tile);
                worst = Math.Max(worst, (server - client[x, y]).Length());
                if (server.X > 0.1f)
                    lit++;
            }
        }

        TestContext.Out.WriteLine($"{lit} lit tiles, furthest apart by {worst}");
        Assert.Multiple(() => {
            Assert.That(lit, Is.GreaterThan(50), "Lit tiles to compare");
            Assert.That(worst, Is.LessThan(0.005f), "The furthest the server's light is from the client's");
        });
    }

    [Test]
    public void WallsAndLightsChanging() {
        var walls = new HashSet<Vector2i>();
        var field = new LightField(new(40, 40), new TestTiles(walls.Contains, _ => Vector3.One), Bounce);
        field.SetLight(1, new(10.5f, 10.5f), 8, Vector3.One);

        var nearby = field.LightAt(new(12, 10));
        var behind = field.LightAt(new(14, 10));
        Assert.That(nearby.X, Is.GreaterThan(behind.X), "Further from the light");
        Assert.That(behind.X, Is.GreaterThan(0), "Still lit");

        // A wall goes up between them
        for (var y = 5; y <= 15; y++)
            walls.Add(new(13, y));
        for (var y = 5; y <= 15; y++)
            field.TileChanged(new(13, y), false);

        var shadowed = field.LightAt(new(14, 10));
        Assert.That(shadowed.X, Is.LessThan(behind.X * 0.5f), "Behind the wall");
        Assert.That(field.LightAt(new(13, 10)), Is.EqualTo(field.LightAt(new(12, 10))), "A wall shows the light beside it");

        // And comes down again
        walls.Clear();
        for (var y = 5; y <= 15; y++)
            field.TileChanged(new(13, y), false);
        Assert.That(field.LightAt(new(14, 10)), Is.EqualTo(behind));

        // The light moves next to where it was dim
        field.SetLight(1, new(14.5f, 10.5f), 8, Vector3.One);
        Assert.That(field.LightAt(new(14, 10)).X, Is.GreaterThan(nearby.X));

        // Less bounces
        var bright = field.LightAt(new(20, 10));
        field.Bounce = 0;
        Assert.That(field.LightAt(new(20, 10)).X, Is.LessThan(bright.X));

        // And it's gone
        field.RemoveLight(1);
        Assert.That(field.LightAt(new(14, 10)), Is.EqualTo(Vector3.Zero));
    }

    [Test]
    public void LightFromAnotherChunk() {
        // The light is in one chunk and lights the next, which was worked out before it was there
        var field = new LightField(new(64, 64), new TestTiles(_ => false, _ => Vector3.One), Bounce);
        var tile = new Vector2i(LightField.ChunkSize + 1, 5);
        Assert.That(field.LightAt(tile), Is.EqualTo(Vector3.Zero));

        field.SetLight(1, new(LightField.ChunkSize - 2.5f, 5.5f), 8, Vector3.One);
        Assert.That(field.LightAt(tile).X, Is.GreaterThan(0.2f));
    }

    [Test]
    public void SmallerThanAChunk() {
        var field = new LightField(new(5, 5), new TestTiles(_ => false, _ => Vector3.One), Bounce);
        Assert.That(field.LightAt(new(2, 2)), Is.EqualTo(Vector3.Zero));

        field.SetLight(1, new(0.5f, 2.5f), 5, Vector3.One);
        var atLight = field.LightAt(new(0, 2));
        var near = field.LightAt(new(2, 2));
        Assert.That(atLight.X, Is.GreaterThan(near.X));
        Assert.That(near.X, Is.GreaterThan(0));
    }

    [Test]
    public void TooSmallToLightAnything() {
        var field = new LightField(new(8, 8), new TestTiles(_ => false, _ => Vector3.One), Bounce);
        field.SetLight(1, new(4.5f, 4.5f), 5, Vector3.One);
        field.SetLight(1, new(4.5f, 4.5f), 1, Vector3.One * 10);

        Assert.That(field.LightAt(new(4, 4)), Is.EqualTo(Vector3.Zero));
    }

    [Test]
    public void LightsAddUpToWhatShows() {
        var field = new LightField(new(32, 32), new TestTiles(_ => false, _ => Vector3.One), 0);
        for (var i = 1; i <= 3; i++)
            field.SetLight(i, new(16.5f, 16.5f), 8, Vector3.One);

        var light = field.LightAt(new(16, 16));
        Assert.That(light.X, Is.LessThan(1).And.GreaterThan(0.95f), "Close to full brightness, never past it");
    }

    /// <summary>
    /// Open ground under the sky to the west, and the station to the east of it, with lights in its rooms
    /// </summary>
    [Test]
    public void SkySameAsClientsDrawIt() {
        var sky = new Vector3(0.9f, 0.7f, 0.5f);
        bool Opaque(Vector2i tile) => tile.X >= 50 && IsStationWall(tile);
        bool Outdoors(Vector2i tile) => tile.X < 50;
        Vector3 SkyLight(Vector2i tile) => Outdoors(tile) ? sky : Vector3.Zero;

        var lights = new List<Light>();
        for (var y = 3; y < 7; y++) {
            for (var x = 5; x < 8; x++)
                lights.Add(new(new(x * 10 + 5.5f, y * 10 + 1.5f - 13 / 32f), 7, Vector3.One * 1.5f));
        }

        // A lamp outside, which shines on the sky's light
        lights.Add(new(new(44.5f, 47.5f), 5, new(1f, 0.8f, 0.4f)));

        var field = new LightField(MapSize, new TestTiles(Opaque, StationTint, Outdoors, _ => sky), Bounce);
        for (var i = 0; i < lights.Count; i++)
            field.SetLight(i + 1, lights[i].Position, lights[i].Range, lights[i].Color);

        var viewOrigin = new Vector2i(38, 41);
        var viewSize = new Vector2i(21, 15);
        var client = ClientLight(Opaque, StationTint, lights, viewOrigin, viewSize, SkyLight);

        var worst = 0f;
        var spilled = 0;
        for (var y = 0; y < viewSize.Y; y++) {
            for (var x = 0; x < viewSize.X; x++) {
                var tile = viewOrigin + new Vector2i(x, y);
                if (Opaque(tile))
                    continue;

                var server = field.LightAt(tile);
                worst = Math.Max(worst, (server - client[x, y]).Length());
                if (!Outdoors(tile) && tile.X < 60 && server.Z > 0.05f) // Sky light that got into the station's first rooms
                    spilled++;
            }
        }

        TestContext.Out.WriteLine($"{spilled} tiles inside with light from outside, furthest apart by {worst}");
        Assert.Multiple(() => {
            Assert.That(spilled, Is.GreaterThan(5), "Tiles inside lit through the doorways");
            Assert.That(worst, Is.LessThan(0.005f), "The furthest the server's light is from the client's");
        });
    }

    [Test]
    public void SkyLightsOutdoorsEvenly() {
        // A hut with its door on the west side
        static bool Wall(Vector2i tile) =>
            tile.X is >= 20 and <= 26 && tile.Y is >= 10 and <= 16 && (tile.X is 20 or 26 || tile.Y is 10 or 16) &&
            tile != new Vector2i(20, 13);
        static bool Outdoors(Vector2i tile) => !(tile.X is > 20 and < 26 && tile.Y is > 10 and < 16);

        var sky = new Vector3(0.5f, 0.45f, 0.4f);
        var field = new LightField(new(40, 40), new TestTiles(Wall, _ => new(0.5f, 1f, 0.5f), Outdoors, _ => sky), Bounce);

        var outside = field.LightAt(new(5, 5));
        var byDoor = field.LightAt(new(21, 13));
        var deepInside = field.LightAt(new(25, 13));
        Assert.Multiple(() => {
            Assert.That(outside, Is.EqualTo(LightGrid.Shown(sky)), "The sky's color, not the green ground's");
            Assert.That(field.LightAt(new(35, 30)), Is.EqualTo(outside), "Evenly");
            Assert.That(field.LightAt(new(19, 20)), Is.EqualTo(outside), "Beside the hut as well");
            Assert.That(byDoor.X, Is.LessThan(outside.X).And.GreaterThan(0.05f), "In through the door");
            Assert.That(deepInside.X, Is.LessThan(byDoor.X).And.GreaterThan(0), "Less further in");
        });
    }

    [Test]
    public void SkyChanging() {
        var sky = new Vector3(0.4f);
        var indoors = new HashSet<Vector2i>();
        var tiles = new TestTiles(_ => false, _ => Vector3.One, tile => !indoors.Contains(tile), tile => tile.X < 20 ? sky : Vector3.Zero);
        var field = new LightField(new(40, 40), tiles, Bounce);

        Assert.That(field.LightAt(new(5, 5)), Is.EqualTo(sky));
        Assert.That(field.LightAt(new(35, 5)).X, Is.LessThan(0.01f), "Not under the sky");

        // The sky gets brighter. The field isn't told about the tiles past the sky, so they're kept as they were.
        sky = new Vector3(0.5f);
        field.SkyChanged(Vector2i.Zero, new(19, 39));
        Assert.That(field.LightAt(new(5, 5)), Is.EqualTo(sky));

        // A tile goes indoors, as a shuttle lands on it
        indoors.Add(new(5, 5));
        field.TileChanged(new(5, 5), false);
        var covered = field.LightAt(new(5, 5));
        Assert.That(covered.X, Is.LessThan(sky.X).And.GreaterThan(0), "Only what bounces onto it");

        // And it leaves again
        indoors.Clear();
        field.TileChanged(new(5, 5), false);
        Assert.That(field.LightAt(new(5, 5)), Is.EqualTo(sky));

        // The sky goes dark
        sky = Vector3.Zero;
        field.SkyChanged(Vector2i.Zero, new(19, 39));
        Assert.That(field.LightAt(new(5, 5)), Is.EqualTo(Vector3.Zero));
    }

    private sealed class TestTiles(Func<Vector2i, bool> opaque, Func<Vector2i, Vector3> tint,
        Func<Vector2i, bool>? outdoors = null, Func<Vector2i, Vector3>? sky = null) : ILightTiles {
        public bool IsOpaque(Vector2i tile) => opaque(tile);

        public Vector3 TintOf(Vector2i tile) => tint(tile);

        public bool IsOutdoors(Vector2i tile) => outdoors?.Invoke(tile) ?? false;

        public Vector3 SkyOver(Vector2i tile) => sky?.Invoke(tile) ?? Vector3.Zero;
    }
}
