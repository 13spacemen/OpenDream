using NUnit.Framework;
using OpenDreamClient.Interface.Controls;

namespace Content.Tests;

/// <summary>
/// The script that draws drop-down lists has to reach every page, ahead of the page's own content.
/// What it does there takes a browser to test.
/// </summary>
[TestFixture, TestOf(typeof(BrowserDropDowns))]
public sealed class BrowserDropDownsTests {
    private const string Content = "<select><option>a</option></select>";

    [TestCase("<!DOCTYPE html><html><head><title>a</title></head><body>" + Content + "</body></html>", "<head>")]
    [TestCase("<HTML><HEAD lang='en'>" + Content, "<HEAD lang='en'>")]
    [TestCase("<html>" + Content, "<html>")]
    [TestCase("<!DOCTYPE html>" + Content, "<!DOCTYPE html>")] // The doctype has to stay first, or the page is in quirks mode
    [TestCase(Content, "")]
    public void PagesGetTheScript(string html, string before) {
        var page = ControlBrowser.AddScripts(html, "<script>first</script>");

        Assert.Multiple(() => {
            Assert.That(page, Does.StartWith(html[..(html.IndexOf(before) + before.Length)] + "<script>first</script>"));
            Assert.That(page, Does.Contain(BrowserDropDowns.PageScript));
            Assert.That(page.IndexOf(BrowserDropDowns.PageScript), Is.LessThan(page.IndexOf(Content)));
            Assert.That(page.Replace(BrowserDropDowns.PageScript, ""), Does.EndWith(html[(html.IndexOf(before) + before.Length)..]));
        });
    }

    /// <summary>The engine draws the letters of see-through pages too pale</summary>
    [Test]
    public void PagesGetABackground() {
        Assert.That(ControlBrowser.AddScripts(Content, ""), Does.Contain("root.style.backgroundColor = '#fff'"));
    }

    // Only the end may close the script element, and losing focus has to reach what listens for it
    [Test]
    public void TheScriptIsWhole() {
        const string script = BrowserDropDowns.PageScript;

        Assert.Multiple(() => {
            Assert.That(script, Does.StartWith("<script>").And.EndsWith("</script>"));
            Assert.That(script.IndexOf("</script>"), Is.EqualTo(script.Length - "</script>".Length));
            Assert.That(script, Does.Contain("addEventListener('opendream-unfocus'"));
            Assert.That(BrowserDropDowns.CloseScript, Does.Contain("Event('opendream-unfocus')"));
        });
    }
}
