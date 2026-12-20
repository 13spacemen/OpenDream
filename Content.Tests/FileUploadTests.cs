using NUnit.Framework;
using OpenDreamShared.Dream;

namespace Content.Tests;

[TestFixture]
public sealed class FileUploadTests {
    [TestCase("song.ogg", "song.ogg")]
    [TestCase("Café & friends (2).ogg", "Café & friends (2).ogg")]
    [TestCase("/home/me/song.ogg", "song.ogg")]
    [TestCase("C:\\music\\song.ogg", "song.ogg")]
    [TestCase("C:song.ogg", "song.ogg")]
    [TestCase("../../config/", "")]
    [TestCase("<b>a</b>.ogg", "b_.ogg")]
    [TestCase("<img src=x>.ogg", "_img src=x_.ogg")]
    [TestCase("a\r\nb\tc\0\u0085.ogg", "a__b_c__.ogg")]
    [TestCase("\"a\"|b?*.ogg", "_a__b__.ogg")]
    public void SafeNames(string name, string expected) {
        Assert.That(FileUpload.GetSafeName(name), Is.EqualTo(expected));
    }
}
