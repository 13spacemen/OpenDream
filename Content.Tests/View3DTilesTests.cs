using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamClient.Rendering.View3D;
using OpenDreamShared.Dream;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// What the 3D view works out from what's on the tiles around another
/// </summary>
[TestFixture]
public sealed class View3DTilesTests {
    /// <summary>
    /// '#': a wall, 'w': a window, 'D': a closed door, 'o': an open one, '.': floor
    /// </summary>
    private static View3DTiles MakeTiles(params string[] rows) {
        var size = rows.Length;
        var tiles = new View3DTiles();

        tiles.Begin(new Vector2i(size / 2, size / 2), new ViewRange(size - 2, size - 2));
        tiles.Visibility = new ViewAlgorithm.Tile?[size, size];
        for (var x = 0; x < size; x++) {
            for (var y = 0; y < size; y++) {
                var tile = new Vector2i(x, y);
                var kind = rows[size - 1 - y][x];

                tiles.Visibility[x, y] = new ViewAlgorithm.Tile { Opaque = kind is '#' or 'D', OpaqueTurf = kind == '#' };
                if (kind is 'w' or 'D')
                    tiles.Boxes.Add(tile);
                if (kind == 'w')
                    tiles.Filled.Add(tile);
                else if (kind == 'D')
                    tiles.Doors.Add(tile, new RendererMetaData());
                else if (kind == 'o')
                    tiles.Doorways.Add(tile);
            }
        }

        return tiles;
    }

    [TestCase("#D#", ExpectedResult = true, Description = "Between two walls")]
    [TestCase("wDw", ExpectedResult = true)]
    [TestCase("#Dw", ExpectedResult = true)]
    [TestCase("DDD", ExpectedResult = true, Description = "In the middle of a row of doors")]
    [TestCase("ooo", ExpectedResult = true, Description = "Once they're open")]
    [TestCase("oDo", ExpectedResult = true, Description = "While some of them are")]
    public bool DoorsStandBetweenWhatIsBesideThem(string row) {
        string[] acrossRows = [".....", ".....", $"#{row}#", ".....", "....."];
        string[] alongRows = ["..#..", $"..{row[0]}..", $"..{row[1]}..", $"..{row[2]}..", "..#.."];
        var middle = new Vector2i(2, 2);

        Assert.That(MakeTiles(alongRows).PassesNorthSouth(middle), Is.False, "Turned the other way");
        return MakeTiles(acrossRows).PassesNorthSouth(middle);
    }

    /// <summary>
    /// Blast doors between two walls, with an airlock on both sides of the middle one
    /// </summary>
    [TestCase('D')]
    [TestCase('o')]
    public void DoorsInFrontOfOthersDoNotTurnThem(char blastDoor) {
        var tiles = MakeTiles(
            "..#..",
            $"..{blastDoor}..",
            $".D{blastDoor}D.",
            $"..{blastDoor}..",
            "..#..");

        Assert.That(tiles.PassesNorthSouth(new Vector2i(2, 2)), Is.False);
    }
}
