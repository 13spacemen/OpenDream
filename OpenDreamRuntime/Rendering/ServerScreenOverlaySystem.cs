using System.Linq;
using OpenDreamRuntime.Map;
using OpenDreamRuntime.Objects.Types;
using OpenDreamRuntime.Replays;
using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace OpenDreamRuntime.Rendering;

public sealed partial class ServerScreenOverlaySystem : SharedScreenOverlaySystem {
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private ServerAppearanceSystem _appearanceSystem = default!;
    [Dependency] private DreamReplayRecorder _replayRecorder = default!;
    [Dependency] private ViewSubscriberSystem _viewSubscriber = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IDreamMapManager _dreamMapManager = default!;
    [Dependency] private DreamManager _dreamManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;

    /// <summary>
    /// For each screen object with turfs in its vis_contents (a camera console's view), an entity among those turfs.
    /// The clients with that screen object see from it, so PVS sends them what's on the turfs.
    /// </summary>
    private readonly Dictionary<EntityUid, VisTurfViewer> _visTurfViewers = new();

    private sealed class VisTurfViewer(EntityUid entity) {
        public readonly EntityUid Entity = entity;
        public readonly HashSet<ICommonSession> Sessions = new();
    }

    public override void Initialize() {
        base.Initialize();
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown() {
        base.Shutdown();
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    /// <summary>
    /// A client that leaves no longer sees anything's turfs. Its screen objects aren't removed one by one:
    /// its connection loses its session first.
    /// </summary>
    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e) {
        if (e.NewStatus != SessionStatus.Disconnected)
            return;

        foreach (var (screenObject, viewer) in _visTurfViewers.ToArray()) {
            if (viewer.Sessions.Remove(e.Session) && viewer.Sessions.Count == 0)
                RemoveVisTurfViewer(screenObject);
        }
    }

    public void AddScreenObject(DreamConnection connection, DreamObjectMovable screenObject) {
        if (connection.Session is null)
            return;

        _pvsOverride.AddForceSend(screenObject.Entity, connection.Session);
        _appearanceSystem.AddOverrideViewer(screenObject.Entity, connection.Session);
        if (screenObject.SpriteComponent.Appearance?.VisTurfs is { Length: > 0 } visTurfs &&
            UpdateVisTurfViewer(screenObject.Entity, visTurfs) is { } viewer)
            SubscribeToViewer(viewer, connection.Session);

        NetEntity ent = _entityManager.GetNetEntity(screenObject.Entity);
        var ev = new AddScreenObjectEvent(ent);
        _replayRecorder.RecordClientEvent(connection.Session, ev);
        RaiseNetworkEvent(ev, connection.Session.Channel);
    }

    public void RemoveScreenObject(DreamConnection connection, DreamObjectMovable screenObject) {
        if (connection.Session is null)
            return;

        _pvsOverride.RemoveForceSend(screenObject.Entity, connection.Session);
        _appearanceSystem.RemoveOverrideViewer(screenObject.Entity, connection.Session);
        if (_visTurfViewers.TryGetValue(screenObject.Entity, out var viewer) && viewer.Sessions.Remove(connection.Session)) {
            _viewSubscriber.RemoveViewSubscriber(viewer.Entity, connection.Session);

            // Nobody sees the turfs anymore
            if (viewer.Sessions.Count == 0)
                RemoveVisTurfViewer(screenObject.Entity);
        }

        NetEntity ent = _entityManager.GetNetEntity(screenObject.Entity);
        var ev = new RemoveScreenObjectEvent(ent);
        _replayRecorder.RecordClientEvent(connection.Session, ev);
        RaiseNetworkEvent(ev, connection.Session.Channel);
    }

    /// <summary>
    /// Keeps what's on the turfs in a screen object's vis_contents sent to the clients that have it in their screen
    /// </summary>
    public void UpdateVisTurfs(DreamObjectMovable screenObject, IReadOnlyList<VisTurf> visTurfs) {
        if (visTurfs.Count == 0) {
            RemoveVisTurfViewer(screenObject.Entity);
            return;
        }

        // Only a screen object needs it, its vis_contents are drawn wherever the client is.
        // Something on the map with turfs in its vis_contents is only seen near those turfs anyway.
        List<ICommonSession>? sessions = null;
        foreach (var connection in _dreamManager.Connections) {
            if (connection.Session != null && connection.Client?.Screen.ContainsKey(new(screenObject)) is true)
                (sessions ??= new()).Add(connection.Session);
        }

        if (sessions == null) {
            RemoveVisTurfViewer(screenObject.Entity);
            return;
        }

        if (UpdateVisTurfViewer(screenObject.Entity, visTurfs) is not { } viewer)
            return;

        foreach (var session in sessions)
            SubscribeToViewer(viewer, session);
    }

    private void SubscribeToViewer(VisTurfViewer viewer, ICommonSession session) {
        if (viewer.Sessions.Add(session))
            _viewSubscriber.AddViewSubscriber(viewer.Entity, session);
    }

    /// <summary>
    /// Puts the viewer of a screen object's vis_contents turfs among them, making it if there isn't one
    /// </summary>
    /// <returns>The viewer, or null if the turfs aren't on the map</returns>
    private VisTurfViewer? UpdateVisTurfViewer(EntityUid screenObject, IReadOnlyList<VisTurf> visTurfs) {
        // The middle of the turfs on the first one's z-level. PVS sends what's around it, further than a camera sees.
        var z = visTurfs[0].Z;
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        foreach (var turf in visTurfs) {
            if (turf.Z != z)
                continue;

            minX = Math.Min(minX, turf.X);
            minY = Math.Min(minY, turf.Y);
            maxX = Math.Max(maxX, turf.X);
            maxY = Math.Max(maxY, turf.Y);
        }

        if (z < 1 || z > _dreamMapManager.Levels) {
            RemoveVisTurfViewer(screenObject);
            return null;
        }

        var zLevel = _dreamMapManager.GetZLevelEntity(z);
        var center = new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f); // Where a movable on that turf would be

        if (_visTurfViewers.TryGetValue(screenObject, out var viewer) && !TerminatingOrDeleted(viewer.Entity)) {
            if (Transform(viewer.Entity).ParentUid != zLevel)
                _transform.SetParent(viewer.Entity, zLevel);

            _transform.SetWorldPosition(viewer.Entity, center);
            return viewer;
        }

        viewer = new VisTurfViewer(Spawn(null, new EntityCoordinates(zLevel, Vector2.Zero)));
        _transform.SetWorldPosition(viewer.Entity, center);
        _visTurfViewers[screenObject] = viewer;
        return viewer;
    }

    private void RemoveVisTurfViewer(EntityUid screenObject) {
        if (!_visTurfViewers.Remove(screenObject, out var viewer))
            return;

        foreach (var session in viewer.Sessions)
            _viewSubscriber.RemoveViewSubscriber(viewer.Entity, session);

        QueueDel(viewer.Entity);
    }

    /// <summary>
    /// The event that adds something in client.screen, for a replay recording that starts after it was added
    /// </summary>
    public AddScreenObjectEvent? MakeAddEvent(DreamValue screenValue) {
        if (!screenValue.TryGetValueAsDreamObject<DreamObjectMovable>(out var screenObject))
            return null;

        return new AddScreenObjectEvent(_entityManager.GetNetEntity(screenObject.Entity));
    }
}
