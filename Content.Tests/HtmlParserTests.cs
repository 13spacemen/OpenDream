using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Html;
using OpenDreamShared.Dream;
using Robust.Shared.IoC;
using Robust.Shared.Utility;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// HTML with mistakes in it reads as in a browser: no text is lost, and nothing a player writes can break the message it's in
/// </summary>
[TestFixture]
public sealed class HtmlParserTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    private static string Parse(string html) {
        var message = new FormattedMessage();
        HtmlParser.Parse(html, message);

        return string.Concat(message.Select(node =>
            node.Name == null ? node.Value.StringValue : node.Closing ? $"[/{node.Name}]" : $"[{node.Name}]"));
    }

    // A PM between two others, as vgstation13 shows it to admins. Everything after </B> was lost.
    [TestCase("<B><span class='notice'>PM: a->b:</B> <span class='notice'>hi</span></span>", "[b][span]PM: a->b:[/span][/b] [span]hi[/span]")]
    [TestCase("<b>a<i>b</b>c</i>d", "[b]a[i]b[/i][/b]cd")]
    [TestCase("a</b>b", "ab")]
    [TestCase("<b>a</span>b</b>c", "[b]ab[/b]c")]
    [TestCase("<b>a</br>b</b>", "[b]a\nb[/b]")]
    [TestCase("<b>a</ b>b", "[b]a[/b]b")]
    [TestCase("<b>a</>b</b>", "[b]ab[/b]")]
    [TestCase("<b><i>a</b></i>b<i>c</i>d", "[b][i]a[/i][/b]b[i]c[/i]d")]
    [TestCase("<i><b><i>a</b></i>b</i>c", "[i][b][i]a[/i][/b][/i]bc")]
    [TestCase("<b>a<i>b", "[b]a[i]b[/i][/b]")]
    public void ClosingTagsInTheWrongOrder(string html, string expected) {
        Assert.That(Parse(html), Is.EqualTo(expected));
    }

    [TestCase("a<>b")]
    [TestCase("a< >b")]
    [TestCase("a <3 b")]
    [TestCase("a<")]
    [TestCase("a</")]
    public void LessThanWithoutATagIsText(string html) {
        Assert.That(Parse($"<b>{html}"), Is.EqualTo($"[b]{html}[/b]"));
    }

    [TestCase("a<!-- <b> -->b", "ab")]
    [TestCase("a<!--<b>-->b", "ab")]
    [TestCase("a<!DOCTYPE html>b", "ab")]
    [TestCase("a<!>b", "ab")]
    [TestCase("<b>a<!-- b", "[b]a[/b]")]
    [TestCase("<b>a<i", "[b]a[/b]")]
    public void CommentsAndUnfinishedTags(string html, string expected) {
        Assert.That(Parse(html), Is.EqualTo(expected));
    }

    /// <summary>Looking through all the open tags for every closing tag took 40 seconds</summary>
    [TestCase("<b>", "</i>")]
    [TestCase("<b>", "</b>")]
    [TestCase("&", "<")]
    public void LongTextsTakeLittleTime(string first, string second) {
        var html = new StringBuilder().Insert(0, first, 100000).Insert(first.Length * 100000, second, 100000).ToString();
        var time = Stopwatch.StartNew();

        HtmlParser.Parse(html, new FormattedMessage());

        Assert.That(time.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
    }

    [Test]
    public void AnythingLeavesTheTagsAroundItAlone() {
        string[] pieces = ["<", ">", "/", "!", "--", "=", "'", "\"", "&", ";", "#", " ", "\n", "b", "span", "br", "<b>", "</b>", "<span class='a'>",
            "</span>", "<font size=3 color=red>", "</font>", "<br/>", "<!--", "-->", "&lt;", StringFormatting.Icon.ToString()];
        var random = new Random(40010);

        for (var i = 0; i < 20000; i++) {
            var html = new StringBuilder();
            for (var count = random.Next(1, 12); count > 0; count--)
                html.Append(pieces[random.Next(pieces.Length)]);

            var message = new FormattedMessage();
            message.PushTag(new MarkupNode("outer", null, null));
            Assert.DoesNotThrow(() => HtmlParser.Parse(html.ToString(), message), html.ToString());
            message.Pop();

            var depth = 0;
            foreach (var node in message.Where(node => node.Name != null)) {
                if (node.Name == "outer")
                    Assert.That(depth, Is.EqualTo(node.Closing ? 1 : 0), html.ToString());
                depth += node.Closing ? -1 : 1;
            }

            Assert.That(depth, Is.Zero, html.ToString());
            Assert.That(message.Nodes[^1].Name, Is.EqualTo("outer"), html.ToString());
        }
    }
}
