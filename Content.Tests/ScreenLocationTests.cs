using System.Numerics;
using NUnit.Framework;
using OpenDreamShared.Dream;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// Where <see cref="ScreenLocation"/> puts a range of tiles, in views of other sizes
/// </summary>
[TestFixture]
public sealed class ScreenLocationTests {
    [TestCase("1,1", 15, 15, 0, 0, 1, 1)]
    [TestCase("1,1 to 5,3", 15, 15, 0, 0, 5, 3)]
    [TestCase("4:16,2:16 to 10:16,3:16", 15, 15, 3.5f, 1.5f, 7, 2)] // A storage item's background
    [TestCase("WEST,SOUTH to EAST,NORTH", 15, 15, 0, 0, 15, 15)] // Over the whole view
    [TestCase("WEST,SOUTH TO EAST,NORTH", 15, 15, 0, 0, 15, 15)]
    [TestCase("WEST,SOUTH to EAST,NORTH", 21, 15, 0, 0, 21, 15)]
    [TestCase("WEST,SOUTH to EAST,NORTH", 1, 1, 0, 0, 1, 1)]
    [TestCase("SOUTHWEST to NORTHEAST", 17, 11, 0, 0, 17, 11)]
    [TestCase("WEST,NORTH-1 to EAST,NORTH", 15, 13, 0, 11, 15, 2)]
    [TestCase("EAST-2,SOUTH+1 to EAST,NORTH-1", 15, 15, 12, 1, 3, 13)]
    [TestCase("WEST,SOUTH to CENTER,CENTER", 15, 11, 0, 0, 8, 6)]
    [TestCase("CENTER-4:16,SOUTH+1:7 to CENTER+3:16,SOUTH+2:7", 15, 15, 3.5f, 1 + 7 / 32f, 8, 2)] // A cyborg's modules
    [TestCase("1,1 to EAST,1", 19, 15, 0, 0, 19, 1)]
    [TestCase("SOUTH,WEST to NORTH,EAST", 19, 15, 0, 0, 19, 15)] // Either axis may come first
    public void RangeCoversTheView(string screenLoc, int viewWidth, int viewHeight, float x, float y, int repeatX, int repeatY) {
        var location = new ScreenLocation(screenLoc);
        var view = new ViewRange(viewWidth, viewHeight);

        Assert.Multiple(() => {
            Assert.That(location.GetViewPosition(Vector2.Zero, view, 32, new Vector2i(32, 32)), Is.EqualTo(new Vector2(x, y)));
            Assert.That(location.GetRepeat(view), Is.EqualTo(new Vector2i(repeatX, repeatY)));
        });
    }
}
