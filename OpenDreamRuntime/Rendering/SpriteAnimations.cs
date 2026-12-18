using System.Linq;
using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;

namespace OpenDreamRuntime.Rendering;

/// <summary>
/// The animate() calls on a sprite that clients still have to play. Clients that come to see the sprite later get them too.
/// </summary>
public sealed class SpriteAnimations {
    /// <summary>
    /// How long to keep what's over. What replaces it may continue from it, and the same tick's other calls come after it.
    /// </summary>
    private static readonly TimeSpan KeepTime = TimeSpan.FromSeconds(1);

    /// <summary>The time of the last call</summary>
    public TimeSpan LastTime { get; private set; }

    /// <summary>Whether DM changed the appearance after the last call</summary>
    public bool ChangedSince;

    private readonly List<Sequence> _sequences = new();

    /// <param name="call">The call to add</param>
    /// <param name="start">Its start appearance, which stays registered for as long as it's needed</param>
    /// <param name="end">Its end appearance, likewise</param>
    public void Add(in AnimateCall call, ImmutableAppearance start, ImmutableAppearance end) {
        var last = (_sequences.Count > 0) ? _sequences[^1] : null;

        LastTime = call.Time;
        ChangedSince = false;

        if (call is { Chained: true, IsParallel: false, EndsOthersNow: false } && last != null && (last.Duration == TimeSpan.Zero || last.End > call.Time)) {
            last.Calls.Add((call, start, end));
            last.Duration += call.Duration;
            return;
        }

        if (!call.IsParallel) {
            foreach (var sequence in _sequences) {
                if (sequence.ReplacedAt > call.ReplacesOthersAt)
                    sequence.ReplacedAt = call.ReplacesOthersAt;
            }
        }

        _sequences.Add(new Sequence { Calls = { (call, start, end) }, Duration = call.Duration });
    }

    /// <summary>
    /// If a call replaces one from the same tick, it has the same start as that one
    /// </summary>
    public ImmutableAppearance? GetReplacedStart(in AnimateCall call) {
        if (call.Chained || call.EndsOthersNow || call.Delay > TimeSpan.Zero || _sequences.Count == 0)
            return null;

        var last = _sequences[^1];
        return (last.Duration > TimeSpan.Zero && last.Calls[0].Call.Time == call.Time) ? last.Calls[0].Start : null;
    }

    /// <summary>
    /// Forgets the ones that are over
    /// </summary>
    /// <returns>Whether there are any left</returns>
    public bool Prune(TimeSpan now) {
        _sequences.RemoveAll(sequence => (sequence.End < sequence.ReplacedAt ? sequence.End : sequence.ReplacedAt) < now - KeepTime);
        return _sequences.Count > 0;
    }

    public AnimateCall[] GetCalls() {
        return _sequences.SelectMany(sequence => sequence.Calls, (_, call) => call.Call).OrderBy(call => call.Number).ToArray();
    }

    /// <summary>
    /// A call and those chained to it
    /// </summary>
    private sealed class Sequence {
        public readonly List<(AnimateCall Call, ImmutableAppearance Start, ImmutableAppearance End)> Calls = new();

        /// <summary>How long all of it takes once</summary>
        public TimeSpan Duration;

        /// <summary>When a later call takes its place</summary>
        public TimeSpan ReplacedAt = TimeSpan.MaxValue;

        public TimeSpan End {
            get {
                var first = Calls[0].Call;
                if (first.Loop < 0 && Duration > TimeSpan.Zero)
                    return TimeSpan.MaxValue;

                return first.Begin + Duration * Math.Max(first.Loop, 1);
            }
        }
    }
}
