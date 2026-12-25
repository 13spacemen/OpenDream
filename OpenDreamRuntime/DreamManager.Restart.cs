using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using DMCompiler.Json;
using OpenDreamRuntime.Objects.Types;
using OpenDreamRuntime.Procs.Native;
using OpenDreamRuntime.Rendering;
using OpenDreamRuntime.Replays;
using OpenDreamShared;
using OpenDreamShared.Network.Messages;
using OpenDreamShared.Rendering;
using Robust.Server;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace OpenDreamRuntime;

// world.Reboot(): the world is loaded again from scratch while the server and everyone's connection stay up, as in BYOND

/// <summary>
/// Raised on the server once a world and everything in it is gone, before the next one is loaded.
/// Entity systems forget what they knew about it.
/// </summary>
public sealed class WorldUnloadedEvent : EntityEventArgs;

public sealed partial class DreamManager {
    [Dependency] private WalkManager _walkManager = default!;

    /// <summary>
    /// What to load once this tick's procs have run, if the world is restarting
    /// </summary>
    private DreamCompiledJson? _restartWith;

    /// <summary>
    /// Players of the last world that aren't in this one yet, as their client is still clearing the last one away,
    /// and the stat panel each has open. Their window stays as it is.
    /// </summary>
    private readonly Dictionary<NetUserId, string?> _rejoining = new();

    // Who waits for a proc of this world to return
    private readonly HashSet<TaskCompletionSource<string?>> _connectingCalls = new();
    private readonly HashSet<TaskCompletionSource<DreamValue>> _topicCalls = new();

    /// <summary>
    /// Starts the world over at the end of this tick's procs, if that can be done without starting the server again
    /// </summary>
    /// <returns>False if the server has to be started again instead</returns>
    public bool TryRestart() {
        if (_restartWith != null)
            return true;

        if (!Initialized || !_config.GetCVar(OpenDreamCVars.RebootInProcess))
            return false;
        if (_config.GetCVar(OpenDreamCVars.DebugAdapterLaunched) != 0) // It has its own idea of what's loaded
            return false;

        // The game may have been compiled again since. Read it while there's still a world to go on with.
        DreamCompiledJson? json;
        try {
            if (!TryReadJson(_jsonPath, out json))
                return false;
        } catch (Exception e) {
            _sawmill.Error($"Can't restart the world with {_jsonPath}: {e.Message}");
            return false;
        }

        if (!IsVersionCompatible(json)) {
            _sawmill.Info("The game was compiled for another version of OpenDream, so the server has to be started again");
            return false;
        }

        // Clients that the launcher started have the resources in their download, by ID
        if (!_dreamResourceManager.HasSameResources(json.Resources ?? [])) {
            _sawmill.Info("The game's resources changed, so the server has to be started again for clients to download them");
            return false;
        }

        _restartWith = json;

        // Right away, as in BYOND. The other procs of this tick still run after it.
        WorldInstance.SpawnProc("Del").Dispose();
        return true;
    }

    private void Restart(DreamCompiledJson json) {
        var stopwatch = Stopwatch.StartNew();
        ICommonSession[] players;

        _restartWith = null;
        try {
            players = UnloadWorld();
            _dreamResourceManager.Restart();
            LoadWorld(json);
            StartWorld();
        } catch (Exception e) {
            _sawmill.Error($"The world couldn't be restarted, so the server has to be started again: {e}");
            Initialized = false;
            IoCManager.Resolve<IBaseServer>().Shutdown("The world couldn't be restarted");
            return;
        }

        foreach (var player in players)
            _ = Rejoin(player);

        _sawmill.Info($"Restarted the world in {stopwatch.ElapsedMilliseconds} ms with {players.Length} player(s)");
    }

    /// <summary>
    /// Gets rid of the world and everything in it
    /// </summary>
    /// <returns>Everyone who's connected</returns>
    private ICommonSession[] UnloadWorld() {
        var players = _playerManager.Sessions.Where(session => session.Status is SessionStatus.Connected or SessionStatus.InGame).ToArray();

        // Every proc dies where it is. Only client/Del() and mob/Logout() still run, and whatever else that deletes.
        _procScheduler.Reset();
        var statPanels = _connections.ToDictionary(pair => pair.Key, pair => pair.Value.SelectedStatPanel);
        foreach (var connection in _connections.Values.ToArray()) {
            try {
                connection.HandleDisconnection();
            } catch (Exception e) { // Everyone else's round shouldn't end over one player
                _sawmill.Error($"Exception while logging out '{connection.Key}' to restart the world: {e}");
            }
        }

        ByondApi.ByondApi.Update();
        ByondApi.ByondApi.Reset();
        _procScheduler.Reset();
        _walkManager.Reset();

        // Nothing would answer these anymore
        foreach (var call in _connectingCalls)
            call.TrySetCanceled();
        foreach (var call in _topicCalls)
            call.TrySetResult(DreamValue.Null);
        _connectingCalls.Clear();
        _topicCalls.Clear();

        DreamObjectSavefile.CloseAll(forGood: true);
        IoCManager.Resolve<DreamReplayRecorder>().EndRound();

        _connections.Clear();
        _rejoining.Clear();
        foreach (var player in players) {
            _playerManager.SetAttachedEntity(player, null);
            if (player.Status == SessionStatus.InGame) // The others join once they've loaded the interface
                _rejoining.Add(player.UserId, statPanels.GetValueOrDefault(player.UserId));
        }

        Initialized = false;
        WorldInstance = null!;
        Globals = [];
        GlobalNames = new();
        Clients.Clear();
        LastDMException = null;

        _entityManager.FlushEntities();
        _atomManager.Reset();
        _entityManager.EventBus.RaiseEvent(EventSource.Local, new WorldUnloadedEvent());
        _entityManager.EntityNetManager?.SendSystemNetworkMessage(new WorldRestartedEvent());

        return players;
    }

    /// <summary>
    /// Has a player of the last world join this one, as if they had just connected
    /// </summary>
    private async Task Rejoin(ICommonSession player) {
        string? refusal;
        try {
            refusal = await GetConnectingRefusal(player.UserId, player.Name, player.Channel.RemoteEndPoint.Address);
        } catch (TaskCanceledException) {
            return; // The world restarted again, which has them join that one
        }

        if (player.Status is not (SessionStatus.Connected or SessionStatus.InGame))
            return; // Left in the meantime

        if (refusal != null) {
            player.Channel.Disconnect(refusal);
            return;
        }

        SendSkin(player, _playerSkins.GetValueOrDefault(player.UserId), worldRestarted: true);
        _view3DRules.SendTo(player.Channel);
    }

    /// <summary>
    /// Asks /world/opendream_key() for a player's key, for when they're in, and /world/IsBanned() about them under it.
    /// BYOND doesn't ask the latter about anyone playing from the server's own computer.
    /// </summary>
    /// <returns>What to tell them if they may not join, or null if they may</returns>
    /// <exception cref="TaskCanceledException">The world restarted before it answered</exception>
    private async Task<string?> GetConnectingRefusal(NetUserId userId, string userName, IPAddress ip) {
        if (!Initialized) // The world may still be waiting for the debugger to start it
            return null;

        var key = await GetKey(userId, userName);
        if (key == null)
            return "The server couldn't look up your account. Try again later.";
        if (key != userName)
            _sawmill.Info($"'{userName}' plays as '{key}'");

        var ckey = DreamProcNativeHelpers.Ckey(key);
        foreach (var (otherId, connection) in _connections) {
            if (otherId != userId && connection.Session != null && DreamProcNativeHelpers.Ckey(connection.Key) == ckey) {
                _sawmill.Info($"Denied access to '{userName}': '{connection.Key}' is already connected");
                return $"Someone is already playing as {key}.";
            }
        }

        if (!IPAddress.IsLoopback(ip)) {
            var address = DreamConnection.GetAddressText(ip);
            var refusal = await GetBanRefusal(key, address);
            if (refusal != null) {
                _sawmill.Info($"Denied access to '{key}' connecting from {address}");
                return refusal;
            }
        }

        _keysAtConnect[userId] = key;
        return null;
    }
}
