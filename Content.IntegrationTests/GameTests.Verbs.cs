using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient;
using OpenDreamClient.Input.ContextMenu;
using OpenDreamClient.Rendering;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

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
            var mapManager = _server.ResolveDependency<IDreamMapManager>();
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);

            Assert.That(mapManager.TryGetTurfAt((3, 3), 1, out var eyeTurf));
            Assert.That(mapManager.TryGetTurfAt((3, 3), 2, out var mobTurf));
            eye = CreateMovable("/mob/with_verb", eyeTurf);
            holder = CreateMovable("/obj/holder", mobTurf);
            mob = CreateMovable("/mob/with_verb", holder);
            carried = CreateMovable("/obj/carried", mob);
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
    }

    /// <summary>
    /// The right click menu has the clicked object's "set src in ..." verbs, which is what objs have by default, and those
    /// that take it as an argument. It left out "set src in usr", so suit sensors couldn't be set from there.
    /// </summary>
    [Test]
    public async Task RightClickMenuListsVerbs() {
        DreamObjectMovable mob = null, carried = null, onFloor = null;

        await _server.WaitAssertion(() => {
            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((3, 3), 1, out var turf));
            mob = CreateMovable("/mob/in_menu", turf);
            carried = CreateMovable("/obj/in_menu", mob);
            onFloor = CreateMovable("/obj/in_menu", turf);

            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
            connection.Mob = (DreamObjectMob)mob;
            connection.Eye = mob;
        });
        await RunTicksSync(_client, _server, 10);

        await _client.WaitAssertion(() => {
            // Nothing is drawn here, which is what finds it
            var inView = _client.ResolveDependency<IOverlayManager>().GetOverlay<DreamViewOverlay>().EntitiesInView;
            inView.Clear();
            inView.Add(_client.ResolveDependency<IEntityManager>().GetEntity(GetNetEntity(onFloor)));

            Assert.Multiple(() => {
                Assert.That(GetMenu(carried).Select(button => button.Text), Is.EqualTo(new[] {
                    "menu default", "menu in usr", "menu in view", "menu in world", "menu no category", "menu obj", "menu text"
                }));
                Assert.That(GetMenu(onFloor).Select(button => button.Text), Is.EqualTo(new[] {
                    "menu in view", "menu in world", "menu obj"
                }));
                Assert.That(GetMenu(mob), Is.Empty);
            });

            Press(GetMenu(carried).Single(button => button.Text == "menu in usr"));
        });
        await RunTicksSync(_client, _server, 10);

        await _server.WaitAssertion(() => {
            Assert.That(carried.GetVariable("name"), Is.EqualTo(new DreamValue("used")));
            Assert.That(onFloor.GetVariable("name"), Is.Not.EqualTo(new DreamValue("used")));
        });

        return;

        Button[] GetMenu(DreamObjectMovable target) {
            var verbSystem = _client.ResolveDependency<IEntityManager>().System<ClientVerbSystem>();
            var popup = new VerbMenuPopup(verbSystem, 0, new ClientObjectReference(GetNetEntity(target)));

            return Descendants(popup).OfType<Button>()
                .Where(button => button.Text is not ("Debug Icon" or "RT ViewVariables")).ToArray(); // In debug builds
        }

        IEnumerable<Control> Descendants(Control control) =>
            control.Children.SelectMany(child => Descendants(child).Prepend(child));

        void Press(Button button) {
            var onPressed = typeof(BaseButton).GetField("OnPressed", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(button);
            ((Action<BaseButton.ButtonEventArgs>)onPressed)!.Invoke(null);
        }
    }

    /// <summary>
    /// A "set src in oview()" verb works only on what usr sees: not from inside something, or behind what's opaque.
    /// It was treated as orange(), so a player in a closet or a cryo cell could use the machines outside of it.
    /// </summary>
    [Test]
    public async Task ViewVerbsNeedSight() {
        await _server.WaitAssertion(() => {
            var mapManager = _server.ResolveDependency<IDreamMapManager>();
            var objectTree = _server.ResolveDependency<DreamObjectTree>();
            var verbSystem = _server.ResolveDependency<IEntityManager>().System<ServerVerbSystem>();
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
            var canExecute = typeof(ServerVerbSystem).GetMethod("CanExecute", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var definition = objectTree.GetTreeEntry("/obj/view_target").ObjectDefinition;
            var inOView = definition.GetProc("in_oview");
            var inORange = definition.GetProc("in_orange");

            bool CanUse(DreamObject src, DreamProc verb) => (bool)canExecute.Invoke(verbSystem, [connection, src, verb])!;

            Assert.That(mapManager.TryGetTurfAt((2, 2), 3, out var mobTurf));
            Assert.That(mapManager.TryGetTurfAt((3, 2), 3, out var middleTurf));
            Assert.That(mapManager.TryGetTurfAt((4, 2), 3, out var farTurf));
            var mob = (DreamObjectMob)CreateMovable("/mob/test", mobTurf);
            var target = CreateMovable("/obj/view_target", farTurf);
            connection.Mob = mob;

            Assert.Multiple(() => {
                Assert.That(CanUse(target, inOView), Is.True, "In plain sight");
                Assert.That(CanUse(target, inORange), Is.True);
            });

            var blocker = CreateMovable("/obj/view_blocker", middleTurf);
            Assert.Multiple(() => {
                Assert.That(CanUse(target, inOView), Is.False, "Behind something opaque");
                Assert.That(CanUse(target, inORange), Is.True);
            });
            blocker.Delete();

            var holder = CreateMovable("/obj/holder", mobTurf);
            mob.SetVariable("loc", new DreamValue(holder));
            Assert.That(CanUse(target, inOView), Is.False, "From inside something");

            connection.Mob = null; // Deleting their mob would disconnect them
            mob.Delete();
            target.Delete();
            holder.Delete();
        });
    }

    /// <summary>
    /// Turfs can have verbs too. The client didn't offer them, so nobody could use space2003's engine injectors.
    /// </summary>
    [Test]
    public async Task TurfsHaveVerbs() {
        ClientObjectReference near = new((4, 3), 1), far = new((5, 3), 1), below = new((3, 3), 1), plain = new((2, 3), 1);
        DreamObjectMovable mob = null;

        await _server.WaitAssertion(() => {
            var mapManager = _server.ResolveDependency<IDreamMapManager>();
            var definition = _server.ResolveDependency<DreamObjectTree>().GetTreeEntry("/turf/with_verb").ObjectDefinition;

            foreach (var position in new Vector2i[] { (3, 3), (4, 3), (5, 3) }) {
                Assert.That(mapManager.TryGetTurfAt(position, 1, out var turf));
                mapManager.SetTurf(turf, definition, new());
            }

            Assert.That(mapManager.TryGetTurfAt((3, 3), 1, out var mobTurf));
            mob = CreateMovable("/mob/test", mobTurf);
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
            connection.Mob = (DreamObjectMob)mob;
            connection.Eye = mob;
        });
        await RunTicksSync(_client, _server, 10);

        await _client.WaitAssertion(() => {
            var verbSystem = _client.ResolveDependency<IEntityManager>().System<ClientVerbSystem>();
            string[] GetVerbs(ClientObjectReference turf) => verbSystem.GetExecutableVerbs()
                .Where(verb => verb.Src.Equals(turf)).Select(verb => verb.VerbInfo.Name).Order().ToArray();

            Assert.Multiple(() => {
                Assert.That(GetVerbs(near), Is.EqualTo(new[] { "turf_in_oview" }));
                Assert.That(GetVerbs(below), Is.EqualTo(new[] { "turf_in_oview", "turf_usr_loc" }));
                Assert.That(GetVerbs(far), Is.Empty, "Too far away");
                Assert.That(GetVerbs(plain), Is.Empty);
                Assert.That(verbSystem.GetExecutableVerbs(near).Select(verb => verb.VerbInfo.Name), Is.EqualTo(new[] { "turf_in_oview" }));
            });

            var (id, src, _) = verbSystem.GetExecutableVerbs(near).Single();
            verbSystem.ExecuteVerb(src, id, []);
        });
        await RunTicksSync(_client, _server, 10);

        await _server.WaitAssertion(() => {
            var mapManager = _server.ResolveDependency<IDreamMapManager>();
            Assert.That(mapManager.TryGetTurfAt((4, 3), 1, out var used));
            Assert.That(mapManager.TryGetTurfAt((5, 3), 1, out var unused));
            Assert.That(used.GetVariable("name"), Is.EqualTo(new DreamValue("used")));
            Assert.That(unused.GetVariable("name"), Is.Not.EqualTo(new DreamValue("used")));

            var definition = _server.ResolveDependency<DreamObjectTree>().GetTreeEntry("/turf").ObjectDefinition;
            foreach (var position in new Vector2i[] { (3, 3), (4, 3), (5, 3) }) {
                Assert.That(mapManager.TryGetTurfAt(position, 1, out var turf));
                mapManager.SetTurf(turf, definition, new());
            }
        });
    }

    /// <summary>oview() and orange() leave out usr, so a verb in those isn't offered for ourselves</summary>
    [Test]
    public async Task OViewVerbsAreForOthers() {
        DreamObjectMovable mob = null, other = null;
        NetEntity mobEntity = default, otherEntity = default;

        await _server.WaitAssertion(() => {
            var mapManager = _server.ResolveDependency<IDreamMapManager>();
            Assert.That(mapManager.TryGetTurfAt((3, 3), 1, out var mobTurf));
            Assert.That(mapManager.TryGetTurfAt((4, 3), 1, out var otherTurf));
            mob = CreateMovable("/mob/with_verb", mobTurf);
            other = CreateMovable("/mob/with_verb", otherTurf);
            var entityManager = _server.ResolveDependency<IEntityManager>();
            mobEntity = entityManager.GetNetEntity(mob.Entity);
            otherEntity = entityManager.GetNetEntity(other.Entity);
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
            connection.Mob = (DreamObjectMob)mob;
            connection.Eye = mob;
        });
        await RunTicksSync(_client, _server, 10);

        await _client.WaitAssertion(() => {
            var entityManager = _client.ResolveDependency<IEntityManager>();
            var verbSystem = entityManager.System<ClientVerbSystem>();
            string[] GetVerbs(NetEntity entity) {
                // Nothing is drawn here, so the client doesn't know what's in view by itself
                return verbSystem.GetExecutableVerbs(entities: [entityManager.GetEntity(entity)])
                    .Where(verb => verb.Src.Equals(new ClientObjectReference(entity))).Select(verb => verb.VerbInfo.Name)
                    .Where(name => name is "others_verb" or "anyones_verb").Order().ToArray();
            }

            Assert.Multiple(() => {
                Assert.That(GetVerbs(mobEntity), Is.EqualTo(new[] { "anyones_verb" }));
                Assert.That(GetVerbs(otherEntity), Is.EqualTo(new[] { "anyones_verb", "others_verb" }));
            });
        });

        await _server.WaitPost(() => other.Delete()); // Deleting the mob would disconnect the client
    }

    private DreamObjectMovable CreateMovable(string type, DreamObject loc) {
        var objectTree = _server.ResolveDependency<DreamObjectTree>();
        var created = objectTree.CreateObject<DreamObjectMovable>(objectTree.GetTreeEntry(type));
        created.InitSpawn(new(new DreamValue(loc)));
        return created;
    }

    private NetEntity GetNetEntity(DreamObjectMovable movable) =>
        _server.ResolveDependency<IEntityManager>().GetNetEntity(movable.Entity);
}
