using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moq;
using NUnit.Framework;
using OpenDreamRuntime;
using OpenDreamRuntime.Objects.Types;
using OpenDreamRuntime.Resources;
using OpenDreamShared.Network.Messages;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Tests;

public sealed partial class DMTests {
    /// <summary>
    /// <c>client &lt;&lt; sound(file)</c> with a file that can't be played does nothing, and the proc goes on as in BYOND.
    /// It was a runtime error for "", which vgstation13's spells without a sound use, and for .mid files.
    /// </summary>
    [Test]
    public void UnplayableSoundsAreIgnored() {
        string initialDirectory = Directory.GetCurrentDirectory();
        string? compiledFile = Compile(new DMCompiler.DMCompiler(), Path.Join(initialDirectory, TestsDirectory, "Builtins", "sound_output.dm"));
        DreamObjectClient? client = null;

        try {
            Assert.That(compiledFile is not null && _dreamMan.LoadJson(compiledFile), "Failed to load the world");
            _dreamMan.LastDMException = null;
            _dreamMan.StartWorld();

            var sent = new List<NetMessage>();
            var channel = new Mock<INetChannel>();
            channel.Setup(mock => mock.SendMessage(It.IsAny<NetMessage>())).Callback<NetMessage>(sent.Add);
            var session = new Mock<ICommonSession>();
            session.Setup(mock => mock.Channel).Returns(channel.Object);

            var connection = new DreamConnection("Listener");
            client = new DreamObjectClient(_objectTree.Client.ObjectDefinition, connection, null, null);
            client.InitSpawn(new());
            typeof(DreamConnection).GetProperty(nameof(DreamConnection.Session))!.SetValue(connection, session.Object);

            MsgSound[] Output(DreamValue file, int soundChannel) {
                sent.Clear();

                (bool successfulRun, DreamValue? returned, Exception? exception) =
                    RunTest("OutputSound", new DreamValue(client), file, new DreamValue(soundChannel));
                Assert.That(successfulRun, $"sound({file}): a DM runtime exception was thrown: \"{exception}\"");
                Assert.That(returned?.IsTruthy(), Is.True, $"sound({file}): the proc was stopped");
                return sent.OfType<MsgSound>().ToArray();
            }

            // Not a file, so the same as sound(null), which is here too: it stops what plays on its channel, if it has one
            foreach (var file in new[] { DreamValue.Null, new(""), new("missing.ogg"), new(5f), new(client) }) {
                Assert.That(Output(file, 0), Is.Empty, $"sound({file}) was sent to the client");
                var stop = Output(file, 5).Single();
                Assert.That((stop.ResourceId, (int)stop.SoundData.Channel), Is.EqualTo(((int?)null, 5)));
            }

            // A file that OpenDream can't play: it isn't sent, but it still replaces what plays on its channel
            foreach (var path in new[] { "song.mid", "icon.dmi", "LICENSE", null }) {
                var file = new DreamValue(new DreamResource(7, null, path));
                Assert.That(Output(file, 0), Is.Empty, $"'{path}' was sent to the client");
                Assert.That(Output(file, 5).Single().ResourceId, Is.Null);
            }

            var played = Output(new(new DreamResource(7, null, "bwoink.ogg")), 5).Single();
            Assert.That((played.ResourceId, played.Format, (int)played.SoundData.Channel), Is.EqualTo(((int?)7, (MsgSound.FormatType?)MsgSound.FormatType.Ogg, 5)));
        } finally {
            client?.Delete();
            GC.Collect();
            _dreamMan.Update();
            Cleanup(compiledFile);
            Directory.SetCurrentDirectory(initialDirectory);
        }
    }
}
