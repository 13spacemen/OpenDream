using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;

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
}
