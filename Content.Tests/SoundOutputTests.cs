using System.Collections.Generic;
using System.Linq;
using Moq;
using NUnit.Framework;
using OpenDreamRuntime;
using OpenDreamRuntime.Resources;
using OpenDreamShared.Network.Messages;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// <c>client &lt;&lt; 'sound.ogg'</c> plays the sound, as it does in BYOND
/// </summary>
[TestFixture]
public sealed class SoundOutputTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Server;

    private readonly List<NetMessage> _sent = new();

    private DreamConnection CreateConnection() {
        var channel = new Mock<INetChannel>();
        channel.Setup(mock => mock.SendMessage(It.IsAny<NetMessage>())).Callback<NetMessage>(_sent.Add);
        var session = new Mock<ICommonSession>();
        session.Setup(mock => mock.Channel).Returns(channel.Object);

        var connection = new DreamConnection("Player");
        typeof(DreamConnection).GetProperty(nameof(DreamConnection.Session))!.SetValue(connection, session.Object);
        return connection;
    }

    [TestCase("sound/bwoink.ogg", MsgSound.FormatType.Ogg)]
    [TestCase("sound/LOUD.WAV", MsgSound.FormatType.Wav)]
    public void SoundFileIsPlayed(string path, MsgSound.FormatType format) {
        _sent.Clear();
        CreateConnection().OutputDreamValue(new DreamValue(new DreamResource(7, null, path)));

        // BYOND plays it on any free channel at full volume, once
        Assert.That(_sent, Has.Count.EqualTo(1));
        Assert.That(_sent.Single(), Is.TypeOf<MsgSound>());
        var msg = (MsgSound)_sent.Single();
        Assert.That((msg.ResourceId, msg.Format, msg.Position), Is.EqualTo(((int?)7, (MsgSound.FormatType?)format, (SoundPosition?)null)));
        Assert.That(msg.SoundData.File, Is.EqualTo(path));
        Assert.That((msg.SoundData.Channel, msg.SoundData.Volume, msg.SoundData.Offset, msg.SoundData.Repeat), Is.EqualTo((0, 100, 0f, 0)));
    }

    [TestCase("notes.txt")]
    [TestCase("icon.dmi")]
    public void OtherFileIsNotPlayed(string path) {
        _sent.Clear();
        CreateConnection().OutputDreamValue(new DreamValue(new DreamResource(7, null, path)));

        Assert.That(_sent.Single(), Is.TypeOf<MsgOutput>());
    }
}
