using NUnit.Framework;
using OpenDreamRuntime.Resources;

namespace Content.Tests;

/// <summary>
/// output() sends an HTML file to a browser as its page. Any other file is sent by its name.
/// </summary>
[TestFixture]
public sealed class OutputPageTests {
    [TestCase("code/modules/credits/credits.html", true)]
    [TestCase("PAGE.HTM", true)]
    [TestCase("icons/page.html.png", false)]
    [TestCase("html", false)]
    [TestCase(null, false)]
    public void IsHtml(string? resourcePath, bool expected) {
        Assert.That(new DreamResource(1, null, resourcePath).IsHtml, Is.EqualTo(expected));
    }
}
