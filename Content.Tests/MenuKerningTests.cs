using System.IO;
using NUnit.Framework;
using OpenDreamClient.Interface;

namespace Content.Tests;

/// <summary>
/// Which letters are closer together in menus, as in Windows
/// </summary>
[TestFixture]
public sealed class MenuKerningTests {
    [TestCase("Text", "T|ext")]
    [TestCase("Toggle OOC", "T|oggle OOC")]
    [TestCase("WASD to move, T to talk", "WASD to move, T to talk")]
    [TestCase("AVA", "A|V|A")]
    [TestCase("T", "T")]
    [TestCase("", "")]
    public void Kerning(string text, string expected) {
        var directory = TestContext.CurrentContext.TestDirectory;
        while (!Directory.Exists(Path.Combine(directory, "Resources", "Fonts", "SegoeUI")))
            directory = Path.GetDirectoryName(directory)!;

        var kerning = WindowsFont.LoadKerning(File.ReadAllText(Path.Combine(directory, "Resources", "Fonts", "SegoeUI", "kerning.txt")));
        Assert.That(WindowsFont.Kern(text, kerning), Is.EqualTo(expected.Replace('|', PixelLetters.Kern)));
    }
}
