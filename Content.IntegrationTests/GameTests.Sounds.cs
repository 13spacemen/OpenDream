using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Audio;
using OpenDreamRuntime;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Resources;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    private const float SoundLength = 0.5f; // In seconds
    private const int OtherChannel = 900, SoundChannel = 1018;

    private int _soundsMade;

    /// <summary>
    /// A channel plays the last sound it was sent, or nothing if that was a stop, however long each sound took to download.
    /// A sound that was still downloading when its channel was stopped or given another one played when it arrived.
    /// </summary>
    [Test]
    public async Task ChannelPlaysLastSoundSent() {
        // The client has to download each new sound, which it can't have before the rest of the tick's sounds and stops
        await SendSounds(() => {
            PlaySound(NewSound(), SoundChannel, 10);
            StopSound(SoundChannel);
        });
        Assert.That(await GetSounds(), Is.Empty, "Stopped while it was downloaded");

        var downloaded = NewSound();
        await SendSounds(() => PlaySound(downloaded, SoundChannel, 20));
        Assert.That(await GetSounds(), Is.EqualTo(new[] { (SoundChannel, 20) }));

        await SendSounds(() => {
            PlaySound(NewSound(), SoundChannel, 30);
            PlaySound(downloaded, SoundChannel, 40);
        });
        Assert.That(await GetSounds(), Is.EqualTo(new[] { (SoundChannel, 40) }), "Replaced by a sound that the client had");

        await SendSounds(() => {
            PlaySound(NewSound(), SoundChannel, 50);
            StopSound(SoundChannel);
            PlaySound(NewSound(), SoundChannel, 60);
        });
        Assert.That(await GetSounds(), Is.EqualTo(new[] { (SoundChannel, 60) }), "Stopped and replaced while both were downloaded");

        // The same file, so one download is for both
        var twice = NewSound();
        await SendSounds(() => {
            PlaySound(twice, SoundChannel, 70);
            PlaySound(twice, OtherChannel, 75);
            StopSound(SoundChannel);
        });
        Assert.That(await GetSounds(), Is.EqualTo(new[] { (OtherChannel, 75) }), "Only one channel was stopped");

        await SendSounds(() => StopSound(OtherChannel));
        Assert.That(await GetSounds(), Is.Empty);
    }

    /// <summary>
    /// Sounds without a channel play on any free one, beside each other. If that's a channel which a sound is downloaded for,
    /// that one still plays.
    /// </summary>
    [Test]
    public async Task SoundsWithoutChannelDoNotReplaceOthers() {
        var downloaded = NewSound();
        await SendSounds(() => PlaySound(downloaded, SoundChannel, 10));
        await SendSounds(() => StopSound(SoundChannel));

        await SendSounds(() => {
            PlaySound(NewSound(), 0, 20);
            PlaySound(NewSound(), 0, 30);
            PlaySound(downloaded, 0, 40);
        });
        Assert.That((await GetSounds()).Select(sound => sound.Volume), Is.EquivalentTo(new[] { 20, 30, 40 }));
        await SendSounds(() => {
            for (int channel = 1; channel <= 3; channel++)
                StopSound(channel);
        });
        Assert.That(await GetSounds(), Is.Empty);

        await SendSounds(() => {
            PlaySound(NewSound(), 1, 50);
            PlaySound(downloaded, 0, 60); // Channel 1 is free until the other sound is downloaded
        });
        Assert.That(await GetSounds(), Is.EqualTo(new[] { (1, 50) }));
        await SendSounds(() => StopSound(1));
    }

    /// <summary>
    /// What vgstation13 does when the weather changes: a stop and the next looping sound on the same channel, at once
    /// </summary>
    [Test]
    public async Task LoopingSoundIsReplacedByNextOne() {
        var sounds = new[] { NewSound(), NewSound() };
        var ticks = (int)Math.Ceiling((SoundLength + 3f) * _server.Timing.TickRate);

        for (int i = 0; i < 5; i++) {
            var volume = 10 + i;
            await SendSounds(() => {
                StopSound(SoundChannel);
                PlaySound(sounds[i % 2], SoundChannel, volume);
                PlaySound(sounds[i % 2], OtherChannel, 5, repeat: false);
            });
            Assert.That(await GetSounds(), Is.EqualTo(new[] { (OtherChannel, 5), (SoundChannel, volume) }));

            // It goes on for much longer than the file, unlike one that doesn't repeat
            await RunTicksSync(_client, _server, ticks);
            Assert.That(await GetSounds(), Is.EqualTo(new[] { (SoundChannel, volume) }));
        }

        await SendSounds(() => StopSound(SoundChannel));
        Assert.That(await GetSounds(), Is.Empty);
    }

    /// <summary>
    /// Run on the server in one tick, and wait for the client to download and play what that sent
    /// </summary>
    private async Task SendSounds(Action send) {
        await _server.WaitPost(send);
        await RunTicksSync(_client, _server, 5);
    }

    private void PlaySound(DreamResource sound, int channel, int volume, bool repeat = true) =>
        CallSoundProc("play_sound", new DreamValue(sound), new DreamValue(channel), new DreamValue(volume), new DreamValue(repeat ? 1 : 0));

    private void StopSound(int channel) => CallSoundProc("stop_sound", new DreamValue(channel));

    private void CallSoundProc(string procName, params DreamValue[] arguments) {
        Assert.That(_server.ResolveDependency<DreamObjectTree>().TryGetGlobalProc(procName, out var proc));
        var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);

        DreamThread.Run(procName, async state => {
            await state.Call(proc, null, null, [new DreamValue(connection.Client), ..arguments]);
            return DreamValue.Null;
        }).Dispose();
    }

    /// <summary>
    /// The channels that the client plays a sound on, and the volume of each
    /// </summary>
    private async Task<(int Channel, int Volume)[]> GetSounds() {
        var sounds = new List<(int, int)>();

        await _client.WaitPost(() => {
            var entityManager = _client.ResolveDependency<IEntityManager>();
            var channels = (DreamSoundChannel[])typeof(DreamSoundEngine)
                .GetField("_channels", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(_client.ResolveDependency<IDreamSoundEngine>())!;

            for (int i = 0; i < channels.Length; i++) {
                if (channels[i] != null && !entityManager.Deleted(channels[i].Source.Entity))
                    sounds.Add((i + 1, (int)MathF.Round(channels[i].Volume * 100f)));
            }
        });

        return sounds.ToArray();
    }

    /// <summary>
    /// A silent .wav file that the client doesn't have yet
    /// </summary>
    private DreamResource NewSound() {
        const int sampleRate = 8000;
        var samples = new byte[(int)(sampleRate * SoundLength) * sizeof(short)];
        samples[0] = (byte)++_soundsMade; // So that no two are the same file

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream)) {
            writer.Write("RIFF"u8);
            writer.Write(36 + samples.Length);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // Mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * sizeof(short));
            writer.Write((short)sizeof(short));
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(samples.Length);
            writer.Write(samples);
        }

        return _server.ResolveDependency<DreamResourceManager>().CreateUploadedResource($"sound{_soundsMade}.wav", stream.ToArray(), true);
    }
}
