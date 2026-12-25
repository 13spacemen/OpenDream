using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient.Rendering.View3D;
using OpenDreamRuntime.Resources;
using OpenDreamShared.Rendering;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    /// <summary>
    /// The server sends what the game's file says about the 3D view, again whenever a client asks and it has changed
    /// </summary>
    [Test]
    public async Task View3DRulesComeFromTheGame() {
        var rules = _client.ResolveDependency<ClientView3DRulesManager>();
        var file = Path.Combine(_server.ResolveDependency<DreamResourceManager>().RootPath, View3DRules.FileName);

        async Task<View3DRules> Reload() {
            await _client.WaitPost(rules.Reload);
            await RunTicksSync(_client, _server, 5);
            return rules.Current;
        }

        Assert.That(rules.Current.WallHeight, Is.EqualTo(new View3DRules().WallHeight));

        try {
            await File.WriteAllTextAsync(file, "wall_height: 2\nboxes: [{ name: window }]");
            var edited = await Reload();
            Assert.That(edited.WallHeight, Is.EqualTo(2));
            Assert.That(edited.Boxes, Has.Count.EqualTo(1));
            Assert.That(await Reload(), Is.SameAs(edited), "Nothing was edited, so nothing was sent");
        } finally {
            File.Delete(file);
        }

        Assert.That((await Reload()).WallHeight, Is.EqualTo(new View3DRules().WallHeight));
    }
}
