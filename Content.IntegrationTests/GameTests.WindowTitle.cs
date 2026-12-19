using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamRuntime;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Shared.IoC;
using Robust.Shared.Network;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    /// <summary>
    /// The main window's title follows world.name from when the player connects until they leave.
    /// This has a client of its own, with the real interface.
    /// </summary>
    [Test]
    public async Task WindowTitleIsWorldName() {
        var dreamManager = _server.ResolveDependency<DreamManager>();
        await _server.WaitPost(() => dreamManager.WorldInstance.SetVariable("name", new("Server: First Station")));

        var client = StartClient(new ClientContentIntegrationOption {
            ContentBeforeIoC = () => IoCManager.Register<IDreamInterfaceManager, DreamInterfaceManager>(true)
        });
        await client.WaitIdleAsync();

        var window = client.ResolveDependency<IClyde>().MainWindow;
        client.SetConnectTarget(_server);

        async Task Connect() {
            await client.WaitPost(() => client.ResolveDependency<IClientNetManager>().ClientConnect(null!, 0, "TitleTester"));
            await RunTicksSync(client, _server, 20);
            Assert.That(client.ResolveDependency<IBaseClient>().RunLevel, Is.EqualTo(ClientRunLevel.InGame));
        }

        async Task Disconnect() {
            await client.WaitPost(() => client.ResolveDependency<IBaseClient>().DisconnectFromServer("Test"));
            await RunTicksSync(client, _server, 10);
        }

        await Connect();
        Assert.That(window.Title, Is.EqualTo("Server: First Station"));

        // Changed during the round
        await _server.WaitPost(() => dreamManager.WorldInstance.SetVariable("name", new("Server: Second Station")));
        await RunTicksSync(client, _server, 5);
        Assert.That(window.Title, Is.EqualTo("Server: Second Station"));

        // Given another interface, with the name not sent again
        await client.WaitPost(() => {
            window.Title = string.Empty;
            client.ResolveDependency<IDreamInterfaceManager>().LoadInterfaceFromSource(
                """
                macro "macro"

                window "other"
                	elem "other"
                		type = MAIN
                		size = 640x480
                		is-default = true
                		title = "Skin"
                		macro = "macro"
                """);
        });
        Assert.That(window.Title, Is.EqualTo("Server: Second Station"));

        // Without a name, the skin's title shows
        await _server.WaitPost(() => dreamManager.WorldInstance.SetVariable("name", DreamValue.Null));
        await RunTicksSync(client, _server, 5);
        Assert.That(window.Title, Is.EqualTo("Skin"));

        await Disconnect();
        Assert.That(window.Title, Is.EqualTo("OpenDream"));

        // Back on, with a new name
        await _server.WaitPost(() => dreamManager.WorldInstance.SetVariable("name", new("Server: Third Station")));
        await Connect();
        Assert.That(window.Title, Is.EqualTo("Server: Third Station"));

        await Disconnect();
        Assert.That(window.Title, Is.EqualTo("OpenDream"));
        Assert.That(dreamManager.Connections.Count(c => c.Session != null), Is.EqualTo(1));
    }
}
