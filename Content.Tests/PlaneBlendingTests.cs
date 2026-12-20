using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;

namespace Content.Tests;

[TestFixture]
public sealed class PlaneBlendingTests {
    /// <summary>
    /// Without a plane master, sprites with such a blend mode change what's on the planes below
    /// </summary>
    [TestCase(BlendMode.Default, false)]
    [TestCase(BlendMode.Overlay, false)]
    [TestCase(BlendMode.InsertOverlay, false)] // Drawn like BLEND_OVERLAY outside of a KEEP_TOGETHER group
    [TestCase(BlendMode.Add, true)]
    [TestCase(BlendMode.Subtract, true)]
    [TestCase(BlendMode.Multiply, true)]
    public void BlendsWithScene(BlendMode blendMode, bool blends) {
        var plane = MakePlane(BlendMode.Overlay, blendMode);
        Assert.That(plane.BlendsWithScene, Is.EqualTo(blends));

        // A plane master draws its plane as a whole, also if it's a BLEND_MULTIPLY one
        plane.Master = new RendererMetaData { BlendMode = BlendMode.Multiply };
        Assert.That(plane.BlendsWithScene, Is.False);

        plane.Master = null;
        plane.Enabled = false;
        Assert.That(plane.BlendsWithScene, Is.False);
    }

    [Test]
    public void SplitsInOrder() {
        var plane = MakePlane(BlendMode.Default, BlendMode.Overlay, BlendMode.Multiply, BlendMode.Add, BlendMode.Overlay, BlendMode.Subtract);

        Assert.That(plane.SplitByBlending().ToArray(), Is.EqualTo(new[] { (0..2, false), (2..4, true), (4..5, false), (5..6, true) }));
        Assert.That(MakePlane().SplitByBlending(), Is.Empty);
    }

    private static DreamPlane MakePlane(params BlendMode[] blendModes) {
        var plane = new DreamPlane(null!);
        plane.Sprites.AddRange(blendModes.Select(blendMode => new RendererMetaData { BlendMode = blendMode }));
        return plane;
    }
}
