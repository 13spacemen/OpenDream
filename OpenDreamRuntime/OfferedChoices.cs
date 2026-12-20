using OpenDreamRuntime.Objects.Types;

namespace OpenDreamRuntime;

/// <summary>
/// What the names stood for in the lists that a player is picking verb arguments from. By the time they pick "mouse",
/// that mouse can be gone and the name can be another one's. This doesn't keep them alive.
/// </summary>
public sealed class OfferedChoices {
    /// <summary>How many lists to remember. More than anyone has open, but the client decides how many it asks for.</summary>
    private const int MaxLists = 8;

    private readonly List<(int RequestId, Dictionary<string, WeakReference<DreamObjectAtom>?> Choices)> _lists = new();

    /// <param name="requestId">The client's ID of its request for the list</param>
    /// <param name="choices">The names sent to the client, and the atoms they stand for. Null for anything else, which is found by its name.</param>
    public void Add(int requestId, Dictionary<string, WeakReference<DreamObjectAtom>?> choices) {
        _lists.RemoveAll(list => list.RequestId == requestId);
        if (_lists.Count >= MaxLists)
            _lists.RemoveAt(0);

        _lists.Add((requestId, choices));
    }

    /// <summary>
    /// Finds what the player picked from a list
    /// </summary>
    /// <param name="requestId">The client's ID of its request for the list</param>
    /// <param name="name">The name it picked</param>
    /// <param name="picked">The atom, or null if it's something else</param>
    /// <returns>False if the atom was deleted, or the name wasn't in the list</returns>
    public bool TryGet(int requestId, string name, out DreamObjectAtom? picked) {
        picked = null;

        foreach (var (listId, choices) in _lists) {
            if (listId == requestId)
                return choices.TryGetValue(name, out var reference) &&
                       (reference == null || (reference.TryGetTarget(out picked) && picked is { Deleted: false, Deleting: false }));
        }

        return false;
    }

    public void Clear() {
        _lists.Clear();
    }
}
