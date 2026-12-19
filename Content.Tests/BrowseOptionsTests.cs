using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Moq;
using NUnit.Framework;
using OpenDreamRuntime;
using OpenDreamShared.Network.Messages;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// <c>browse()</c> opens its window whatever its options look like
/// </summary>
[TestFixture]
public sealed class BrowseOptionsTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Server;

    private static MsgBrowse Browse(string? options) {
        var sent = new List<NetMessage>();
        var channel = new Mock<INetChannel>();
        channel.Setup(mock => mock.SendMessage(It.IsAny<NetMessage>())).Callback<NetMessage>(sent.Add);
        var session = new Mock<ICommonSession>();
        session.Setup(mock => mock.Channel).Returns(channel.Object);

        var connection = new DreamConnection("Player");
        typeof(DreamConnection).GetProperty(nameof(DreamConnection.Session))!.SetValue(connection, session.Object);
        connection.Browse("<b>test</b>", options);
        return (MsgBrowse)sent.Single();
    }

    [TestCase("window=test;size=300x200", 300, 200)]
    [TestCase("size=300x200,window=test", 300, 200)]
    [TestCase("window=test;size= 300 x 200 ;border=0", 300, 200)]
    // A size scaled to a display at 125% or 150%
    [TestCase("window=test;size=1106.25x500;", 1106, 500)]
    [TestCase("window=test;size=562.5x812.5;", 562, 812)]
    // Anything but a size leaves the default
    [TestCase("window=test", 480, 480)]
    [TestCase("window=test;size=", 480, 480)]
    [TestCase("window=test;size=300", 480, 480)]
    [TestCase("window=test;size=x", 480, 480)]
    [TestCase("window=test;size=300x", 480, 480)]
    [TestCase("window=test;size=widextall", 480, 480)]
    [TestCase("window=test;size=-300x200", 480, 480)]
    [TestCase("window=test;size=300x99999", 480, 480)]
    [TestCase("window=test;size=nanxinf", 480, 480)]
    // An option without a value is left out
    [TestCase("window=test;size=300x200;can_resize", 300, 200)]
    [TestCase("window=test; a letter;size=300x200;", 300, 200)]
    public void WindowOpensWithSize(string options, int width, int height) {
        var msg = Browse(options);

        Assert.That(msg.Window, Is.EqualTo("test"));
        Assert.That((msg.Size.X, msg.Size.Y), Is.EqualTo((width, height)));
    }

    [Test]
    public void SizeDoesNotDependOnCulture() {
        var culture = CultureInfo.CurrentCulture;

        try {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // 1.106,25
            var msg = Browse("window=test;size=1106.25x500");
            Assert.That((msg.Size.X, msg.Size.Y), Is.EqualTo((1106, 500)));
        } finally {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
