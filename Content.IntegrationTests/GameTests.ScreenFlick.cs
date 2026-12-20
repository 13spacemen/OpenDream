using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    /// <summary>
    /// flick() shows on a screen object, also if it's only added to client.screen after it. It's not on the map, so nobody is
    /// near it. See Tests/screen_flick.dm.
    /// </summary>
    [Test]
    public async Task FlickShowsOnScreenObject() {
        DreamObjectMovable screenObject = null;
        NetEntity netEntity = default;
        await _server.WaitAssertion(() => {
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);

            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((3, 3), 1, out var turf));
            var mob = (DreamObjectMob)CreateMovable("/mob/test", turf);
            connection.Mob = mob;
            connection.Eye = mob;
        });
        await RunTicksSync(_client, _server, 10);

        await _server.WaitPost(() => {
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
            var objectTree = _server.ResolveDependency<DreamObjectTree>();

            screenObject = objectTree.CreateObject<DreamObjectMovable>(objectTree.GetTreeEntry("/obj/screen_flick"));
            screenObject.InitSpawn(new());
            netEntity = GetNetEntity(screenObject);
            screenObject.SpawnProc("show", connection.Mob, new DreamValue(connection.Mob)).Dispose();
        });
        await AssertShowsAndEnds();

        await _server.WaitPost(() => screenObject.SpawnProc("again").Dispose());
        await AssertShowsAndEnds();

        await _server.WaitPost(() => screenObject.Delete());
        await RunTicksSync(_client, _server, 5);

        async Task AssertShowsAndEnds() {
            var ticks = 0;
            while (!await IsDrawn()) {
                Assert.That(ticks++, Is.LessThan(20), "The flick() never shows");
                await RunTicksSync(_client, _server, 1);
            }

            await RunTicksSync(_client, _server, 60);
            Assert.That(await IsDrawn(), Is.False, "The flick() doesn't end");
        }

        // On both the first and the last of its tiles
        async Task<bool> IsDrawn() {
            var drawn = false;
            await _client.WaitPost(() => {
                var entity = _client.ResolveDependency<IEntityManager>().GetEntity(netEntity);
                var overlay = _client.ResolveDependency<IOverlayManager>().GetOverlay<DreamViewOverlay>();

                DrawView();
                drawn = new[] { 16, 48 }.All(offset => {
                    var sprite = overlay.FindSpriteAt(new Vector2(offset, ViewTiles * 32 - offset));
                    return sprite?.ClickUid == entity && sprite.DrawnTexture != null;
                });
            });
            return drawn;
        }
    }

    /// <summary>
    /// Once a flick() is over, the atom shows its own icon state again, also in frames drawn before the client's next tick.
    /// It kept a frame number of the flick()'s state that its own didn't have, and was gone.
    /// </summary>
    [TestCase(0.33f, 30, TestName = "FlickEndsOnOwnIconState_30TicksPerSecond")]
    [TestCase(0.5f, 20, TestName = "FlickEndsOnOwnIconState_20TicksPerSecond")]
    [TestCase(0.9f, 11, TestName = "FlickEndsOnOwnIconState_11TicksPerSecond")]
    public async Task FlickEndsOnOwnIconState(float tickLag, int ticksPerSecond) {
        const int framesPerTick = 4;

        var server = _server.ResolveDependency<DreamManager>();
        var timing = _client.ResolveDependency<IGameTiming>();
        DreamObjectMovable button = null;
        NetEntity netEntity = default;
        DreamValue oldTickLag = default;
        await _server.WaitAssertion(() => {
            var connection = server.Connections.Single(c => c.Session != null);
            var objectTree = _server.ResolveDependency<DreamObjectTree>();

            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((3, 3), 1, out var turf));
            var mob = (DreamObjectMob)CreateMovable("/mob/test", turf);
            connection.Mob = mob;
            connection.Eye = mob;

            button = objectTree.CreateObject<DreamObjectMovable>(objectTree.GetTreeEntry("/obj/screen_flick/button"));
            button.InitSpawn(new());
            netEntity = GetNetEntity(button);
            button.SpawnProc("show", mob, new DreamValue(mob)).Dispose();

            oldTickLag = server.WorldInstance.GetVariable("tick_lag");
            server.WorldInstance.SetVariable("tick_lag", new(tickLag));
        });

        try {
            await RunTicksSync(_client, _server, ticksPerSecond * 2);
            Assert.That(timing.TickRate, Is.EqualTo(ticksPerSecond));
            Assert.That(await DrawTick(), Is.All.EqualTo("still"), "Before any flick()");

            var flicks = new List<string>();

            // Each starts at another moment since the button last changed, which is what the frame number went by
            for (var i = 0; i < 10; i++) {
                await _server.WaitPost(() => button.SpawnProc("click").Dispose());

                var shown = new List<string>();
                for (var tick = 0; tick < ticksPerSecond; tick++) {
                    await RunTicksSync(_client, _server, 1);
                    shown.AddRange(await DrawTick());
                }

                var changes = shown.Where((state, frame) => frame == 0 || state != shown[frame - 1]).ToList();
                if (changes[0] == "still") // Until the client hears of it
                    changes.RemoveAt(0);
                flicks.Add(string.Join(", ", changes));
                await RunTicksSync(_client, _server, i % 3);
            }

            Assert.That(flicks, Is.All.EqualTo("spin 0, spin 1, spin 2, still"), string.Join("\n", flicks));
        } finally {
            await _server.WaitPost(() => {
                button.Delete();
                server.WorldInstance.SetVariable("tick_lag", oldTickLag);
            });
            await RunTicksSync(_client, _server, 5);
        }

        // What each frame drawn until the next tick shows
        async Task<List<string>> DrawTick() {
            var shown = new List<string>();
            await _client.WaitPost(() => {
                var entity = _client.ResolveDependency<IEntityManager>().GetEntity(netEntity);
                var overlay = _client.ResolveDependency<IOverlayManager>().GetOverlay<DreamViewOverlay>();

                timing.InSimulation = false;
                for (var i = 0; i < framesPerTick; i++) {
                    timing.TickRemainder = timing.TickPeriod * i / framesPerTick;
                    DrawView();

                    var sprite = overlay.FindSpriteAt(new Vector2(16, ViewTiles * 32 - 16));
                    shown.Add(sprite?.ClickUid == entity ? GetShownFrame(sprite) : "no button");
                }

                timing.TickRemainder = TimeSpan.Zero;
                timing.InSimulation = true;
            });
            return shown;
        }

        static string GetShownFrame(RendererMetaData sprite) {
            if (sprite.DrawnTexture == null)
                return "nothing";

            var dmi = sprite.MainIcon!.DMI!;
            if (dmi.GetState("still")!.Value.GetFrames(AtomDirection.South)[0] == sprite.DrawnTexture)
                return "still";
            return $"spin {Array.IndexOf(dmi.GetState("spin")!.Value.GetFrames(AtomDirection.South), sprite.DrawnTexture)}";
        }
    }
}
