using System.Linq;
using System.Threading.Tasks;
using OpenDreamClient.Interface;
using OpenDreamClient.Rendering;
using OpenDreamShared;
using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Asynchronous;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace OpenDreamClient;

public sealed partial class ClientVerbSystem : VerbSystem {
    /// <summary>
    /// The 3D view's verbs, which the client runs itself, and the arguments each gives <see cref="View3DControls.Run"/>.
    /// Their IDs count down from -1.
    /// </summary>
    private static readonly (string Name, string[] Arguments)[] View3DVerbs = [
        ("3D View: On/Off", []),
        ("3D View: Follow Facing", ["follow"]),
        ("3D View: Turn Left", ["ccw"]),
        ("3D View: Turn Right", ["cw"])
    ];

    /// <summary>How far away the turfs can be that are searched for verbs, whatever the verbs' range is</summary>
    private const int MaxTurfVerbRange = 10;

    /// <summary>
    /// How many seconds go by between looks at which verbs can be executed. What's in reach changes with every step, and
    /// nothing says so.
    /// </summary>
    private const float RefreshInterval = 0.2f;

    [Dependency] private IDreamInterfaceManager _interfaceManager = default!;
    [Dependency] private FileUploadManager _uploadManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private ClientAppearanceSystem _appearanceSystem = default!;
    [Dependency] private ITaskManager _taskManager = default!;
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private TransformSystem _transformSystem = default!;
    [Dependency] private ClientMobSystem _clientMobSystem = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;

    private EntityQuery<TransformComponent> _xformQuery;
    private EntityQuery<DMISpriteComponent> _spriteQuery;
    private EntityQuery<DreamMobSightComponent> _sightQuery;

    private readonly Dictionary<int, VerbInfo> _verbs = new();
    private List<int>? _clientVerbs;
    private string _view3DCategory = string.Empty;
    private readonly HashSet<string> _lobbyVerbs = new(StringComparer.OrdinalIgnoreCase);

    // What IsInLobby() was last worked out from, and what it was
    private ImmutableAppearance? _lobbyAppearance;
    private int _lobbyVerbCount;
    private bool _inLobby;

    private float _sinceRefresh;

    public override void Initialize() {
        _spriteQuery = _entityManager.GetEntityQuery<DMISpriteComponent>();
        _sightQuery = _entityManager.GetEntityQuery<DreamMobSightComponent>();
        _xformQuery = _entityManager.GetEntityQuery<TransformComponent>();

        SubscribeNetworkEvent<WorldRestartedEvent>(_ => Shutdown());
        SubscribeNetworkEvent<AllVerbsEvent>(OnAllVerbsEvent);
        SubscribeNetworkEvent<RegisterVerbEvent>(OnRegisterVerbEvent);
        SubscribeNetworkEvent<UpdateClientVerbsEvent>(OnUpdateClientVerbsEvent);
        SubscribeNetworkEvent<VerbChoicesEvent>(OnVerbChoicesEvent);
        SubscribeNetworkEvent<InvalidVerbArgumentEvent>(OnInvalidVerbArgumentEvent);

        Subs.CVar(_configurationManager, OpenDreamCVars.View3DVerbCategory, category => {
            _view3DCategory = category;
            if (_clientVerbs != null)
                RefreshVerbs();
        }, true);
        Subs.CVar(_configurationManager, OpenDreamCVars.View3DLobbyVerbs, verbs => {
            _lobbyVerbs.Clear();
            _lobbyVerbs.UnionWith(verbs.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            _lobbyAppearance = null;
        }, true);
    }

    public override void FrameUpdate(float frameTime) {
        _sinceRefresh += frameTime;
        if (_sinceRefresh >= RefreshInterval && _clientVerbs != null)
            RefreshVerbs();
    }

    public override void Shutdown() {
        _verbs.Clear();
        _clientVerbs = null;
        _choiceRequests.Clear();
        _lobbyAppearance = null;
    }

    /// <summary>
    /// Ask the server to execute a verb with the given arguments
    /// </summary>
    /// <param name="src">The target of the verb</param>
    /// <param name="verbId">ID of the verb to execute</param>
    /// <param name="arguments">Arguments to the verb. Asks the user for those that are missing.</param>
    /// <remarks>The server will not execute the verb if the arguments are invalid</remarks> // TODO: I think the server actually just errors, fix that
    public async void ExecuteVerb(ClientObjectReference src, int verbId, IReadOnlyList<object?> arguments) {
        if (TryRunView3DVerb(verbId))
            return;

        if (await PromptVerbArguments(src, verbId, arguments) is { } values) // Null if they cancelled
            RaiseNetworkEvent(new ExecuteVerbEvent(src, verbId, values));
    }

    /// <summary>
    /// Execute the verb with the given command-name, as when it's typed or clicked in a verb panel.
    /// If objects with different names have it, asks the user which one to execute it on.
    /// </summary>
    /// <param name="commandName">Command-name of the verb</param>
    /// <param name="arguments">Arguments to the verb. Asks the user for those that are missing.</param>
    public void ExecuteVerb(string commandName, IReadOnlyList<object?> arguments) {
        var choices = FindVerbsWithCommandName(commandName);
        if (choices.Length == 0)
            return;

        if (choices.Length == 1) {
            ExecuteVerb(choices[0].Src, choices[0].Id, arguments);
            return;
        }

        var names = choices.Select(choice => _appearanceSystem.GetNameUnformatted(choice.Src)).ToArray();
        _interfaceManager.PromptList(choices[0].VerbInfo.Name, string.Empty, string.Empty, true, names, (_, response) => {
            if (response is float index) // Null if they cancelled
                ExecuteVerb(choices[(int)index].Src, choices[(int)index].Id, arguments);
        });
    }

    public void StartRepeatingVerb(ClientObjectReference src, int verbId) {
        if (TryRunView3DVerb(verbId)) // Once is enough
            return;

        RaiseNetworkEvent(new RegisterRepeatVerbEvent(src, verbId));
    }

    public void StopRepeatingVerb(ClientObjectReference src, int verbId) {
        if (verbId < 0)
            return;

        RaiseNetworkEvent(new UnregisterRepeatVerbEvent(src, verbId));
    }

    /// <summary>
    /// Runs a verb if it's one of the 3D view's, and tells the player what it did if the game has a default output
    /// </summary>
    private bool TryRunView3DVerb(int verbId) {
        if (verbId >= 0)
            return false;

        var result = View3DControls.Run(_configurationManager, View3DVerbs[-1 - verbId].Arguments);
        _interfaceManager.DefaultOutput?.Output(result, null);
        return true;
    }

    /// <summary>
    /// Whether the player is in the lobby: their mob has one of the verbs in opendream.view3d_lobby_verbs
    /// </summary>
    public bool IsInLobby() {
        if (!_spriteQuery.TryGetComponent(_playerManager.LocalEntity, out var sprite) || sprite.Icon.Appearance is not { } appearance)
            return false;
        if (ReferenceEquals(appearance, _lobbyAppearance) && _verbs.Count == _lobbyVerbCount)
            return _inLobby;

        _lobbyAppearance = appearance;
        _lobbyVerbCount = _verbs.Count;
        _inLobby = false;
        foreach (var verbId in appearance.Verbs) {
            // BYOND shows the underscores in a verb's name as spaces, unless it's given another
            _inLobby |= _verbs.TryGetValue(verbId, out var verb) && _lobbyVerbs.Contains(verb.GetCommandName().Replace('_', '-'));
        }

        return _inLobby;
    }

    public IEnumerable<VerbInfo> GetAllVerbs() {
        return _verbs.Values;
    }

    /// <summary>
    /// Find all the verbs the client is currently capable of executing
    /// </summary>
    /// <param name="ignoreHiddenAttr">Whether to ignore "set hidden = TRUE"</param>
    /// <param name="entities">The entities to look for verbs on, or null for all those in view</param>
    /// <returns>The ID, src, and information of every executable verb</returns>
    public IEnumerable<(int Id, ClientObjectReference Src, VerbInfo VerbInfo)> GetExecutableVerbs(bool ignoreHiddenAttr = false, HashSet<EntityUid>? entities = null) {
        sbyte? seeInvisibility = null;
        if (_sightQuery.TryGetComponent(_clientMobSystem.Mob, out var mobSight))
            seeInvisibility = mobSight.SeeInvisibility;

        // First, the verbs attached to our client
        if (_clientVerbs != null) {
            foreach (var verbId in _clientVerbs) {
                if (!_verbs.TryGetValue(verbId, out var verb))
                    continue;
                if (verb.IsHidden(ignoreHiddenAttr, seeInvisibility ?? 0))
                    continue; // TODO: How do invisible client verbs work when you don't have a mob?

                yield return (verbId, ClientObjectReference.Client, verb);
            }

            if (!string.IsNullOrWhiteSpace(_view3DCategory)) {
                for (var i = 0; i < View3DVerbs.Length; i++) {
                    yield return (-1 - i, ClientObjectReference.Client, new VerbInfo {
                        Name = View3DVerbs[i].Name,
                        Category = _view3DCategory,
                        Accessibility = VerbAccessibility.Usr,
                        Arguments = []
                    });
                }
            }
        }

        // Then, the verbs on our mob and the objects around us. The server only lets us use them from our mob, wherever our eye is.
        var usr = _clientMobSystem.Mob;
        foreach (var entity in entities ?? GetEntitiesWithVerbs(usr)) {
            if (!_spriteQuery.TryGetComponent(entity, out var sprite))
                continue;
            if (sprite.Icon.Appearance is not { } appearance)
                continue;

            foreach (var verbId in appearance.Verbs) {
                if (!_verbs.TryGetValue(verbId, out var verb))
                    continue;
                if (verb.IsHidden(ignoreHiddenAttr, seeInvisibility ?? 0))
                    continue;

                // Check the verb's "set src" allows us to execute this
                switch (verb.Accessibility) {
                    case VerbAccessibility.Usr: {
                        if (entity != usr)
                            continue;

                        break;
                    }
                    case VerbAccessibility.InUsr: {
                        if (_transformSystem.GetParentUid(entity) != usr)
                            continue;

                        break;
                    }
                    case VerbAccessibility.UsrLoc: {
                        if (usr is null)
                            continue;
                        if (_transformSystem.GetParentUid(usr.Value) != entity)
                            continue;

                        break;
                    }
                    case VerbAccessibility.UsrGroup: {
                        // TODO implement mob.group
                        break;
                    }
                    case VerbAccessibility.InWorld: {
                        break;
                    }
                    case VerbAccessibility.View:
                    case VerbAccessibility.InView:
                    case VerbAccessibility.OView:
                    case VerbAccessibility.InOView:
                    case VerbAccessibility.Range:
                    case VerbAccessibility.InRange:
                    case VerbAccessibility.ORange:
                    case VerbAccessibility.InORange: {
                        if(usr is null)
                            continue;
                        if(verb.Range < 0)
                            continue;
                        if(entity == usr && verb.Accessibility.IsO()) // It's only others that are in oview() and orange()
                            continue;

                        var usrUid = usr;
                        var srcUid = entity;

                        if(!_xformQuery.TryGetComponent(usrUid, out var usrXform) || !_xformQuery.TryGetComponent(srcUid, out var srcXform))
                            continue;

                        if(usrXform.GridUid != srcXform.GridUid)
                            continue;
                        if(usrXform.ParentUid == srcXform.ParentUid) {
                            var usrPos = _transformSystem.GetWorldPosition(usrXform);
                            var srcPos = _transformSystem.GetWorldPosition(srcXform);

                            if(usrPos != srcPos && (Math.Abs(usrPos.X - srcPos.X) > verb.Range || Math.Abs(usrPos.Y - srcPos.Y) > verb.Range))
                                continue;
                        } else {
                            if(srcXform.ParentUid == usrUid) {
                                if(verb.Accessibility.IsO())
                                    continue;
                            } else if(usrXform.ParentUid != srcUid)
                                continue;
                        }

                        if(verb.Accessibility.IsView()) {
                            // Unlike range(), view() leaves out what we can't see
                            if(appearance.Invisibility > seeInvisibility)
                                continue;

                            // On the map, nothing behind walls or in the dark. The server checks this too.
                            if(srcXform.ParentUid == srcXform.GridUid && usrXform.ParentUid == srcXform.ParentUid &&
                               _overlayManager.GetOverlay<DreamViewOverlay>().SeesTileOf(srcUid, usrUid.Value) == false)
                                continue;
                        }

                        break;
                    }
                }

                var src = new ClientObjectReference(_entityManager.GetNetEntity(entity));
                yield return (verbId, src, verb);
            }
        }

        if (entities == null) {
            foreach (var verb in GetExecutableTurfVerbs(ignoreHiddenAttr, seeInvisibility ?? 0))
                yield return verb;
        }

        // TODO: Areas
    }

    /// <summary>
    /// Find the verbs of the turfs around our mob that the client is currently capable of executing
    /// </summary>
    private IEnumerable<(int Id, ClientObjectReference Src, VerbInfo VerbInfo)> GetExecutableTurfVerbs(bool ignoreHiddenAttr, sbyte seeInvisibility) {
        if (_clientMobSystem.Mob is not { } usr || !_xformQuery.TryGetComponent(usr, out var usrTransform))
            yield break;
        if (usrTransform.GridUid is not { } gridUid || usrTransform.ParentUid != gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            yield break; // Not on a turf

        var range = 0;
        foreach (var verb in _verbs.Values)
            range = Math.Max(range, Math.Min(verb.Range, MaxTurfVerbRange));

        var viewOverlay = _overlayManager.GetOverlay<DreamViewOverlay>();
        var usrTile = _mapSystem.WorldToTile(gridUid, grid, _transformSystem.GetWorldPosition(usrTransform));
        var z = (int)usrTransform.MapID;

        for (var x = -range; x <= range; x++) {
            for (var y = -range; y <= range; y++) {
                var tile = usrTile + new Vector2i(x, y);
                var src = new ClientObjectReference(tile, z);
                if (!_appearanceSystem.TryGetAppearance(src, out var appearance))
                    continue;

                foreach (var verbId in appearance.Verbs) {
                    if (!_verbs.TryGetValue(verbId, out var verb) || verb.IsHidden(ignoreHiddenAttr, seeInvisibility))
                        continue;

                    var accessibility = verb.Accessibility;
                    if (accessibility == VerbAccessibility.UsrLoc) {
                        if (tile != usrTile)
                            continue;
                    } else if (accessibility.IsView() || accessibility.IsRange()) {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) > verb.Range)
                            continue;
                        if (accessibility.IsView() && (appearance.Invisibility > seeInvisibility || viewOverlay.SeesTile(tile, usr) == false))
                            continue;
                    } else if (accessibility != VerbAccessibility.InWorld) { // A turf is never usr, or in it
                        continue;
                    }

                    yield return (verbId, src, verb);
                }
            }
        }
    }

    /// <summary>
    /// Everything in view, and also our mob, what it carries and what it's in. Those can be far from our eye.
    /// </summary>
    private IEnumerable<EntityUid> GetEntitiesWithVerbs(EntityUid? mob) {
        var inView = _overlayManager.GetOverlay<DreamViewOverlay>().EntitiesInView;
        foreach (var entity in inView)
            yield return entity;

        if (!_xformQuery.TryGetComponent(mob, out var mobTransform))
            yield break;

        if (!inView.Contains(mob.Value))
            yield return mob.Value;
        if (!inView.Contains(mobTransform.ParentUid))
            yield return mobTransform.ParentUid;

        var contents = mobTransform.ChildEnumerator;
        while (contents.MoveNext(out var item)) {
            if (!inView.Contains(item))
                yield return item;
        }
    }

    /// <summary>
    /// Find all the verbs the client is currently capable of executing on the given target
    /// </summary>
    /// <param name="target">The target of the verb</param>
    /// <returns>The ID, src, and information of every executable verb</returns>
    public IEnumerable<(int Id, ClientObjectReference Src, VerbInfo VerbInfo)> GetExecutableVerbs(ClientObjectReference target) {
        foreach (var verb in GetExecutableVerbs()) {
            // The target's own verbs show if the user picks their src, which is every "set src in ..."
            if (verb.Src.Equals(target) && verb.VerbInfo.Accessibility.IsIn()) {
                yield return verb;
                continue;
            }

            DreamValueType? targetType = verb.VerbInfo.GetTargetType();
            if (targetType == null)
                continue;

            if (targetType == DreamValueType.Anything) {
                yield return verb;
            } else {
                switch (target.Type) {
                    case ClientObjectReference.RefType.Entity:
                        var entity = _entityManager.GetEntity(target.Entity);
                        var isMob = _entityManager.HasComponent<DreamMobSightComponent>(entity);

                        if ((targetType & DreamValueType.Mob) != 0x0 && isMob)
                            yield return verb;
                        if ((targetType & DreamValueType.Obj) != 0x0 && !isMob)
                            yield return verb;

                        break;
                    case ClientObjectReference.RefType.Turf:
                        if ((targetType & DreamValueType.Turf) != 0x0)
                            yield return verb;

                        break;
                }
            }
        }
    }

    /// <summary>
    /// Look for a verb with the given command-name that the client can execute
    /// </summary>
    /// <param name="commandName">Command-name to look for</param>
    /// <returns>The ID, target, and verb information if a verb was found</returns>
    public (int Id, ClientObjectReference Src, VerbInfo VerbInfo)? FindVerbWithCommandName(string commandName) {
        var choices = FindVerbsWithCommandName(commandName);

        return choices.Length != 0 ? choices[0] : null;
    }

    private (int Id, ClientObjectReference Src, VerbInfo VerbInfo)[] FindVerbsWithCommandName(string commandName) {
        // Most commands are the user's own verbs. Those come first, so there's no need to go through everything in view then.
        HashSet<EntityUid> user = _clientMobSystem.Mob is { } mob ? [mob] : [];
        var verbs = GetExecutableVerbs(true, user).Where(verb => verb.VerbInfo.GetCommandName() == commandName);
        if (verbs.All(verb => verb.VerbInfo.Accessibility.IsIn()))
            verbs = GetExecutableVerbs(true).Where(verb => verb.VerbInfo.GetCommandName() == commandName);

        return GetChoices(verbs, GetDistance, _appearanceSystem.GetNameUnformatted);
    }

    /// <summary>
    /// How far a verb's src is from the user's mob in tiles. What the mob carries comes before the mob itself,
    /// and that before anything on its tile.
    /// </summary>
    private int GetDistance(ClientObjectReference src) {
        if (src.Type == ClientObjectReference.RefType.Turf) {
            if (!_xformQuery.TryGetComponent(_clientMobSystem.Mob, out var mobTransform))
                return int.MaxValue;

            var turfOffset = new Vector2(src.TurfX, src.TurfY) - _transformSystem.GetWorldPosition(mobTransform);
            return (int)MathF.Round(Math.Max(Math.Abs(turfOffset.X), Math.Abs(turfOffset.Y)));
        }

        var entity = _entityManager.GetEntity(src.Entity);
        if (_clientMobSystem.Mob is not { } mob || !_xformQuery.TryGetComponent(entity, out var xform))
            return int.MaxValue;
        if (xform.ParentUid == mob)
            return -2;
        if (entity == mob)
            return -1;

        var offset = _transformSystem.GetWorldPosition(xform) - _transformSystem.GetWorldPosition(mob);
        return (int)MathF.Round(Math.Max(Math.Abs(offset.X), Math.Abs(offset.Y)));
    }

    /// <summary>
    /// Which of the verbs with the same command-name to execute. As in BYOND, that's the user's own one, or else the client's,
    /// or else the first with a "set src = ...". If there are none of those, the user picks one of the objects that have it
    /// by its name. Of objects with the same name that's the nearest one, and the oldest of those equally near.
    /// </summary>
    /// <param name="verbs">Verbs with the same command-name</param>
    /// <param name="getDistance">Gives how far a verb's src is from the user</param>
    /// <param name="getName">Gives the name of a verb's src</param>
    /// <returns>The verbs to choose from. Only one if there's no choice, none if there are no verbs.</returns>
    public static (int Id, ClientObjectReference Src, VerbInfo VerbInfo)[] GetChoices(
        IEnumerable<(int Id, ClientObjectReference Src, VerbInfo VerbInfo)> verbs,
        Func<ClientObjectReference, int> getDistance, Func<ClientObjectReference, string> getName) {
        const int own = 0, client = 1, automatic = 2, picked = 3; // In the order they're preferred in

        var choices = verbs.OrderBy(verb => verb.Src.Entity).GroupBy(verb => { // The oldest object is the first
            if (verb.Src.Type == ClientObjectReference.RefType.Client)
                return client;
            if (verb.VerbInfo.Accessibility.IsIn())
                return picked;

            return verb.VerbInfo.Accessibility == VerbAccessibility.Usr ? own : automatic;
        }).MinBy(group => group.Key);

        if (choices == null)
            return [];

        return choices.Key == picked
            ? choices.GroupBy(verb => getName(verb.Src), StringComparer.OrdinalIgnoreCase)
                .Select(sameName => sameName.MinBy(verb => getDistance(verb.Src))).ToArray()
            : [choices.First()];
    }

    private void OnAllVerbsEvent(AllVerbsEvent e) {
        _verbs.EnsureCapacity(e.Verbs.Count);

        for (int i = 0; i < e.Verbs.Count; i++) {
            var verb = e.Verbs[i];

            _verbs[i] = verb;
        }

        _interfaceManager.DefaultInfo?.RefreshVerbs(this);
    }

    private void OnRegisterVerbEvent(RegisterVerbEvent e) {
        // A verb registered while this client was connecting arrives here and in the AllVerbsEvent too
        _verbs[e.VerbId] = e.VerbInfo;
    }

    private void OnUpdateClientVerbsEvent(UpdateClientVerbsEvent e) {
        _clientVerbs = e.VerbIds;
        _interfaceManager.DefaultInfo?.RefreshVerbs(this);
    }

    public void RefreshVerbs() {
        _sinceRefresh = 0;
        _interfaceManager.DefaultInfo?.RefreshVerbs(this);
    }
}
