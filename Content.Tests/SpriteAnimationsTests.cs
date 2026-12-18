using System;
using System.Linq;
using NUnit.Framework;
using OpenDreamRuntime.Rendering;
using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;

namespace Content.Tests;

/// <summary>
/// Which animate() calls a client gets when it comes to see a sprite
/// </summary>
[TestFixture]
public sealed class SpriteAnimationsTests {
    private static readonly ImmutableAppearance Appearance = new(MutableAppearance.Default, null);

    private SpriteAnimations _animations = default!;
    private uint _count;

    [SetUp]
    public void SetUp() {
        _animations = new();
        _count = 0;
    }

    [Test]
    public void LoopsAreKeptUntilReplaced() {
        Animate(0, 2, loop: -1);
        Animate(0, 2, chained: true);
        AssertKept(1000, 1, 2);

        Animate(1000, 5);
        AssertKept(1000.5, 1, 2, 3); // This may go on from it
        AssertKept(1003, 3);
        AssertKept(1010);
    }

    [Test]
    public void ChainsAreKeptWhole() {
        Animate(0, 2);
        Animate(1, 2, chained: true);
        Animate(1, 20, flags: AnimationFlags.AnimationParallel, chained: true);
        AssertKept(3, 1, 2, 3);
        AssertKept(6, 3);

        Animate(30, 1, chained: true); // There's nothing left for this to come after
        AssertKept(30.5, 4);
    }

    [Test]
    public void DelayedOnesReplaceOthersLater() {
        Animate(0, 100);
        Animate(1, 2, delay: 10);
        AssertKept(8, 1, 2);
        AssertKept(12.5, 2);
        AssertKept(15);
    }

    [Test]
    public void EndNow() {
        Animate(0, 2, loop: -1);
        Animate(5, 10, flags: AnimationFlags.AnimationEndNow);
        AssertKept(7, 2);
    }

    private void Animate(double time, double duration, AnimationFlags flags = AnimationFlags.None, double delay = 0, int loop = 0, bool chained = false) {
        _animations.Add(new AnimateCall {
            Number = ++_count,
            Time = TimeSpan.FromSeconds(time),
            Duration = TimeSpan.FromSeconds(duration),
            Flags = flags,
            Delay = TimeSpan.FromSeconds(delay),
            Loop = loop,
            Chained = chained
        }, Appearance, Appearance);
    }

    private void AssertKept(double time, params int[] numbers) {
        Assert.That(_animations.Prune(TimeSpan.FromSeconds(time)), Is.EqualTo(numbers.Length > 0));
        Assert.That(_animations.GetCalls().Select(call => (int)call.Number), Is.EqualTo(numbers), $"At {time}");
    }
}
