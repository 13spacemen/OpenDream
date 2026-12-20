using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Dream;
using OpenDreamShared.Input;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    /// <summary>
    /// Dragging items that are on the HUD over each other, and over the background behind them, puts them in another order
    /// </summary>
    [Test]
    public async Task DraggingItemsInStorageReordersThem() {
        DreamObjectMovable box = null;
        ClientObjectReference background = default;
        var items = new Dictionary<string, ClientObjectReference>();

        await _server.WaitAssertion(() => {
            var dreamManager = _server.ResolveDependency<DreamManager>();
            var connection = dreamManager.Connections.Single(c => c.Session != null);

            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((3, 3), 1, out var turf));
            var mob = CreateMovable("/mob/test", turf);
            box = CreateMovable("/obj/drag_box", mob);
            connection.Mob = (DreamObjectMob)mob;
            connection.Eye = mob;

            foreach (var item in GetContents(box))
                items.Add(item.GetDisplayName(), dreamManager.GetClientReference(item));
            using var backgroundValue = box.GetVariable("background");
            Assert.That(backgroundValue.TryGetValueAsDreamObject<DreamObjectMovable>(out var backgroundObject));
            background = dreamManager.GetClientReference(backgroundObject);

            box.SpawnProc("show_to", mob, new DreamValue(mob)).Dispose();
        });
        await RunTicksSync(_client, _server, 10);
        await AssertOrder("abcd");

        await Drag("d", items["b"]);
        await AssertOrder("adbc");
        await Drag("a", items["b"]);
        await AssertOrder("dbac");
        await Drag("b", background);
        await AssertOrder("dacb");
        await Drag("d", items["d"]);
        await AssertOrder("dacb");

        async Task Drag(string item, ClientObjectReference over) {
            await _client.WaitPost(() => {
                var clickParams = new SharedMouseInputSystem.ClickParams(new ScreenLocation(0, 0, 32), false, false, false, false, false, 16, 16);

                _client.ResolveDependency<IEntityManager>().EntityNetManager.SendSystemNetworkMessage(
                    new SharedMouseInputSystem.AtomDraggedEvent(items[item], "map", new(over, "map", clickParams), true));
            });
            await RunTicksSync(_client, _server, 10);
        }

        // In the box, and from left to right on the player's screen
        async Task AssertOrder(string expected) {
            await _server.WaitAssertion(() => {
                Assert.That(string.Concat(GetContents(box).Select(item => item.GetDisplayName())), Is.EqualTo(expected));
            });
            await _client.WaitAssertion(() => {
                var entityManager = _client.ResolveDependency<IEntityManager>();
                var shown = items.OrderBy(item =>
                    entityManager.GetComponent<DMISpriteComponent>(entityManager.GetEntity(item.Value.Entity)).ScreenLocation!.X);

                Assert.That(string.Concat(shown.Select(item => item.Key)), Is.EqualTo(expected));
            });
        }
    }

    private static List<DreamObjectMovable> GetContents(DreamObjectMovable container) {
        using var contents = container.GetVariable("contents");

        return contents.MustGetValueAsDreamList().Enumerate().Select(value => (DreamObjectMovable)value.MustGetValueAsDreamObject()).ToList();
    }
}
