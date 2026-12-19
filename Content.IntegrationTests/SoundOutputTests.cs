using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Audio;
using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamRuntime;
using OpenDreamShared.Network.Messages;
using Robust.Shared.IoC;
using Robust.Shared.Network;
using DreamResource = OpenDreamRuntime.Resources.DreamResource;

namespace Content.IntegrationTests;

/// <summary>
/// <c>client &lt;&lt; 'sound.ogg'</c> plays the sound, as it does in BYOND
/// </summary>
[TestFixture]
public sealed class SoundOutputTests : ContentIntegrationTest {
    [Test]
    public async Task SoundFileIsPlayed() {
        var engine = new SoundRecorder();
        var (client, server) = await StartConnectedServerClientPair(new ClientContentIntegrationOption {
            ContentBeforeIoC = () => IoCManager.RegisterInstance<IDreamSoundEngine>(engine, true)
        });
        await RunTicksSync(client, server, 30);

        await server.WaitPost(() => {
            var connection = server.ResolveDependency<DreamManager>().Connections.Single();

            foreach (var path in new[] { "sound/bwoink.ogg", "sound/LOUD.WAV", "notes.txt", "icon.dmi" })
                connection.OutputDreamValue(new DreamValue(new DreamResource(1, null, path)));
        });
        await RunTicksSync(client, server, 10);

        // BYOND plays it on any free channel at full volume, once
        Assert.That(engine.Received.Select(msg => (msg.SoundData.File, msg.Format)), Is.EqualTo(new (string, MsgSound.FormatType?)[] {
            ("sound/bwoink.ogg", MsgSound.FormatType.Ogg),
            ("sound/LOUD.WAV", MsgSound.FormatType.Wav)
        }));
        foreach (var msg in engine.Received) {
            Assert.That(msg.ResourceId, Is.EqualTo(1));
            Assert.That(msg.Position, Is.Null);
            Assert.That((msg.SoundData.Channel, msg.SoundData.Volume, msg.SoundData.Offset, msg.SoundData.Repeat), Is.EqualTo((0, 100, 0f, 0)));
        }
    }

    /// <summary>
    /// Keeps the sounds the server sends instead of playing them
    /// </summary>
    private sealed class SoundRecorder : IDreamSoundEngine {
        public readonly List<MsgSound> Received = new();

        public void Initialize() {
            var netManager = IoCManager.Resolve<INetManager>();

            netManager.RegisterNetMessage<MsgSound>(Received.Add);
            netManager.RegisterNetMessage<MsgSoundQuery>(_ => { });
            netManager.RegisterNetMessage<MsgSoundQueryResponse>();
        }

        public void FrameUpdate() { }
        public void PlaySound(SoundData soundData, SoundPosition? position, MsgSound.FormatType format, ResourceSound sound) { }
        public void StopChannel(int channel) { }
        public void StopAllChannels() { }
        public List<SoundData> GetSoundQuery() => new();
    }
}
