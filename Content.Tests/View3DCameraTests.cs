using System;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamClient.Rendering.View3D;
using OpenDreamShared.Dream;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// Where the 3D view's camera shows things, and the way back from the screen to the ground
/// </summary>
[TestFixture]
public sealed class View3DCameraTests {
    private static readonly Box2 View = new(100, 50, 115, 65); // 15x15 tiles, around 107.5, 57.5
    private static readonly Vector2i TargetSize = new(480, 480);

    private static View3DCamera Look(int heading, float tilt = 40, float framing = 0.5f, float distance = 20) {
        var camera = new View3DCamera();
        camera.TurnTowards(heading, 0);
        camera.SetUp(View, 32, tilt, distance, framing);
        return camera;
    }

    private static void AssertNear(Vector2 actual, Vector2 expected, string? message = null) {
        Assert.That(Vector2.Distance(actual, expected), Is.LessThan(0.001f), $"{message} {actual} should be {expected}");
    }

    [Test]
    public void LookingStraightDownIsThe2DView() {
        var camera = Look(0, tilt: 0);

        foreach (var point in new[] { View.Center, View.BottomLeft, View.TopRight, new Vector2(103.25f, 61.5f) }) {
            Assert.That(camera.Project(new Vector3(point, 0), out var shown, out var scale), Is.True);
            AssertNear(shown, point);
            Assert.That(scale, Is.EqualTo(1).Within(0.001f));
        }
    }

    [Test]
    public void ScreenToGroundUndoesProject([Range(0, 3)] int heading, [Values(0f, 40f, 65f)] float tilt,
        [Values(0.4f, 0.55f)] float framing) {
        var camera = Look(heading, tilt, framing);

        foreach (var offset in new Vector2[] { new(0, 0), new(3, 1), new(-5, 2), new(0.5f, -4), new(2, 5) }) {
            var ground = View.Center + offset;
            Assert.That(camera.Project(new Vector3(ground, 0), out var shown, out _), Is.True);
            AssertNear(camera.ScreenToGround(shown)!.Value, ground);
        }
    }

    [Test]
    public void RaisedPointShowsWhereTheGroundBehindItDoes([Range(0, 3)] int heading) {
        var camera = Look(heading);
        var ground = View.Center + new Vector2(2, 3);

        camera.Project(new Vector3(ground, 0), out var onGround, out _);
        camera.Project(new Vector3(camera.RaiseTo(0.45f, ground), 0.45f), out var raised, out _);
        AssertNear(raised, onGround);
    }

    [TestCase(0, 0, 1)]
    [TestCase(1, 1, 0)]
    [TestCase(2, 0, -1)]
    [TestCase(3, -1, 0)]
    public void WhatsAheadIsHigherUpSmallerAndDrawnFirst(int heading, int x, int y) {
        var camera = Look(heading);
        var ahead = View.Center + new Vector2(x, y) * 4;
        var right = View.Center + new Vector2(y, -x) * 4;

        camera.Project(new Vector3(ahead, 0), out var aheadShown, out var aheadScale);
        camera.Project(new Vector3(right, 0), out var rightShown, out _);
        Assert.Multiple(() => {
            Assert.That(camera.Quarter, Is.EqualTo(heading));
            Assert.That(aheadShown.X, Is.EqualTo(View.Center.X).Within(0.001f));
            Assert.That(aheadShown.Y, Is.GreaterThan(View.Center.Y));
            Assert.That(aheadScale, Is.LessThan(1));
            Assert.That(rightShown.X, Is.GreaterThan(View.Center.X));
            Assert.That(camera.DepthOf(ahead), Is.GreaterThan(camera.DepthOf(View.Center)));
            Assert.That(camera.LateralOf(right), Is.EqualTo(4).Within(0.001f));
            Assert.That(camera.LateralOf(ahead), Is.EqualTo(0).Within(0.001f));
        });
    }

    [Test]
    public void FramingPutsThePlayerThatFarUpTheView([Values(0.3f, 0.5f, 0.7f)] float framing) {
        var camera = Look(1, framing: framing);

        camera.Project(new Vector3(View.Center, 0), out var player, out _);
        AssertNear(player, new Vector2(View.Center.X, View.Bottom + View.Height * framing));
    }

    [Test]
    public void NoGroundShowsAboveTheHorizon() {
        var camera = Look(0, tilt: 75, distance: 3);

        Assert.That(camera.ScreenToGround(View.Center + new Vector2(0, 7)), Is.Null);
        Assert.That(camera.Project(new Vector3(camera.GroundPosition - camera.Forward * 50, 0), out _, out _), Is.False, "Behind the camera");
        Assert.That(camera.TileRange(new ViewRange(15, 15)), Is.EqualTo(new ViewRange(49, 49)), "As far as there are tiles");
    }

    [Test]
    public void SeesAllTheGroundOnScreen([Range(0, 3)] int heading) {
        var camera = Look(heading, framing: 0.55f);
        var range = camera.TileRange(new ViewRange(15, 15));

        Assert.That(range, Is.EqualTo(Look(0, framing: 0.55f).TileRange(new ViewRange(15, 15))), "Whichever way it looks");
        foreach (var corner in new[] { View.BottomLeft, View.BottomRight, View.TopLeft, View.TopRight }) {
            var offset = Vector2.Abs(camera.ScreenToGround(corner)!.Value - View.Center);
            Assert.That(Math.Max(offset.X, offset.Y), Is.LessThan(range.CenterX));
        }
    }

    [Test]
    public void TurnsTheShortWayRound() {
        var camera = Look(0);

        camera.TurnTowards(3, 0.05f);
        camera.SetUp(View, 32, 40, 20, 0.5f);
        Assert.That(camera.Forward.X, Is.LessThan(0), "West of north");
        Assert.That(camera.Forward.Y, Is.GreaterThan(0), "Not there yet");

        for (var i = 0; i < 100; i++)
            camera.TurnTowards(3, 0.05f);
        camera.SetUp(View, 32, 40, 20, 0.5f);
        AssertNear(camera.Forward, new Vector2(-1, 0));

        camera.ForgetHeading();
        camera.TurnTowards(5, 0);
        camera.SetUp(View, 32, 40, 20, 0.5f);
        AssertNear(camera.Forward, new Vector2(1, 0), "Straight there");
    }

    [Test]
    public void RenderTargetPixelsGoDownFromTheTopLeft() {
        var camera = Look(0);

        AssertNear(camera.MapToTarget(View.TopLeft, TargetSize), Vector2.Zero);
        AssertNear(camera.MapToTarget(View.BottomRight, TargetSize), TargetSize);
        AssertNear(camera.TargetToMap(camera.MapToTarget(new Vector2(104.5f, 53), TargetSize), TargetSize), new Vector2(104.5f, 53));
    }
}
