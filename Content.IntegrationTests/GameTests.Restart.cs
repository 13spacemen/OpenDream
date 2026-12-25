#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamClient.Rendering;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamRuntime.Rendering;
using OpenDreamRuntime.Resources;
using OpenDreamShared;
using OpenDreamShared.Dream;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;

namespace Content.IntegrationTests;

// world.Reboot(): the server starts the world over with its players still connected
public sealed partial class GameTests {
    private static readonly string RestartLog = Path.Join(Path.GetDirectoryName(SetupCompileDm.CompiledProject), "restart_log.txt");

    private async Task RestartWorld(params ClientIntegrationInstance[] others) {
        var manager = _server.ResolveDependency<DreamManager>();
        var oldWorld = manager.WorldInstance;

        await RunGlobalProc("restart_world");
        for (var i = 0; i < 200; i++) {
            await RunTicksSync(_client, _server, 1);
            foreach (var other in others)
                await other.WaitRunTicks(1);

            if (manager.WorldInstance != oldWorld && manager.Connections.Count(c => c.Session != null) == others.Length + 1 && i > 30)
                break;
        }

        Assert.That(_server.IsAlive);
        Assert.That(manager.WorldInstance, Is.Not.SameAs(oldWorld));
        _argAtoms.Clear(); // Gone, so SetUpVerbArguments() can't delete them
    }

    private async Task<DreamValue> RunGlobalProc(string name, params DreamValue[] arguments) {
        var returned = DreamValue.Null;
        await _server.WaitPost(() => {
            Assert.That(_server.ResolveDependency<DreamObjectTree>().TryGetGlobalProc(name, out var proc));
            DreamThread.Run(name, async state => returned = await state.Call(proc!, null, null, arguments)).Dispose();
        });
        return returned;
    }

    [TearDown]
    public void RemoveRestartLog() {
        File.Delete(RestartLog);
        File.Delete(Path.Join(Path.GetDirectoryName(RestartLog), "restart_save.sav"));
    }

    /// <summary>
    /// Restarts many times in a row, and looks for anything of the last world on both ends each time
    /// </summary>
    [Test]
    public async Task RestartKeepsPlayersConnected() {
        var manager = _server.ResolveDependency<DreamManager>();
        var serverEntities = _server.ResolveDependency<IEntityManager>();
        var clientEntities = _client.ResolveDependency<IEntityManager>();
        var channel = _client.ResolveDependency<IClientNetManager>().ServerChannel;
        int? serverCount = null, clientCount = null, verbCount = null;

        for (var round = 0; round < 8; round++) {
            var oldConnection = manager.Connections.Single(c => c.Session != null);
            var session = oldConnection.Session;
            var oldMob = oldConnection.Mob;
            await RestartWorld();

            var connection = manager.Connections.Single(c => c.Session != null);
            Assert.Multiple(() => {
                Assert.That(manager.LastDMException, Is.Null);
                Assert.That(connection, Is.Not.SameAs(oldConnection));
                Assert.That(connection.Session, Is.SameAs(session));
                Assert.That(connection.Mob, Is.Not.Null.And.Not.SameAs(oldMob));
                Assert.That(_client.ResolveDependency<IBaseClient>().RunLevel, Is.EqualTo(ClientRunLevel.InGame));
                Assert.That(_client.ResolveDependency<IClientNetManager>().ServerChannel, Is.SameAs(channel));
            });

            await _server.WaitAssertion(() => {
                var tree = _server.ResolveDependency<DreamObjectTree>();
                Assert.That(manager.Globals[manager.GlobalNames.IndexOf("restart_marker")], Is.EqualTo(new DreamValue("new")));
                Assert.That(manager.Globals[manager.GlobalNames.IndexOf("restart_obj")], Is.EqualTo(DreamValue.Null));
                Assert.That(manager.WorldInstance.GetVariable("time").MustGetValueAsFloat(), Is.LessThan(300));
                Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((2, 2), 1, out var turf));
                Assert.That(turf!.ObjectDefinition.IsSubtypeOf(tree.Turf));

                // The same world each time, with nothing piling up
                serverCount ??= serverEntities.EntityCount;
                Assert.That(serverEntities.EntityCount, Is.EqualTo(serverCount));
            });

            await _client.WaitAssertion(() => {
                var eye = _client.ResolveDependency<IPlayerManager>().LocalEntity;
                Assert.That(clientEntities.GetNetEntity(eye), Is.EqualTo(serverEntities.GetNetEntity(connection.Mob!.Entity)));
                Assert.That(clientEntities.GetNetEntity(clientEntities.System<ClientMobSystem>().Mob),
                    Is.EqualTo(serverEntities.GetNetEntity(connection.Mob.Entity)));

                var query = clientEntities.AllEntityQueryEnumerator<MapComponent>();
                var maps = new List<int>();
                while (query.MoveNext(out _, out var map))
                    maps.Add((int)map.MapId);
                Assert.That(maps, Is.Unique);

                clientCount ??= clientEntities.EntityCount;
                Assert.That(clientEntities.EntityCount, Is.EqualTo(clientCount));

                var verbs = clientEntities.System<ClientVerbSystem>().GetAllVerbs().Count();
                verbCount ??= verbs;
                Assert.That(verbs, Is.GreaterThan(0).And.EqualTo(verbCount));
            });
        }
    }

    /// <summary>
    /// A player without a mob joins the next world like everyone else. The restart failed over them, for everyone.
    /// </summary>
    [Test]
    public async Task RestartWithoutMob() {
        var manager = _server.ResolveDependency<DreamManager>();

        var connection = manager.Connections.Single(c => c.Session != null);
        await RunGlobalProc("restart_take_mob", new DreamValue(connection.Client!));
        Assert.That(connection.Mob, Is.Null);

        await RestartWorld();
        Assert.That(manager.Connections.Single(c => c.Session != null).Mob, Is.Not.Null);
    }

    /// <summary>
    /// A player whose mob is deleted is disconnected, as measured with BYOND 516.1689: the mob's Del() runs, then the client's,
    /// and there's no Logout(). They used to stay with the deleted mob, over which the restart failed for everyone.
    /// </summary>
    [Test]
    public async Task DeletedMobDisconnects() {
        var client = await ConnectTestClient("DeletedPlayer");
        try {
            var connection = await GetTestConnection("DeletedPlayer");
            Assert.That(connection?.Client, Is.Not.Null);

            await RunGlobalProc("restart_delete_mob", new DreamValue(connection!.Client!));
            await RunTicksWithTestClient(client.Instance, 10);
            Assert.Multiple(() => {
                Assert.That(File.ReadAllLines(RestartLog).Where(line => line != ""), Is.EqualTo(new[] { "mob.Del", "client.Del" }));
                Assert.That(connection.Session, Is.Null);
                Assert.That(connection.Mob, Is.Null);
                Assert.That(client.InGame, Is.False);
            });
        } finally {
            await DisconnectTestClient(client);
        }

        await RestartWorld();
    }

    /// <summary>
    /// Appearances can reach a client after the table of all of them, from which their overlays were already gone.
    /// Someone who joined while the world restarted got an error over them.
    /// </summary>
    [Test]
    public async Task LateAppearanceWithoutOverlay() {
        OpenDreamShared.Rendering.SharedAppearanceSystem.NewAppearancesEvent? late = null;
        uint id = 0;
        await _server.WaitPost(() => {
            var system = _server.ResolveDependency<IEntityManager>().System<ServerAppearanceSystem>();
            var overlay = MutableAppearance.Get();
            overlay.Name = "late overlay";
            var appearance = MutableAppearance.Get();
            appearance.Name = "late appearance";
            appearance.Overlays.Add(system.AddAppearance(overlay));

            var immutable = system.AddAppearance(appearance);
            id = immutable.MustGetId();
            late = system.MakeNewAppearancesEvent([immutable], 1);
        });

        // The server hasn't sent them yet
        await _client.WaitAssertion(() => {
            var entities = _client.ResolveDependency<IEntityManager>();
            var known = false;
            Assert.DoesNotThrow(() => entities.EventBus.RaiseEvent(EventSource.Network, late!));
            entities.System<ClientAppearanceSystem>().LoadAppearance(id, _ => known = true);
            Assert.That(known, Is.False);
        });

        // It's there once its overlay is
        await RunTicksSync(_client, _server, 5);
        await _client.WaitAssertion(() =>
            Assert.That(_client.ResolveDependency<IEntityManager>().System<ClientAppearanceSystem>().MustGetAppearanceById(id).Overlays, Has.Length.EqualTo(1)));
    }

    /// <summary>
    /// Nothing holds on to the last world, or the server would run out of memory after enough rounds
    /// </summary>
    [Test]
    public async Task RestartFreesLastWorld() {
        var old = new List<(string Name, WeakReference Reference)>();

        // Kept out of the async method, which would hold on to them itself
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Track() {
            var manager = _server.ResolveDependency<DreamManager>();
            var tree = _server.ResolveDependency<DreamObjectTree>();
            var connection = manager.Connections.Single(c => c.Session != null);

            _server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((2, 2), 1, out var turf);
            old.Add(("world", new(manager.WorldInstance)));
            old.Add(("turf", new(turf)));
            old.Add(("mob", new(connection.Mob)));
            old.Add(("client", new(connection.Client)));
            old.Add(("connection", new(connection)));
            old.Add(("type", new(tree.World)));
            old.Add(("proc", new(tree.World.ObjectDefinition.GetProc("New"))));
        }

        await RestartWorld(); // Other tests hold on to what they made in the world so far
        for (var round = 0; round < 3; round++) {
            await _server.WaitPost(Track);
            await RestartWorld();
        }

        await RunTicksSync(_client, _server, 10);
        await _server.WaitPost(() => {
            for (var i = 0; i < 3; i++) {
                GC.Collect(2, GCCollectionMode.Forced, true, true);
                GC.WaitForPendingFinalizers();
            }
        });

        // The very last one may still be on a stack or in a pool somewhere
        Assert.That(old.Take(old.Count * 2 / 3).Where(o => o.Reference.IsAlive).Select(o => o.Name), Is.Empty);
    }

    /// <summary>
    /// What still runs when the world restarts, and in what order, as measured with BYOND 516.1689.
    /// Neither spawn(1), what's after Reboot() nor any other Del() did.
    /// </summary>
    [Test]
    public async Task RestartRunsProcsInOrder() {
        await RestartWorld();
        await RunTicksSync(_client, _server, 20);

        Assert.That((await File.ReadAllLinesAsync(RestartLog)).Where(line => line != ""), Is.EqualTo(new[] {
            "start", "world.Reboot", "world.Del", "spawn(0)", "client.Del", "mob.Logout", "world.New 0", "client.New"
        }));
    }

    /// <summary>
    /// Savefiles that were open are written, and can be opened again
    /// </summary>
    [Test]
    public async Task RestartWritesSavefiles() {
        await RestartWorld();
        Assert.That(await RunGlobalProc("restart_saved"), Is.EqualTo(new DreamValue("saved text")));
    }

    /// <summary>
    /// The windows stay as they were, except that whatever the last world asked closes
    /// </summary>
    [Test]
    public async Task RestartKeepsWindows() {
        var client = StartClient(new ClientContentIntegrationOption {
            ContentBeforeIoC = () => IoCManager.Register<IDreamInterfaceManager, DreamInterfaceManager>(true)
        });
        await client.WaitIdleAsync();
        client.SetConnectTarget(_server);
        await client.WaitPost(() => client.ResolveDependency<IClientNetManager>().ClientConnect(null!, 0, "Stayer"));
        for (var i = 0; i < 20; i++) {
            await RunTicksSync(_client, _server, 1);
            await client.WaitRunTicks(1);
        }

        var manager = _server.ResolveDependency<DreamManager>();
        var ui = client.ResolveDependency<IDreamInterfaceManager>();
        var player = manager.Connections.Single(c => c.Session?.Name.Contains("Stayer") == true);
        await RunGlobalProc("restart_ask", new DreamValue(player.Client!));
        await client.WaitPost(() => {
            ui.WinSet("mapwindow", "size=300x200");
            ui.WinSet("map", "zoom=2");
            ui.DefaultOutput!.Output("Said before the restart", null);
        });
        for (var i = 0; i < 5; i++) {
            await RunTicksSync(_client, _server, 1);
            await client.WaitRunTicks(1);
        }

        var window = ui.DefaultWindow;
        var map = ui.DefaultMap;
        var output = ui.DefaultOutput;
        Assert.That(window, Is.Not.Null);
        Assert.That(((DreamInterfaceManager)ui).OpenPromptCount, Is.EqualTo(1));

        await RestartWorld(client);
        await RestartWorld(client);
        Assert.Multiple(() => {
            Assert.That(ui.DefaultWindow, Is.SameAs(window));
            Assert.That(ui.DefaultMap, Is.SameAs(map));
            Assert.That(ui.DefaultOutput, Is.SameAs(output));
            Assert.That(((DreamInterfaceManager)ui).OpenPromptCount, Is.Zero);
            Assert.That(client.ResolveDependency<IBaseClient>().RunLevel, Is.EqualTo(ClientRunLevel.InGame));
        });
        await client.WaitAssertion(() => {
            Assert.That(ui.WinGet("map", "zoom"), Is.EqualTo("2"));

            var textBox = (OutputControl)typeof(ControlOutput).GetField("_textBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(output)!;
            textBox.SelectAll();
            Assert.That(textBox.GetSelectedText(), Does.Contain("Said before the restart"));
        });

        await client.WaitPost(() => client.ResolveDependency<IBaseClient>().DisconnectFromServer("Test"));
        await RunTicksSync(_client, _server, 10);
    }

    /// <summary>
    /// A game with other resources needs the server to start again, for clients to download them. So does turning this off.
    /// </summary>
    [Test]
    public async Task RestartNeedsSameResources() {
        await _server.WaitAssertion(() => {
            var resources = _server.ResolveDependency<DreamResourceManager>();
            var config = _server.ResolveDependency<IConfigurationManager>();
            Assert.That(resources.HasSameResources(["Tests/other.dmi"]), Is.False);

            config.SetCVar(OpenDreamCVars.RebootInProcess, false);
            Assert.That(_server.ResolveDependency<DreamManager>().TryRestart(), Is.False);
            config.SetCVar(OpenDreamCVars.RebootInProcess, true);
        });
    }
}
