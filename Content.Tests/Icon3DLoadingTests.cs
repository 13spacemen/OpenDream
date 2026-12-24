using System.IO;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Resources.ResourceTypes;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.UnitTesting;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Png.Chunks;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Tests;

/// <summary>
/// Reading 3D textures (<see cref="Icon3DResource"/>) from a DMI
/// </summary>
[TestFixture]
public sealed class Icon3DLoadingTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    /// <summary>
    /// A DMI with one opaque frame in each state
    /// </summary>
    private static byte[] MakeDMI(int width, int height, params string[] states) {
        using var image = new Image<Rgba32>(width * states.Length, height, new Rgba32(255, 255, 255));
        var description = $"# BEGIN DMI\nversion = 4.0\n\twidth = {width}\n\theight = {height}\n";
        foreach (var state in states)
            description += $"state = \"{state}\"\n\tdirs = 1\n\tframes = 1\n";

        image.Metadata.GetPngMetadata().TextData.Add(new PngTextData("Description", description + "# END DMI\n", "", ""));
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    [Test]
    public void DoorsAreMarked() {
        var icon = new Icon3DResource(1, MakeDMI(32, 32, "blast front", "blast top", "blast door", "crate front", "door front"));

        Assert.Multiple(() => {
            Assert.That(icon.IsDoor("blast"));
            Assert.That(icon.IsDoor("crate"), Is.False);
            Assert.That(icon.IsDoor("door"), Is.False, "Only its name");
            Assert.That(icon.IsFixed("blast"), Is.False);
            Assert.That(icon.GetParts("blast"), Has.Count.EqualTo(1), "The mark isn't a box");
        });

        icon.UpdateData(MakeDMI(32, 32, "blast front"));
        Assert.That(icon.IsDoor("blast"), Is.False, "Loaded again without the mark");
    }

    [Test]
    public void ModelsCanBeTallerThanATile() {
        var icon = new Icon3DResource(1, MakeDMI(32, 40, "blast front", "blast side"));
        var box = icon.GetParts("blast")![0];

        Assert.That(icon.IconSize, Is.EqualTo(new Vector2i(32, 40)));
        Assert.That((box.Bottom, box.Top), Is.EqualTo((0f, 40f)));
        Assert.That(box.Footprint, Is.EqualTo(new Box2(0, 0, 32, 32)), "Still a tile deep");
    }
}
