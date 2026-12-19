using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamRuntime;
using OpenDreamRuntime.Objects;
using OpenDreamShared.Dream;
using OpenDreamShared.Network.Messages;
using Robust.Shared.Network;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    /// <summary>
    /// Without an "as", input() asks for a number if its default value is one, as measured with BYOND 516.1689.
    /// vgstation13's volume settings do that, and then clamp() the answer, which can't be text.
    /// </summary>
    [Test]
    public async Task InputDefaultValueDecidesTypeWithoutAs() {
        var netManager = _client.ResolveDependency<IClientNetManager>();
        var interfaceManager = (DummyDreamInterfaceManager)_client.ResolveDependency<IDreamInterfaceManager>();
        MsgPrompt prompt = null;
        interfaceManager.PromptReceived += received => prompt = received;

        async Task<DreamValue> Ask(string procName, DreamValue defaultValue, DreamValueType expectedType, object answer) {
            var returned = DreamValue.Null;
            prompt = null;

            await _server.WaitPost(() => {
                var objectTree = _server.ResolveDependency<DreamObjectTree>();
                var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
                Assert.That(objectTree.TryGetGlobalProc(procName, out var proc));

                DreamThread.Run(procName, async state => {
                    returned = await state.Call(proc, null, null, new DreamValue(connection.Client), defaultValue);
                    return DreamValue.Null;
                }).Dispose();
            });
            await RunTicksSync(_client, _server, 5);

            Assert.That(prompt, Is.Not.Null, "The client wasn't asked for anything");
            Assert.That(prompt.Types, Is.EqualTo(expectedType), $"{procName}({defaultValue})");
            Assert.That(prompt.DefaultValue, Is.EqualTo(defaultValue.Stringify()));

            await _client.WaitPost(() => netManager.ClientSendMessage(new MsgPromptResponse {
                PromptId = prompt.PromptId, Type = expectedType, Value = answer
            }));
            await RunTicksSync(_client, _server, 5);
            return returned;
        }

        Assert.That(await Ask("ask_without_as", new DreamValue(75), DreamValueType.Num, 30f), Is.EqualTo(new DreamValue(30)));
        Assert.That(await Ask("ask_without_as", new DreamValue(0), DreamValueType.Num, 30f), Is.EqualTo(new DreamValue(30)));
        Assert.That(await Ask("ask_without_as", new DreamValue("75"), DreamValueType.Text, "30"), Is.EqualTo(new DreamValue("30")));
        Assert.That(await Ask("ask_without_as", DreamValue.Null, DreamValueType.Text, "30"), Is.EqualTo(new DreamValue("30")));
        Assert.That(await Ask("ask_as_text", new DreamValue(75), DreamValueType.Text, "30"), Is.EqualTo(new DreamValue("30")));
    }
}
