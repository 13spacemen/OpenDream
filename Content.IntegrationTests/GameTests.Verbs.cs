using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient;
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
    /// A player has the verbs of their own mob, of what it carries and of what it's in, however far from it client.eye is.
    /// They had those of the mob the eye was on, which the server doesn't let them use. An AI's tabs went empty,
    /// and it couldn't talk.
    /// </summary>
    [Test]
    public async Task HasOwnVerbsWhereverEyeIs() {
        DreamObjectMovable mob = null, eye = null, carried = null, holder = null;

        await _server.WaitAssertion(() => {
            var objectTree = _server.ResolveDependency<DreamObjectTree>();
            var mapManager = _server.ResolveDependency<IDreamMapManager>();
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);

            DreamObjectMovable Create(string type, DreamObject loc) {
                var created = objectTree.CreateObject<DreamObjectMovable>(objectTree.GetTreeEntry(type));
                created.InitSpawn(new(new DreamValue(loc)));
                return created;
            }

            Assert.That(mapManager.TryGetTurfAt((3, 3), 1, out var eyeTurf));
            Assert.That(mapManager.TryGetTurfAt((3, 3), 2, out var mobTurf));
            eye = Create("/mob/with_verb", eyeTurf);
            holder = Create("/obj/holder", mobTurf);
            mob = Create("/mob/with_verb", holder);
            carried = Create("/obj/carried", mob);
            connection.Mob = (DreamObjectMob)mob;
            connection.Eye = eye;
        });
        await RunTicksSync(_client, _server, 10);

        var verbSystem = _client.ResolveDependency<IEntityManager>().System<ClientVerbSystem>();
        await _client.WaitAssertion(() => {
            var entityManager = _client.ResolveDependency<IEntityManager>();

            // Nothing is drawn here, which is what finds these
            var inView = _client.ResolveDependency<IOverlayManager>().GetOverlay<DreamViewOverlay>().EntitiesInView;
            inView.Clear();
            inView.Add(entityManager.GetEntity(GetNetEntity(eye)));

            string[] names = ["own_verb", "say", "carried_verb", "holder_verb"];
            var verbs = verbSystem.GetExecutableVerbs().Where(verb => names.Contains(verb.VerbInfo.GetCommandName()))
                .Select(verb => (verb.VerbInfo.GetCommandName(), verb.Src.Entity));
            var expected = new[] {
                ("own_verb", GetNetEntity(mob)), ("say", GetNetEntity(mob)), ("carried_verb", GetNetEntity(carried)),
                ("holder_verb", GetNetEntity(holder))
            };
            Assert.That(verbs, Is.EquivalentTo(expected));

            // Once each, also if they're in view
            foreach (var movable in new[] { mob, carried, holder })
                inView.Add(entityManager.GetEntity(GetNetEntity(movable)));
            Assert.That(verbs, Is.EquivalentTo(expected));
            inView.RemoveWhere(entity => entity != entityManager.GetEntity(GetNetEntity(eye)));

            // This is how commands and macros find what to run
            Assert.That(verbSystem.FindVerbWithCommandName("say")?.Src.Entity, Is.EqualTo(GetNetEntity(mob)));

            verbSystem.ExecuteVerb("own_verb", []);
            verbSystem.ExecuteVerb("say", ["hello"]);
            verbSystem.ExecuteVerb("carried_verb", []);
            verbSystem.ExecuteVerb("holder_verb", []);
        });
        await RunTicksSync(_client, _server, 10);

        await _server.WaitAssertion(() => {
            foreach (var used in new[] { mob, carried, holder })
                Assert.That(used.GetVariable("name"), Is.EqualTo(new DreamValue("used")), used.ObjectDefinition.Type);
            Assert.That(mob.GetVariable("desc"), Is.EqualTo(new DreamValue("hello")));
            Assert.That(eye.GetVariable("name"), Is.Not.EqualTo(new DreamValue("used")));
        });

        return;

        NetEntity GetNetEntity(DreamObjectMovable movable) =>
            _server.ResolveDependency<IEntityManager>().GetNetEntity(movable.Entity);
    }
}
