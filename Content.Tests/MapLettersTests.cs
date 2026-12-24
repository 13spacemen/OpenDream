using System;
using System.Linq;
using Lidgren.Network;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;
using Robust.Shared.Maths;
using Robust.Shared.Serialization;

namespace Content.Tests;

/// <summary>
/// The letters of the map's text mode, as BYOND 516.1689 shows them
/// </summary>
[TestFixture]
public sealed class MapLettersTests {
    [TestCase("E", "E:C0C0C0")]
    [TestCase("<b>E</b>", "E:C0C0C0")]
    [TestCase("<font color=red size=7 face=Arial>E</font>", "E:FF0000")]
    [TestCase("<span style='color:blue;background-color:red'>E</span>", "E:0000FF")]
    [TestCase("<font color=green>E</font>", "E:00C000")]
    [TestCase("ab<font color=lime>c</font>d", "a:C0C0C0 b:C0C0C0 c:00FF00 d:C0C0C0")]
    [TestCase("&lt;", "<:C0C0C0")]
    [TestCase(" ", " :C0C0C0")]
    public void Letters(string text, string expected) {
        var letters = MapLetters.ParseText(text).Select(letter => $"{letter.Letter}:{letter.Color.ToHexNoAlpha()[1..]}");
        Assert.That(string.Join(' ', letters), Is.EqualTo(expected));
    }

    [Test]
    public void HighestLayerShows() {
        var letters = new MapLetters();

        letters.Add((0, 0), "a", layer: 2, atom: 5, part: 1);
        Assert.That(Shown(), Is.EqualTo("a"));
        letters.Add((0, 0), "b", layer: 3, atom: 0, part: 0);
        letters.Add((0, 0), "c", layer: 2, atom: 9, part: 0);
        Assert.That(Shown(), Is.EqualTo("b"));

        // Without a text it's as if it isn't there, but a space covers what's below
        letters.Add((0, 0), "", layer: 9, atom: 9, part: 0);
        letters.Add((0, 0), null, layer: 9, atom: 9, part: 0);
        Assert.That(Shown(), Is.EqualTo("b"));
        letters.Add((0, 0), " ", layer: 4, atom: 0, part: 0);
        Assert.That(Shown(), Is.EqualTo(" "));

        // An overlay on the same layer as its atom, in any order
        letters.Add((0, 0), "o", layer: 5, atom: 1, part: 2);
        letters.Add((0, 0), "p", layer: 5, atom: 1, part: 1);
        Assert.That(Shown(), Is.EqualTo("o"));

        letters.Add((1, 0), "x", layer: 1, atom: 1, part: 1);
        Assert.That(letters.GetLetters(TimeSpan.Zero).Count(), Is.EqualTo(2));
        letters.Clear();
        Assert.That(letters.GetLetters(TimeSpan.Zero), Is.Empty);

        string Shown() => letters.GetLetters(TimeSpan.Zero).Single().Letter.ToString();
    }

    [Test, Description("Several letters take turns, a tenth of a second each")]
    public void TakesTurns() {
        var letters = new MapLetters();
        letters.Add((0, 0), "abc", 1, 1, 1);

        var shown = Enumerable.Range(0, 8).Select(i => letters.GetLetters(TimeSpan.FromSeconds(i * 0.05 + 0.01)).Single().Letter.ToString());
        Assert.That(string.Concat(shown), Is.EqualTo("aabbccaa"));
    }

    [TestCase("E")]
    [TestCase("<font color=red>E</font>")]
    [TestCase(null)]
    public void TextIsSent(string? text) {
        var mutable = MutableAppearance.Get();
        mutable.Name = "thing";
        mutable.Text = text;
        var appearance = new ImmutableAppearance(mutable, null);
        appearance.MarkRegistered(7);
        GC.SuppressFinalize(appearance); // There's no appearance system to remove it from

        var serializer = new Mock<IRobustSerializer>().Object;
        var buffer = new NetBuffer();
        appearance.WriteToBuffer(buffer, serializer);
        buffer.Position = 0;

        var received = new ImmutableAppearance(buffer, serializer);
        GC.SuppressFinalize(received);
        Assert.That(received.Text, Is.EqualTo(text));
        Assert.That(received.Name, Is.EqualTo("thing"));
        Assert.That(received, Is.EqualTo(appearance));
        Assert.That(received.ToMutable().Text, Is.EqualTo(text));

        mutable.Text = "other";
        Assert.That(new ImmutableAppearance(mutable, null), Is.Not.EqualTo(appearance));
    }
}
