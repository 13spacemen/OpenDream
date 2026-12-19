using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using Robust.Shared.Maths;

namespace Content.Tests;

[TestFixture, TestOf(typeof(WallLight))]
public sealed class WallLightTests {
    // Around the wall at 5,5
    private static readonly Vector2i Wall = new(5, 5);
    private static readonly Vector2i South = new(5, 4), North = new(5, 6), West = new(4, 5), East = new(6, 5);
    private static readonly Vector2i SouthWest = new(4, 4), SouthEast = new(6, 4), NorthWest = new(4, 6), NorthEast = new(6, 6);

    private static readonly Vector2[] Eyes = {
        new(5.5f, 2.5f), new(2.5f, 2.5f), new(8.5f, 2.5f), new(5.5f, 9.5f), new(2.5f, 5.5f), new(8.5f, 5.5f), new(5.5f, 5.5f)
    };

    private static Color SidesOf(Vector2 eye, bool seeTurfs, params Vector2i[] open) {
        var seen = new HashSet<Vector2i>(open);

        return WallLight.SidesOf(Wall, eye, seeTurfs, seen.Contains);
    }

    [Test]
    public void WallBetweenRoomsIsLitFromBothWhereverTheEyeThatSeesThroughItIs() {
        foreach (var eye in Eyes) {
            Assert.That(SidesOf(eye, true, West, East, SouthWest, SouthEast, NorthWest, NorthEast), Is.EqualTo(new Color(0f, 0f, 1f, 1f)));
            Assert.That(SidesOf(eye, true, South, North, SouthWest, SouthEast, NorthWest, NorthEast), Is.EqualTo(new Color(1f, 1f, 0f, 0f)));
        }
    }

    [Test]
    public void JunctionIsLitFromItsCornersToo() {
        // A room to the west, and two to the east with a wall between them that ends here
        foreach (var eye in Eyes) {
            Assert.That(SidesOf(eye, true, West, SouthWest, NorthWest, SouthEast, NorthEast),
                Is.EqualTo(new Color(0f, WallLight.Corner, 1f, WallLight.Corner)));
        }
    }

    [Test]
    public void EveryCornerCountsWhereFourRoomsMeet() {
        foreach (var eye in Eyes) {
            Assert.That(SidesOf(eye, true, SouthWest, SouthEast, NorthWest, NorthEast),
                Is.EqualTo(new Color(WallLight.Corner, WallLight.Corner, WallLight.Corner, WallLight.Corner)));
        }
    }

    [Test]
    public void SideAndOppositeCornerBothCount() {
        // Each corner shares a channel with a side: the south-west with the south, the south-east with the north
        Assert.That(SidesOf(new(5.5f, 9.5f), true, North, SouthWest), Is.EqualTo(new Color(WallLight.Corner, 1f, 0f, 0f)));
        Assert.That(SidesOf(new(5.5f, 9.5f), true, North, SouthEast), Is.EqualTo(new Color(0f, 1 + WallLight.Corner, 0f, 0f)));
    }

    [Test]
    public void WallInsideOtherWallsHasNoLight() {
        Assert.That(SidesOf(new(5.5f, 2.5f), true), Is.EqualTo(new Color(0f, 0f, 0f, 0f)));
        Assert.That(SidesOf(new(5.5f, 2.5f), false), Is.EqualTo(new Color(0f, 0f, 0f, 0f)));
    }

    [Test]
    public void NormalSightFavorsTheSideFacingTheEye() {
        // Through a window, say, both sides are seen
        Assert.That(SidesOf(new(2.5f, 2.5f), false, West, East), Is.EqualTo(new Color(0f, 0f, 1f, 0.02f)));
        Assert.That(SidesOf(new(8.5f, 2.5f), false, West, East), Is.EqualTo(new Color(0f, 0f, 0.02f, 1f)));
    }

    [Test]
    public void NormalSightNeverShowsLightFromASideThatIsNotSeen() {
        Assert.That(SidesOf(new(5.5f, 2.5f), false, South), Is.EqualTo(new Color(1f, 0f, 0f, 0f)));
        Assert.That(SidesOf(new(5.5f, 2.5f), false, South, NorthWest), Is.EqualTo(new Color(1f, 0f, 0f, 0f)));
    }

    [Test]
    public void NormalSightUsesTheNearestCornerWhenNoSideIsSeen() {
        Assert.That(SidesOf(new(2.5f, 2.5f), false, SouthWest, NorthEast), Is.EqualTo(new Color(WallLight.Corner, 0f, 0f, 0f)));
        Assert.That(SidesOf(new(8.5f, 8.5f), false, SouthWest, NorthEast), Is.EqualTo(new Color(0f, 0f, 0f, WallLight.Corner)));
    }
}
