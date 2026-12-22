using System;
using System.Collections.Generic;
using Lidgren.Network;
using NUnit.Framework;
using OpenDreamShared.Network.Messages;
using Robust.Shared.GameObjects;

namespace Content.Tests;

[TestFixture]
public sealed class StatPanelMessageTests : ContentUnitTest {
    /// <summary>
    /// Lines with and without an atom arrive as they were sent, each atom with its ref and its icon's appearance
    /// </summary>
    [Test]
    public void LinesArriveAsSent() {
        var sent = new MsgUpdateStatPanels(new() {
            ["Floor"] = [
                new("", "crowbar", "[0x2000001]", 70000, "equipped", new NetEntity(5)),
                new("Time", "12:00"),
                new("", "unseen", "[0x2000002]"),
                new("", "wrench", "[0x2000003]", 1)
            ],
            ["Empty"] = []
        });

        var outgoing = new NetPeer(new NetPeerConfiguration("test")).CreateMessage();
        sent.WriteToBuffer(outgoing, null!);

        var incoming = (NetIncomingMessage)Activator.CreateInstance(typeof(NetIncomingMessage), nonPublic: true)!;
        incoming.Data = outgoing.Data;
        incoming.LengthBits = outgoing.LengthBits;
        var received = new MsgUpdateStatPanels(new Dictionary<string, List<MsgUpdateStatPanels.Line>>());
        received.ReadFromBuffer(incoming, null!);

        Assert.That(received.StatPanels.Keys, Is.EquivalentTo(sent.StatPanels.Keys));
        Assert.That(received.StatPanels["Floor"], Is.EqualTo(sent.StatPanels["Floor"]));
        Assert.That(received.StatPanels["Empty"], Is.Empty);
        Assert.That(incoming.Position, Is.EqualTo(outgoing.LengthBits), "Some of the message was left unread");
    }
}
