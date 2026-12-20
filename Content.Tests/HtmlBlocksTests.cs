using NUnit.Framework;
using OpenDreamClient.Interface.Html;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// An output control draws a &lt;div&gt; with a background as a shaded row, as space2003's welcome message has them
/// </summary>
[TestFixture]
public sealed class HtmlBlocksTests {
    [Test]
    public void TextWithoutShadedDivsIsOnePart() {
        Assert.That(HtmlBlocks.Split("<b>hi</b>"), Is.EqualTo(new[] { ("<b>hi</b>", (Color?)null) }));
        Assert.That(HtmlBlocks.Split("<div>a</div><div class='x'>b</div>"), Is.EqualTo(new[] { ("<div>a</div><div class='x'>b</div>", (Color?)null) }));
    }

    [Test]
    public void EachShadedDivIsAPartWithTheTagsAroundIt() {
        var parts = HtmlBlocks.Split("<font color=blue><B><div style='background:#ffffff'>one</div>\n<div style=\"background-color: #e8e8e8\"><a href='?x'>two</a></div></B>");

        Assert.That(parts, Is.EqualTo(new[] {
            ("<font color=blue><B>one", (Color?)Color.FromHex("#ffffff")),
            ("<font color=blue><B><a href='?x'>two</a>", Color.FromHex("#e8e8e8"))
        }));
    }

    [Test]
    public void TextBetweenDivsIsKept() {
        var parts = HtmlBlocks.Split("before<div style='background:red'>in <div>inner</div></div>after");

        Assert.That(parts, Is.EqualTo(new[] {
            ("before", (Color?)null),
            ("in <div>inner</div>", Color.Red),
            ("after", null)
        }));
    }
}
