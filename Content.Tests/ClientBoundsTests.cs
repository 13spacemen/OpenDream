using NUnit.Framework;
using OpenDreamRuntime.Map;
using OpenDreamShared.Dream;

namespace Content.Tests;

/// <summary>
/// client.bounds. The numbers are what BYOND 516.1689 gave a client on a 40x30 map of 32x32 icons, less 1 for x and y:
/// DM counts pixels from 1.
/// </summary>
[TestFixture]
public sealed class ClientBoundsTests {
    [TestCase("15x15", 20, 15, 1, 384, 224, 480, 480)]
    [TestCase("15x15", 1, 1, 1, -224, -224, 480, 480)] // Past the edge of the map
    [TestCase("15x15", 40, 30, 2, 1024, 704, 480, 480)]
    [TestCase("17x11", 20, 15, 1, 352, 288, 544, 352)]
    [TestCase("16x10", 20, 15, 1, 352, 288, 512, 320)]
    public void ViewBox(string view, int x, int y, int z, int left, int bottom, int width, int height) {
        var box = DreamBounds.GetViewBox(new ViewRange(view), (x, y, z), 32);

        Assert.That(box, Is.EqualTo(new DreamBounds.Box(left, bottom, width, height, z)));
    }
}
