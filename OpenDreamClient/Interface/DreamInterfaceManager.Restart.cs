using System.Linq;
using OpenDreamShared.Network.Messages;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace OpenDreamClient.Interface;

// world.Reboot(): the server starts its world over while we stay connected. As in BYOND the windows are left as they are,
// with what the chat says and what winset() changed, but any prompt closes.
internal sealed partial class DreamInterfaceManager {
    /// <summary>
    /// How long to wait for the last world to go away
    /// </summary>
    private static readonly TimeSpan LeaveTimeout = TimeSpan.FromSeconds(10);

    [Dependency] private IGameTiming _gameTiming = default!;

    /// <summary>
    /// The maps of the last world, until they're gone and we join the next one
    /// </summary>
    private List<EntityUid>? _oldMaps;

    private TimeSpan _leftWorldAt;

    private void LeaveRestartedWorld(int firstRuntimeResource) {
        DismissPrompts();
        _soundEngine.StopAllChannels();
        _uploadManager.Clear();
        _dreamResource.ForgetRuntimeResources(firstRuntimeResource);

        var maps = new List<EntityUid>();
        var query = _entityManager.AllEntityQueryEnumerator<MapComponent>();
        while (query.MoveNext(out var map, out _)) {
            if (!_entityManager.IsClientSide(map))
                maps.Add(map);
        }

        _oldMaps = maps;
        _leftWorldAt = _gameTiming.RealTime;
    }

    /// <summary>
    /// Joins the restarted world once the last one's maps are gone. The new ones have the same IDs, so there can't be both.
    /// </summary>
    private void JoinRestartedWorld() {
        if (_oldMaps == null)
            return;
        if (_gameTiming.RealTime - _leftWorldAt < LeaveTimeout && _oldMaps.Any(map => !_entityManager.Deleted(map)))
            return;

        _oldMaps = null;
        _netManager.ClientSendMessage(new MsgAckLoadInterface());
    }

    /// <summary>How many questions from the server are waiting for an answer</summary>
    public int OpenPromptCount => _openPrompts.Count;

    private void DismissPrompts() {
        foreach (var prompt in _openPrompts.ToArray())
            prompt.Dismiss();
    }
}
