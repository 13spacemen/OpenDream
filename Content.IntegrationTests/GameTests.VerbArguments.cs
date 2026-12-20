using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenDreamClient;
using OpenDreamClient.Interface;
using OpenDreamRuntime;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;
using OpenDreamRuntime.Resources;
using OpenDreamShared.Dream;
using OpenDreamShared.Network.Messages;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;

namespace Content.IntegrationTests;

public sealed partial class GameTests {
    private const string Cancelled = "(not run)";
    private static readonly object CancelButton = new(), NoneButton = new();

    private DreamObjectMob _argsMob;
    private readonly List<DreamObject> _argAtoms = new();
    private readonly List<(DreamValueType Types, string Message, string[] Choices)> _argPrompts = new();
    private Queue<object> _argAnswers = new();

    /// <summary>
    /// The arguments of verbs that are picked from a list. What's expected here is what BYOND 516.1689 does.
    /// </summary>
    [Test]
    public async Task VerbArgumentsFromLists() {
        await SetUpVerbArguments();

        // A list that only the server has. The second Tester has the name of the first, so there's only one of them.
        Assert.That(await RunArgsVerb("mob_in_global", [], "Human"), Is.EqualTo("/mob/args/human Human"));
        AssertAsked(DreamValueType.Mob, "M", "Tester", "Human", "Big Ben");
        Assert.That(await RunArgsVerb("mob_in_global", [], CancelButton), Is.EqualTo(Cancelled));

        // The type only says what kind of thing it is
        await RunArgsVerb("human_in_global", [], "Human");
        AssertAsked(DreamValueType.Mob, "M", "Tester", "Human", "Big Ben");

        Assert.That(await RunArgsVerb("mob_or_obj", [], "ball"), Is.EqualTo("/obj/args_thing ball"));
        AssertAsked(DreamValueType.Mob | DreamValueType.Obj, "A", "Tester", "Human", "Big Ben", "ball");
        Assert.That(await RunArgsVerb("untyped_in", [], "7"), Is.EqualTo("num 7"));
        AssertAsked(DreamValueType.Anything, "A", "Tester", "Human", "Big Ben", "ball", "some text", "7");

        Assert.That(await RunArgsVerb("in_constants", [], "show it"), Is.EqualTo("text show it"));
        AssertAsked(DreamValueType.Anything, "task", "write", "show it", "delete");
        Assert.That(await RunArgsVerb("in_src_proc", [], "card two"), Is.EqualTo("text card two"));
        Assert.That(await RunArgsVerb("in_src_contents", []), Is.EqualTo("/obj/args_thing pocketed")); // The only thing there

        // Without asking
        Assert.That(await RunArgsVerb("in_one", []), Is.EqualTo("text only"));
        Assert.That(await RunArgsVerb("with_null", []), Is.EqualTo("text explosion"));
        Assert.That(_argPrompts, Is.Empty);

        // Doesn't run, and says so
        Assert.That(await RunArgsVerb("in_none", []), Is.EqualTo(Cancelled));
        Assert.That(_argPrompts, Is.Empty);
        AssertProblem("nothing to choose from");

        // There's a "None" button too, also for a single choice
        Assert.That(await RunArgsVerb("nullable", [], "b"), Is.EqualTo("text b"));
        AssertAsked(DreamValueType.Null, "task", "a", "b");
        Assert.That(await RunArgsVerb("nullable", [], NoneButton), Is.EqualTo("null"));
        Assert.That(await RunArgsVerb("nullable", [], CancelButton), Is.EqualTo(Cancelled));
        Assert.That(await RunArgsVerb("with_default", [], NoneButton), Is.EqualTo("text b"));
        Assert.That(await RunArgsVerb("with_default", [], "a"), Is.EqualTo("text a"));

        // What's in view, which is also what there is without a list
        Assert.That(await RunArgsVerb("in_view", []), Is.EqualTo("/obj/args_thing ball"));
        Assert.That(await RunArgsVerb("without_list", [], "ball"), Is.EqualTo("/obj/args_thing ball"));
        AssertAsked(DreamValueType.Obj, "O", "pocketed", "ball");
        Assert.That(await RunArgsVerb("anything_without_list", [], "ball"), Is.EqualTo("/obj/args_thing ball"));

        // The list is ignored
        Assert.That(await RunArgsVerb("text_in", [], "zz"), Is.EqualTo("text zz"));
        AssertAsked(DreamValueType.Text, "task", null);

        Assert.That(await RunArgsVerb("several", [], "2", "other", 5f), Is.EqualTo("text 2, text other, num 5"));
        Assert.That(_argPrompts[1].Choices, Is.EqualTo(new[] { "2", "other" }));
        Assert.That(await RunArgsVerb("several", [], "2", CancelButton), Is.EqualTo(Cancelled));

        Assert.That(await RunArgsVerb("just_text", [], "hello"), Is.EqualTo("text hello"));
        Assert.That(await RunArgsVerb("just_text", [], CancelButton), Is.EqualTo(Cancelled));
    }

    /// <summary>
    /// Arguments that come with the verb, from the right click menu or the command bar. They have to be in the list.
    /// </summary>
    [Test]
    public async Task GivenVerbArgumentsAreInList() {
        await SetUpVerbArguments();

        ClientObjectReference tester = default, ball = default, farThing = default, turf = default;
        await _server.WaitPost(() => {
            var dreamManager = _server.ResolveDependency<DreamManager>();
            _server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((5, 5), 2, out var farTurf);

            tester = dreamManager.GetClientReference(_argsMob);
            ball = dreamManager.GetClientReference(CreateArgsAtom("/obj/args_thing", _argsMob.Loc, "near"));
            farThing = dreamManager.GetClientReference(CreateArgsAtom("/obj/args_thing", farTurf, "far"));
            turf = dreamManager.GetClientReference(farTurf);
        });
        await RunTicksSync(_client, _server, 5);

        // Right clicked
        Assert.That(await RunArgsVerb("mob_in_global", [tester]), Is.EqualTo("/mob/args Tester"));
        Assert.That(await RunArgsVerb("atom_in_world", [farThing]), Is.EqualTo("/obj/args_thing far"));
        Assert.That(await RunArgsVerb("atom_in_world", [turf]), Is.EqualTo("/turf turf"));
        Assert.That(await RunArgsVerb("turf_in_world", [turf]), Is.EqualTo("/turf turf"));
        Assert.That(await RunArgsVerb("in_view", [ball]), Is.EqualTo("/obj/args_thing near"));
        Assert.That(await RunArgsVerb("without_list", [ball]), Is.EqualTo("/obj/args_thing near"));
        Assert.That(await RunArgsVerb("anything_without_list", [ball]), Is.EqualTo("/obj/args_thing near"));
        Assert.That(_argPrompts, Is.Empty);

        // Not in the list, or of another type
        foreach (var (verb, target) in new[] {
                     ("mob_in_global", ball), ("mob_or_obj", ball), ("in_view", farThing), ("without_list", farThing),
                     ("turf_in_world", farThing), ("in_constants", ball)
                 }) {
            Assert.That(await RunArgsVerb(verb, [target]), Is.EqualTo(Cancelled), verb);
            AssertProblem("not valid");
        }

        // Typed
        static VerbSystem.VerbArgChoice Name(string name) => new(name);
        Assert.That(await RunArgsVerb("mob_in_global", [Name("human")]), Is.EqualTo("/mob/args/human Human"));
        Assert.That(await RunArgsVerb("mob_in_global", [Name("big-ben")]), Is.EqualTo("/mob/args Big Ben"));
        Assert.That(await RunArgsVerb("several", [Name("1"), Name("1"), 3f]), Is.EqualTo("text 1, text 1, num 3"));
        Assert.That(await RunArgsVerb("nullable", [null]), Is.EqualTo("null"));

        foreach (var (verb, given) in new (string, object)[] {
                     ("mob_in_global", Name("hum")), ("mob_in_global", Name("Unseen")), ("mob_in_global", Name("ball")),
                     ("mob_in_global", null), ("mob_in_global", "Human"), ("in_constants", "write"), ("just_text", Name("write"))
                 }) {
            Assert.That(await RunArgsVerb(verb, [given]), Is.EqualTo(Cancelled), $"{verb} {given}");
            AssertProblem("not valid");
        }
    }

    /// <summary>
    /// Of a list with too many names to look through, only those that have what the player enters are sent
    /// </summary>
    [Test]
    public async Task LongVerbArgumentListsAreFiltered() {
        await SetUpVerbArguments();
        await _server.WaitPost(() => {
            for (int i = 0; i < VerbSystem.VerbChoicesEvent.MaxNames + 20; i++)
                CreateArgsAtom("/obj/args_thing", _argsMob.Loc, $"crate {i}");
        });

        Assert.That(await RunArgsVerb("atom_in_world", [], "Missing", "", " CRATE 51", "crate 517"), Is.EqualTo("/obj/args_thing crate 517"));
        Assert.That(_argPrompts, Has.Count.EqualTo(4));
        Assert.That(_argPrompts.Take(3).Select(prompt => (prompt.Types, prompt.Choices)), Is.All.EqualTo((DreamValueType.Text, (string[])null)));
        Assert.That(_argPrompts[1].Message, Does.Contain("Missing"));
        Assert.That(_argPrompts[3].Choices, Is.EquivalentTo(new[] { "crate 51" }.Concat(Enumerable.Range(510, 10).Select(i => $"crate {i}"))));

        Assert.That(await RunArgsVerb("atom_in_world", [], CancelButton), Is.EqualTo(Cancelled));
        Assert.That(await RunArgsVerb("movable_in_world", [], "big", "Big Ben"), Is.EqualTo("/mob/args Big Ben"));

        // The 75 turfs have the same name
        Assert.That(await RunArgsVerb("turf_in_world", [], "turf"), Is.AnyOf("/turf turf", "/turf/border border"));
    }

    /// <summary>
    /// Files that the player picks for a verb or an input(), which the client sends once the server asks for them
    /// </summary>
    [Test]
    public async Task VerbArgumentsFromFiles() {
        await SetUpVerbArguments();
        var interfaceManager = (DummyDreamInterfaceManager)_client.ResolveDependency<IDreamInterfaceManager>();
        var sound = Encoding.UTF8.GetBytes("a sound");
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

        async Task<string> RunWithFile(string verb, string name, byte[] data, params object[] answers) {
            interfaceManager.PickedFile = name == null ? null : (name, data);
            return await RunArgsVerb(verb, [], answers);
        }

        Assert.That(await RunWithFile("a_sound", "song.ogg", sound), Is.EqualTo("file song.ogg"));
        Assert.That(await RunWithFile("optional_sound", "song.ogg", sound), Is.EqualTo("file song.ogg"));
        Assert.That(await RunWithFile("an_icon", "icon.png", png), Is.EqualTo("file icon.png"));
        Assert.That(await RunWithFile("a_file", "icon.png", sound, "2"), Is.EqualTo("file icon.png 7 a sound, text 2")); // Any file
        Assert.That(await RunWithFile("a_file", "C:\\dir/notes.txt", sound, "1"), Is.EqualTo("file notes.txt 7 a sound, text 1"));

        // Characters that can't be in a name on every system, or would be HTML in a game's chat
        Assert.That(await RunWithFile("a_sound", "a<b>\n\"c\".ogg", sound), Is.EqualTo("file a_b___c_.ogg"));

        // It isn't the server's file of that name
        Assert.That(await RunWithFile("same_name", "verb_argument_test.txt", sound), Is.EqualTo("0 0 1 0 the server's\n"));

        // The same one again
        var resourceManager = _server.ResolveDependency<DreamResourceManager>();
        await _server.WaitAssertion(() => {
            var resource = resourceManager.CreateUploadedResource("song.ogg", sound, true);
            Assert.That(resource, Is.SameAs(resourceManager.CreateUploadedResource("song.ogg", sound.ToArray(), true)));
            Assert.That(resource, Is.Not.SameAs(resourceManager.CreateUploadedResource("song2.ogg", sound, true)));
            Assert.That(resourceManager.TryLoadResource("song.ogg", out _), Is.False, "It isn't the server's file of that name");
        });

        // They cancelled
        Assert.That(await RunWithFile("a_sound", null, null), Is.EqualTo(Cancelled));
        Assert.That(interfaceManager.CommandProblems, Is.Empty);

        // AllowUpload() refuses it, it isn't a sound or icon, or it's empty
        foreach (var (verb, name, data) in new[] {
                     ("a_sound", "refused.ogg", sound), ("a_sound", "song.txt", sound), ("a_sound", "song.ogg", []),
                     ("an_icon", "icon.dmi", sound), ("an_icon", "song.ogg", sound)
                 }) {
            Assert.That(await RunWithFile(verb, name, data), Is.EqualTo(Cancelled), name);
            AssertProblem("not valid");
        }

        // The client says it has a file that it doesn't
        Assert.That(await RunArgsVerb("a_sound", [new FileUpload(1234, "song.ogg", 5)]), Is.EqualTo(Cancelled));
        AssertProblem("not valid");

        var uploads = _client.ResolveDependency<FileUploadManager>();
        Assert.That(await RunPrompt(DreamValueType.File, () => uploads.Add("icon.png", png)), Is.EqualTo("file icon.png"));
        Assert.That(await RunPrompt(DreamValueType.Null, () => null), Is.EqualTo("null"));

        // Anything but a file or null, which only a modified client gives. A path would be a file on the server.
        Assert.That(await RunPrompt(DreamValueType.Text, () => "icon.png"), Is.EqualTo("null"));
        Assert.That(await RunPrompt(DreamValueType.Num, () => 5f), Is.EqualTo("null"));
        Assert.That(await RunArgsVerb("a_sound", ["song.ogg"]), Is.EqualTo(Cancelled));
        AssertProblem("not valid");

        async Task<string> RunPrompt(DreamValueType type, Func<object> getAnswer) {
            void Answer(MsgPrompt prompt) {
                Assert.That(prompt.Types, Is.EqualTo(DreamValueType.Null | DreamValueType.Icon));

                // Answers to other questions, which are ignored
                var netManager = _client.ResolveDependency<IClientNetManager>();
                netManager.ClientSendMessage(new MsgMeasureTextResponse { PromptId = prompt.PromptId, Width = 5, Height = 5 });
                netManager.ClientSendMessage(new MsgSoundQueryResponse { PromptId = prompt.PromptId, Sounds = [] });

                netManager.ClientSendMessage(new MsgPromptResponse {
                    PromptId = prompt.PromptId, Type = type, Value = getAnswer()
                });
            }

            interfaceManager.PromptReceived += Answer;
            try {
                return await RunArgsVerb("ask_for_icon", [], Array.Empty<object>());
            } finally {
                interfaceManager.PromptReceived -= Answer;
            }
        }
    }

    /// <summary>
    /// What a name stood for when the player got the list is what they pick, even if something else has that name by then
    /// </summary>
    [Test]
    public async Task PickedVerbArgumentIsWhatWasOffered() {
        await SetUpVerbArguments();
        DreamObjectMovable first = null, second = null;
        Action<DreamValueType, object> answer = null;
        var interfaceManager = (DummyDreamInterfaceManager)_client.ResolveDependency<IDreamInterfaceManager>();

        // Answers once something happened to the first mouse
        async Task<string> PickMouse(Action whileOpen) {
            await _server.WaitPost(() => {
                first = CreateArgsAtom("/mob/args", _argsMob.Loc, "mouse");
                second = CreateArgsAtom("/mob/args/human", _argsMob.Loc, "mouse");
                SetArgsMobs(new(first), new(second), new(_argsMob));
            });

            interfaceManager.VerbArgumentPrompted -= AnswerVerbArgument;
            interfaceManager.VerbArgumentPrompted += KeepOpen;
            try {
                await RunArgsVerb("mob_in_global", []);
            } finally {
                interfaceManager.VerbArgumentPrompted -= KeepOpen;
                interfaceManager.VerbArgumentPrompted += AnswerVerbArgument;
            }

            await _server.WaitPost(whileOpen);
            await _client.WaitPost(() => answer(DreamValueType.Num, 0f));
            await RunTicksSync(_client, _server, 10);

            var result = string.Empty;
            await _server.WaitPost(() => {
                using var desc = _argsMob.GetVariable("desc");
                result = desc.MustGetValueAsString();
            });
            return result;
        }

        void KeepOpen(DreamValueType types, string message, string[] choices, Action<DreamValueType, object> onClose) {
            Assert.That(choices, Is.EqualTo(new[] { "mouse", "Tester" }));
            answer = onClose;
        }

        Assert.That(await PickMouse(() => { }), Is.EqualTo("/mob/args mouse"));
        Assert.That(interfaceManager.CommandProblems, Is.Empty);

        // It's still the same one under another name
        Assert.That(await PickMouse(() => first.SetVariable("name", new DreamValue("rat"))), Is.EqualTo("/mob/args rat"));

        // The second mouse is never hit instead
        Assert.That(await PickMouse(() => first.Delete()), Is.EqualTo(Cancelled));
        AssertProblem("mouse (no longer there)");
        Assert.That(await PickMouse(() => SetArgsMobs(new(second), new(_argsMob))), Is.EqualTo(Cancelled));
        AssertProblem("mouse (no longer there)");

        // Typed, it's whichever has the name now
        Assert.That(await RunArgsVerb("mob_in_global", [new VerbSystem.VerbArgChoice("mouse")]), Is.EqualTo("/mob/args/human mouse"));

        // A list that the server didn't send, or forgot
        Assert.That(await RunArgsVerb("mob_in_global", [new VerbSystem.VerbArgChoice("mouse", 12345)]), Is.EqualTo(Cancelled));
    }

    /// <summary>
    /// A modified client can use the list of one argument for another that takes other types
    /// </summary>
    [Test]
    public async Task PickedVerbArgumentIsOfRightType() {
        const int requestId = 777;

        await SetUpVerbArguments();
        ClientObjectReference src = default;
        int? verbId = null;
        await _server.WaitPost(() => {
            src = _server.ResolveDependency<DreamManager>().GetClientReference(_argsMob);
            verbId = _argsMob.GetProc("mob_or_obj").VerbId;
        });

        await _client.WaitPost(() => _client.ResolveDependency<IEntityManager>().EntityNetManager.SendSystemNetworkMessage(
            new VerbSystem.RequestVerbChoicesEvent(requestId, src, verbId.Value, [], string.Empty)));
        await RunTicksSync(_client, _server, 10);

        var ball = new VerbSystem.VerbArgChoice("ball", requestId);
        Assert.That(await RunArgsVerb("mob_or_obj", [ball]), Is.EqualTo("/obj/args_thing ball"));
        Assert.That(await RunArgsVerb("untyped_in", [ball]), Is.EqualTo("/obj/args_thing ball")); // Takes anything
        Assert.That(await RunArgsVerb("mob_in_global", [ball]), Is.EqualTo(Cancelled));
        AssertProblem("not valid: ball");
    }

    private void SetArgsMobs(params DreamValue[] mobs) {
        _server.ResolveDependency<DreamObjectTree>().TryGetGlobalProc("args_set_mobs", out var setMobs);
        DreamThread.Run(setMobs, null, null, mobs).Dispose();
    }

    private async Task SetUpVerbArguments() {
        await _server.WaitPost(() => {
            var connection = _server.ResolveDependency<DreamManager>().Connections.Single(c => c.Session != null);
            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((3, 3), 3, out var turf));
            Assert.That(_server.ResolveDependency<IDreamMapManager>().TryGetTurfAt((1, 1), 1, out var farTurf));

            var previousAtoms = _argAtoms.ToArray(); // Of the test before this one
            _argAtoms.Clear();

            _argsMob = (DreamObjectMob)CreateArgsAtom("/mob/args", turf, "Tester");
            var unseen = CreateArgsAtom("/mob/args", turf, "Unseen");
            unseen.SetVariable("invisibility", new DreamValue(100));
            var ball = CreateArgsAtom("/obj/args_thing", turf, "ball");
            CreateArgsAtom("/obj/args_thing", _argsMob, "pocketed");

            SetArgsMobs(new(_argsMob), new(CreateArgsAtom("/mob/args", farTurf, "Tester")),
                new(CreateArgsAtom("/mob/args/human", farTurf, "Human")), new(unseen), new(CreateArgsAtom("/mob/args", farTurf, "Big Ben")),
                new(ball), new("some text"), DreamValue.Null, new(7f));
            connection.Mob = _argsMob;
            foreach (var atom in previousAtoms.Reverse()) // What's in another was made after it
                atom.Delete();
        });

        var interfaceManager = (DummyDreamInterfaceManager)_client.ResolveDependency<IDreamInterfaceManager>();
        interfaceManager.VerbArgumentPrompted -= AnswerVerbArgument;
        interfaceManager.VerbArgumentPrompted += AnswerVerbArgument;
        await RunTicksSync(_client, _server, 10);
    }

    private DreamObjectMovable CreateArgsAtom(string type, DreamObject loc, string name) {
        var objectTree = _server.ResolveDependency<DreamObjectTree>();
        var created = objectTree.CreateObject<DreamObjectMovable>(objectTree.GetTreeEntry(type));

        created.InitSpawn(new(new DreamValue(loc)));
        created.SetVariable("name", new DreamValue(name));
        _argAtoms.Add(created);
        return created;
    }

    private void AnswerVerbArgument(DreamValueType types, string message, string[] choices, Action<DreamValueType, object> onClose) {
        _argPrompts.Add((types, message, choices));
        if (!_argAnswers.TryDequeue(out var answer))
            throw new Exception($"Asked for {message} without an answer: {string.Join(", ", choices ?? [])}");

        if (answer == CancelButton) {
            onClose(DreamValueType.Null, null);
        } else if (answer == NoneButton) {
            Assert.That(types & DreamValueType.Null, Is.Not.Zero, "There's no such button");
            onClose(DreamValueType.Anything, null);
        } else if (choices != null) {
            Assert.That(choices, Does.Contain(answer));
            onClose(DreamValueType.Num, (float)Array.IndexOf(choices, (string)answer));
        } else {
            onClose(answer is float ? DreamValueType.Num : DreamValueType.Text, answer);
        }
    }

    /// <summary>
    /// Runs a verb of the test's mob like the player would, and gives what the verb got
    /// </summary>
    private async Task<string> RunArgsVerb(string name, object[] given, params object[] answers) {
        var interfaceManager = (DummyDreamInterfaceManager)_client.ResolveDependency<IDreamInterfaceManager>();
        var verbSystem = _client.ResolveDependency<IEntityManager>().System<ClientVerbSystem>();
        ClientObjectReference src = default;
        int? verbId = null;

        _argPrompts.Clear();
        _argAnswers = new(answers);
        interfaceManager.CommandProblems.Clear();

        await _server.WaitPost(() => {
            src = _server.ResolveDependency<DreamManager>().GetClientReference(_argsMob);
            verbId = _argsMob.GetProc(name).VerbId;
            _argsMob.SetVariable("desc", new DreamValue(Cancelled));
        });
        Assert.That(verbId, Is.Not.Null);

        await _client.WaitPost(() => verbSystem.ExecuteVerb(src, verbId.Value, given));
        await RunTicksSync(_client, _server, 10 + 5 * answers.Length);
        Assert.That(_argAnswers, Is.Empty, "Wasn't asked for everything");

        foreach (var problem in interfaceManager.CommandProblems)
            TestContext.Out.WriteLine($"{name}: {problem}");

        var result = string.Empty;
        await _server.WaitPost(() => {
            using var desc = _argsMob.GetVariable("desc");
            result = desc.MustGetValueAsString();
        });

        return result;
    }

    private void AssertAsked(DreamValueType types, string message, params string[] choices) {
        Assert.That(_argPrompts, Has.Count.EqualTo(1));
        Assert.That((_argPrompts[0].Types, _argPrompts[0].Message), Is.EqualTo((types, message)));
        Assert.That(_argPrompts[0].Choices, Is.EqualTo(choices));
    }

    private void AssertProblem(string problem) {
        var interfaceManager = (DummyDreamInterfaceManager)_client.ResolveDependency<IDreamInterfaceManager>();
        Assert.That(interfaceManager.CommandProblems, Has.Count.EqualTo(1));
        Assert.That(interfaceManager.CommandProblems[0], Does.Contain(problem));
    }
}
