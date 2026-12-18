using System;
using NUnit.Framework;
using OpenDreamClient.Interface.Controls;

namespace Content.Tests;

/// <summary>
/// Which links in browser controls reach the game. Only the game's own pages may call it.
/// </summary>
[TestFixture, TestOf(typeof(BrowserLinks))]
public sealed class BrowserLinksTests {
    private const string GamePage = "http://127.0.0.1/browse_window_1.html";
    private const string Website = "https://wiki.example/index.php?title=A";

    [TestCase(GamePage, GamePage + "?src=[0x1];a=b", BrowserLinks.Action.CallGame)]
    [TestCase(GamePage, "byond://?src=[0x1];a=b", BrowserLinks.Action.CallGame)]
    [TestCase(GamePage, "byond://winset?command=.quit", BrowserLinks.Action.CallGame)]
    [TestCase(GamePage, "http://127.0.0.1/browse_window_2.html", BrowserLinks.Action.Load)]
    [TestCase(GamePage, Website, BrowserLinks.Action.Load)]
    // A website of the same path as the game's page
    [TestCase(GamePage, "http://wiki.example/browse_window_1.html?a=b", BrowserLinks.Action.Load)]
    [TestCase(Website, "https://wiki.example/index.php?title=B", BrowserLinks.Action.Load)]
    [TestCase(Website, GamePage, BrowserLinks.Action.Load)] // What browse() does
    [TestCase(Website, "http://127.0.0.1/index.php?src=[0x1]", BrowserLinks.Action.Ignore)]
    [TestCase(Website, "byond://?src=[0x1];a=b", BrowserLinks.Action.Ignore)]
    [TestCase(Website, "byond://winset?command=.quit", BrowserLinks.Action.Ignore)]
    public void OnlyTheGamesPagesCallTheGame(string page, string link, BrowserLinks.Action action) {
        Assert.That(BrowserLinks.GetAction(new Uri(page), new Uri(link), isRedirect: false), Is.EqualTo(action));
    }

    // A game's page is still the one that's open while the website it opens redirects elsewhere
    [TestCase("byond://winset?command=.quit", BrowserLinks.Action.Ignore)]
    [TestCase(GamePage + "?src=[0x1]", BrowserLinks.Action.Ignore)]
    [TestCase("https://wiki.example/index.php?title=B", BrowserLinks.Action.Load)]
    public void WebsitesRedirectsDontCallTheGame(string link, BrowserLinks.Action action) {
        Assert.That(BrowserLinks.GetAction(new Uri(GamePage), new Uri(link), isRedirect: true), Is.EqualTo(action));
    }
}
