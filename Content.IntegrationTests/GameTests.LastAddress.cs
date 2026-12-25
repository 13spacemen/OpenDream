#nullable enable
using System.Net;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.States;
using OpenDreamClient.States.MainMenu;
using OpenDreamShared;
using Robust.Client;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    /// <summary>
    /// The connect screen shows the server that the client was on last, with its port. It went back to port 1212 each time.
    /// </summary>
    [Test]
    public async Task ConnectScreenRemembersServer() {
        var client = await StartRejoinClient(false);
        var config = client.Client.ResolveDependency<IConfigurationManager>();
        var server = client.Client.ResolveDependency<IClientNetManager>().ServerChannel!.RemoteEndPoint;
        var expected = DreamUserInterfaceStateManager.FormatAddress(server);
        Assert.That(config.GetCVar(OpenDreamCVars.LastAddress), Is.EqualTo(expected));

        string ShownAddress() {
            var menu = client.Client.ResolveDependency<IUserInterfaceManager>().StateRoot.Children;
            foreach (var child in menu) {
                if (child is MainMenuControl control)
                    return control.AddressBox.Text;
            }

            return "no connect screen";
        }

        await client.Disconnect();
        await client.Client.WaitRunTicks(5);
        Assert.That(client.CurrentState, Is.TypeOf<MainMenuState>());
        await client.Client.WaitAssertion(() => Assert.That(ShownAddress(), Is.EqualTo(expected)));

        // What was entered stays as it was, also once that's the server that was joined
        var states = client.States;
        await client.Client.WaitPost(() => {
            states.RememberEnteredAddress("game.example.com:8888");
            client.Client.ResolveDependency<IClientNetManager>().ClientConnect(null!, 0, "Rejoiner");
        });
        await client.RunTicksWithServer(20);
        Assert.That(client.Client.ResolveDependency<IBaseClient>().RunLevel, Is.EqualTo(ClientRunLevel.InGame));
        await client.Disconnect();
        await client.Client.WaitRunTicks(5);
        await client.Client.WaitAssertion(() => Assert.That(ShownAddress(), Is.EqualTo("game.example.com:8888")));
    }

    [TestCase("127.0.0.1", "127.0.0.1:8888")]
    [TestCase("::1", "127.0.0.1:8888")]
    [TestCase("::ffff:203.0.113.7", "203.0.113.7:8888")]
    [TestCase("2001:db8::7", "[2001:db8::7]:8888")]
    public void LastAddressIsWhatConnectScreenReads(string address, string expected) {
        Assert.That(DreamUserInterfaceStateManager.FormatAddress(new IPEndPoint(IPAddress.Parse(address), 8888)), Is.EqualTo(expected));
    }
}
