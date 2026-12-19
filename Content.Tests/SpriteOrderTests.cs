using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using Robust.Shared.GameObjects;

namespace Content.Tests;

/// <summary>
/// The order of what's drawn on one atom (<see cref="RendererMetaData.CompareTo"/>)
/// </summary>
[TestFixture]
public sealed class SpriteOrderTests {
    private readonly Dictionary<RendererMetaData, string> _names = new();
    private int _tieBreaker;

    [SetUp]
    public void SetUp() {
        _names.Clear();
        _tieBreaker = 0;
    }

    [Test]
    public void OverlaysStayWithTheClothingTheyAreOn() {
        var human = Add("human", null, AttachedOrder.Itself);
        Add("shadow", human, AttachedOrder.Underlay, -1);

        // As vgstation13 adds them: in any order, with layers that sort them
        var suit = Add("suit", human, AttachedOrder.Overlay, -15);
        Add("suit lining", suit, AttachedOrder.Underlay, -1);
        Add("suit dye", suit, AttachedOrder.Overlay, -1);
        Add("suit blood", suit, AttachedOrder.Overlay, -1);
        var uniform = Add("uniform", human, AttachedOrder.Overlay, -20);
        Add("uniform lining", uniform, AttachedOrder.Underlay, -30);
        var dyes = Add("uniform dyes", uniform, AttachedOrder.Overlay, -1);
        Add("uniform top", dyes, AttachedOrder.Overlay, -1);
        Add("uniform belt", dyes, AttachedOrder.Overlay, -1);
        Add("uniform tie", uniform, AttachedOrder.Overlay, -2);
        var hand = Add("hand", human, AttachedOrder.Overlay, -2);
        Add("hand dye", hand, AttachedOrder.Overlay, -1);
        var body = Add("body", human, AttachedOrder.Overlay, -29);
        Add("eyes", body, AttachedOrder.Overlay, -1);
        Add("health bar", human, AttachedOrder.Overlay, -1);
        Add("same layer as the human", human, AttachedOrder.Overlay);
        var held = Add("vis_contents", human, AttachedOrder.VisContent);
        Add("vis_contents overlay", held, AttachedOrder.Overlay, -25);
        Add("maptext", human, AttachedOrder.Maptext);

        AssertOrder(
            "shadow", "human", "body", "eyes", "uniform lining", "uniform", "uniform tie", "uniform dyes", "uniform top", "uniform belt",
            "suit lining", "suit", "suit dye", "suit blood", "hand", "hand dye", "health bar", "same layer as the human",
            "vis_contents", "vis_contents overlay", "maptext");
    }

    [Test]
    public void OverlaysWithALayerOfTheirOwnLeaveWhatTheyAreOn() {
        var human = Add("human", null, AttachedOrder.Itself);
        var uniform = Add("uniform", human, AttachedOrder.Overlay, -20);
        var glow = Add("glow", uniform, AttachedOrder.Overlay);
        glow.Layer = 10;
        Add("glow dye", glow, AttachedOrder.Overlay, -1);
        var suit = Add("suit", human, AttachedOrder.Overlay, -15);
        Add("suit blood", suit, AttachedOrder.Overlay, -1);
        var below = Add("below", suit, AttachedOrder.Overlay);
        below.Layer = 1;

        AssertOrder("below", "human", "uniform", "suit", "suit blood", "glow", "glow dye");
    }

    private RendererMetaData Add(string name, RendererMetaData? parent, AttachedOrder order, float floatLayer = 0) {
        var sprite = new RendererMetaData {
            Uid = new EntityUid(1), RootUid = new EntityUid(1), Layer = parent?.Layer ?? 4, TieBreaker = _tieBreaker++
        };

        if (parent != null)
            sprite.AttachTo(parent, order, floatLayer);
        _names.Add(sprite, name);
        return sprite;
    }

    private void AssertOrder(params string[] expected) {
        var random = new Random(39989);
        var sprites = _names.Keys.ToArray();

        for (var i = 0; i < 500; i++) {
            random.Shuffle(sprites);
            var sorted = new List<RendererMetaData>(sprites);
            sorted.Sort();
            Assert.That(sorted.Select(sprite => _names[sprite]), Is.EqualTo(expected));
        }

        foreach (var a in sprites) {
            foreach (var b in sprites)
                Assert.That(Math.Sign(a.CompareTo(b)), Is.EqualTo(-Math.Sign(b.CompareTo(a))));
        }
    }
}
