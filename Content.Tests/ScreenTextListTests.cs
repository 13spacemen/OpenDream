using System.Linq;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// Which maptext is drawn over the finished view, and in what order (<see cref="ScreenTextList"/>)
/// </summary>
[TestFixture]
public sealed class ScreenTextListTests {
    [Test]
    public void TheOneOnTopIsDrawnLast() {
        var texts = new ScreenTextList();

        // Found from the top down
        texts.AddBelow(Text("newest"));
        texts.AddBelow(Text("older"));
        texts.AddBelow(Text("oldest"));

        Assert.That(texts.Count, Is.EqualTo(3));
        Assert.That(texts.BottomUp().Select(text => text.Maptext), Is.EqualTo(new[] { "oldest", "older", "newest" }));
    }

    [Test]
    public void OnlyWhatOverlapsCovers() {
        var texts = new ScreenTextList();
        var slot = new Box2(32, 32, 64, 64);

        Assert.That(texts.IsCovered(slot), Is.False);

        // The slots around it
        texts.AddInFront(new Box2(0, 32, 32, 64));
        texts.AddInFront(new Box2(64, 32, 96, 64));
        texts.AddInFront(new Box2(32, 0, 64, 32));
        texts.AddInFront(new Box2(32, 64, 64, 96));
        Assert.That(texts.IsCovered(slot), Is.False);

        texts.AddInFront(new Box2(63, 63, 95, 95));
        Assert.That(texts.IsCovered(slot), Is.True);
    }

    [Test]
    public void ClearForgetsTheLastFrame() {
        var texts = new ScreenTextList();
        texts.AddBelow(Text("text"));
        texts.AddInFront(new Box2(0, 0, 32, 32));

        texts.Clear();

        Assert.That(texts.Count, Is.Zero);
        Assert.That(texts.BottomUp(), Is.Empty);
        Assert.That(texts.IsCovered(new Box2(0, 0, 32, 32)), Is.False);
    }

    private static ScreenTextList.Entry Text(string maptext) {
        return new ScreenTextList.Entry(maptext, new Vector2i(96, 32), default, Vector2.Zero, Color.White);
    }
}
