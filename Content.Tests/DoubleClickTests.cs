using System;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Input;
using Robust.Shared.Input;

namespace Content.Tests;

[TestFixture]
public sealed class DoubleClickTests {
    private static readonly BoundKeyFunction Left = EngineKeyFunctions.UIClick;
    private static readonly BoundKeyFunction Right = EngineKeyFunctions.UIRightClick;

    [Test]
    public void SecondPressInTime() {
        var clicks = new DoubleClickTracker();

        Assert.That(clicks.Press("card", Vector2.Zero, Left, Time(0)), Is.False);
        Assert.That(clicks.Press("card", new Vector2(2, -2), Left, Time(480)), Is.True);
        Assert.That(clicks.Press("card", Vector2.Zero, Left, Time(600)), Is.False, "The third press starts the next double-click");
        Assert.That(clicks.Press("card", Vector2.Zero, Left, Time(700)), Is.True);
    }

    [Test]
    public void NotTheSameTwice() {
        Assert.That(PressTwice("card", 0, Left, 501), Is.False, "Too late");
        Assert.That(PressTwice("radio", 0, Left, 100), Is.False, "Something else");
        Assert.That(PressTwice("card", 3, Left, 100), Is.False, "Too far");
        Assert.That(PressTwice("card", 0, Right, 100), Is.False, "The other button");
    }

    private static bool PressTwice(string target, float x, BoundKeyFunction button, int milliseconds) {
        var clicks = new DoubleClickTracker();
        clicks.Press("card", Vector2.Zero, Left, Time(0));

        return clicks.Press(target, new Vector2(x, 0), button, Time(milliseconds));
    }

    private static TimeSpan Time(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);
}
