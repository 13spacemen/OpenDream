using System;
using System.Net;
using NUnit.Framework;
using OpenDreamClient.States;

namespace Content.Tests;

/// <summary>
/// When and where a client rejoins a server that went away
/// </summary>
[TestFixture]
public sealed class RejoinTests {
    private const string LaunchAddress = "ss14://game.example.com:1212";

    // The server itself: as players know it, by its address, and by what world.address gives on it
    [TestCase("byond://game.example.com:1212", "203.0.113.5", true)]
    [TestCase("ss14://GAME.example.com", "203.0.113.5", true)]
    [TestCase("byond://203.0.113.5:1212", "::ffff:203.0.113.5", true)]
    [TestCase("byond://127.0.1.1:1212", "203.0.113.5", true)]
    [TestCase("byond://10.0.0.5:1212", "203.0.113.5", true)]
    [TestCase("byond://172.31.0.5:1212", "203.0.113.5", true)]
    [TestCase("byond://192.168.1.5:1212", "203.0.113.5", true)]
    [TestCase("byond://[fe80::1]:1212", "2001:db8::5", true)]
    // Others
    [TestCase("byond://other.example.com:1212", "203.0.113.5", false)]
    [TestCase("byond://game.example.com:1213", "203.0.113.5", false)]
    [TestCase("byond://203.0.113.6:1212", "203.0.113.5", false)]
    [TestCase("byond://172.32.0.5:1212", "203.0.113.5", false)]
    [TestCase("byond://192.168.1.5:1213", "203.0.113.5", false)]
    [TestCase("byond://192.168.1.5:1212", "192.168.1.6", false)] // Two servers on the player's own network
    public void LinkIsToSameServer(string link, string server, bool expected) {
        var endPoint = new IPEndPoint(IPAddress.Parse(server), 1212);

        Assert.That(DreamUserInterfaceStateManager.IsSameServer(new Uri(link), endPoint, LaunchAddress), Is.EqualTo(expected));
    }

    [TestCase("ss14://game.example.com:1313", "http://game.example.com:1313/status")]
    [TestCase("ss14://game.example.com", "http://game.example.com:1212/status")]
    [TestCase("ss14://[2001:db8::5]/", "http://[2001:db8::5]:1212/status")]
    [TestCase("ss14s://example.com/server/", "https://example.com:443/server/status")]
    [TestCase("http://example.com", null)]
    public void StatusUrl(string address, string? expected) {
        Assert.That(ServerProbe.GetStatusUrl(address), Is.EqualTo(expected));
    }

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    [Test]
    public void WaitsForTheNextServer() {
        var server = new ServerReturn(Seconds(100), Seconds(30));

        server.Report(true); // The old one
        Assert.That(server.IsOver(Seconds(105)), Is.False);
        server.Report(false); // Lost
        server.Report(true);
        Assert.That(server.IsOver(Seconds(110)), Is.False);

        server.Report(false);
        server.Report(false);
        Assert.That(server.IsOver(Seconds(150)), Is.False);

        server.Report(true);
        Assert.That(server.IsOver(Seconds(151)), Is.True);
    }

    [Test]
    public void StopsWaitingForAServerThatStays() {
        var server = new ServerReturn(Seconds(100), Seconds(30));

        server.Report(true);
        Assert.That(server.IsOver(Seconds(129)), Is.False);
        Assert.That(server.IsOver(Seconds(130)), Is.True);

        server.Report(false); // It may be going away after all
        Assert.That(server.IsOver(Seconds(131)), Is.False);
    }

    [Test]
    public void StopsWaitingInTheEnd() {
        var gone = new ServerReturn(Seconds(100), Seconds(30));
        gone.Report(true);
        gone.Report(false);
        gone.Report(false);
        Assert.That(gone.IsOver(Seconds(99) + ServerReturn.TimeLimit), Is.False);
        Assert.That(gone.IsOver(Seconds(100) + ServerReturn.TimeLimit), Is.True);
    }

    [Test]
    public void WaitsLessForAServerThatNeverAnswered([Values] bool reports) {
        var unknown = new ServerReturn(Seconds(100), Seconds(30));
        if (reports) { // Or else the browser doesn't work
            unknown.Report(false);
            unknown.Report(false);
        }

        Assert.That(unknown.IsOver(Seconds(99) + ServerReturn.BlindWait), Is.False);
        Assert.That(unknown.IsOver(Seconds(100) + ServerReturn.BlindWait), Is.True);
    }
}
