using System;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// The expected values were read off BYOND 516.1690's client
/// </summary>
[TestFixture]
public sealed class AppearanceAnimationsTests {
    private const AnimationEasing InOut = AnimationEasing.EaseIn | AnimationEasing.EaseOut;

    private AppearanceAnimations _animations = default!;

    /// <summary>What DM has</summary>
    private ImmutableAppearance _appearance = default!;

    [SetUp]
    public void SetUp() {
        _animations = new AppearanceAnimations();
        _appearance = new ImmutableAppearance(MutableAppearance.Default, null);
    }

    // animate(pixel_x = 260, time = 100), in pixels
    [TestCase(AnimationEasing.Linear, 0.188f, 49)]
    [TestCase(AnimationEasing.Linear | AnimationEasing.EaseIn, 0.188f, 49)]
    [TestCase(AnimationEasing.Linear | InOut, 0.188f, 49)]
    [TestCase(AnimationEasing.Sine, 0.188f, 22)]
    [TestCase(AnimationEasing.Sine | AnimationEasing.EaseIn, 0.188f, 11)]
    [TestCase(AnimationEasing.Sine | AnimationEasing.EaseOut, 0.188f, 76)]
    [TestCase(AnimationEasing.Sine | InOut, 0.188f, 22)]
    [TestCase(AnimationEasing.Circular, 0.35f, 37)]
    [TestCase(AnimationEasing.Circular | AnimationEasing.EaseOut, 0.35f, 197)]
    [TestCase(AnimationEasing.Cubic, 0.35f, 44)]
    [TestCase(AnimationEasing.Cubic | AnimationEasing.EaseIn, 0.666f, 77)]
    [TestCase(AnimationEasing.Quad, 0.35f, 63)]
    [TestCase(AnimationEasing.Quad | AnimationEasing.EaseOut, 0.35f, 150)]
    [TestCase(AnimationEasing.Bounce, 0.188f, 71)]
    [TestCase(AnimationEasing.Bounce | AnimationEasing.EaseOut, 0.188f, 71)]
    [TestCase(AnimationEasing.Bounce | AnimationEasing.EaseIn, 0.508f, 58)]
    [TestCase(AnimationEasing.Bounce | InOut, 0.188f, 27)]
    [TestCase(AnimationEasing.Elastic, 0.35f, 248)]
    [TestCase(AnimationEasing.Elastic | InOut, 0.35f, 16)]
    [TestCase(AnimationEasing.Back, 0.227f, -25)]
    [TestCase(AnimationEasing.Back, 0.746f, 271)]
    [TestCase(AnimationEasing.Back | AnimationEasing.EaseIn, 0.35f, -24)]
    [TestCase(AnimationEasing.Jump, 0.028f, 260)]
    [TestCase(AnimationEasing.Jump | AnimationEasing.EaseOut, 0.028f, 260)]
    [TestCase(AnimationEasing.Jump | AnimationEasing.EaseIn, 0.992f, 0)]
    [TestCase(AnimationEasing.Jump | InOut, 0.45f, 0)]
    [TestCase(AnimationEasing.Jump | InOut, 0.508f, 260)]
    public void Easing(AnimationEasing easing, float progress, int expected) {
        // BYOND's numbers are to the nearest pixel, of both how far this is and the time
        Assert.That(AppearanceAnimations.Ease(easing, progress) * 260, Is.EqualTo(expected).Within(3));
    }

    [Test]
    public void EveryEasingEnds() {
        foreach (var curve in Enum.GetValues<AnimationEasing>()) {
            foreach (var flags in new[] { AnimationEasing.Linear, AnimationEasing.EaseIn, AnimationEasing.EaseOut, InOut })
                Assert.That(AppearanceAnimations.Ease(curve | flags, 1), Is.EqualTo(1), $"{curve} | {flags}");
        }
    }

    [Test]
    public void ChangedWhileAnimating() {
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Set(a => a.Alpha = 200);
        AssertPixelX(40, 104); // Goes on
        Assert.That(Show(40).Alpha, Is.EqualTo(200)); // And shows the change

        Set(a => a.PixelOffset = new(100, 0));
        AssertPixelX(40, -56);
        AssertPixelX(100, 100);
        Assert.That(_animations.IsEmpty);
    }

    [Test]
    public void ReplacedByAnother() {
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Animate(40, 20, a => a.Color = Color.Red); // Gets there in this one's time
        AssertPixelX(40, 104);
        AssertPixelX(50, 182);
        AssertPixelX(60, 260);

        Set(a => a.Alpha = 200);
        Animate(60, 50, a => a.PixelOffset = new(0, 0));
        Animate(70, 10, a => a.Alpha = 100, restart: true); // DM set something in between
        AssertPixelX(70, 0);
    }

    [Test]
    public void SeveralInOneTick() {
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Set(a => a.PixelOffset = new(100, 0));
        Animate(0, 50, a => a.Color = Color.Red);
        AssertPixelX(0, 0);
        AssertPixelX(25, 50);

        SetUp();
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Animate(0, 50, a => a.PixelOffset = new(130, 0), AnimationFlags.AnimationParallel);
        Animate(0, 50, a => a.Color = Color.Red);
        AssertPixelX(0, 260);
        AssertPixelX(25, 195);

        SetUp();
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Animate(0, 30, a => a.PixelOffset = new(0, 0), delay: 40);
        Animate(0, 20, a => a.Color = Color.Red);
        AssertPixelX(0, 260);
        AssertPixelX(10, 130);

        // What's from an earlier tick does show
        SetUp();
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Animate(40, 40, a => a.Color = Color.Red, AnimationFlags.AnimationParallel);
        Animate(40, 50, a => a.PixelOffset = new(0, 0));
        AssertPixelX(40, 104);
        AssertPixelX(65, 52);
    }

    [Test]
    public void ReplacedAfterDelay() {
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Animate(40, 20, a => a.PixelOffset = new(0, 0), delay: 20);
        AssertPixelX(50, 130);
        AssertPixelX(60, 156);
        AssertPixelX(70, 78);
        AssertPixelX(80, 0);
    }

    [Test]
    public void Delay() {
        Set(a => a.PixelOffset = new(100, 0));
        Animate(0, 50, a => a.PixelOffset = new(260, 0), delay: 50);
        AssertPixelX(49, 100);
        AssertPixelX(75, 180);
        AssertPixelX(100, 260);

        SetUp();
        Animate(0, 50, a => a.PixelOffset = new(260, 0), delay: -25);
        AssertPixelX(0, 130);
    }

    [Test]
    public void Chained() {
        Animate(0, 50, a => a.PixelOffset = new(130, 0));
        Animate(0, 50, a => a.PixelOffset = new(0, 0), chained: true);
        AssertPixelX(25, 65);
        AssertPixelX(50, 130);
        AssertPixelX(75, 65);
        AssertPixelX(100, 0);
    }

    [Test]
    public void IconStateAndDirOfEachStep() {
        Animate(0, 30, a => { a.IconState = "a"; a.Direction = AtomDirection.North; });
        Animate(0, 30, a => { a.IconState = "b"; a.Direction = AtomDirection.East; }, chained: true);
        Assert.That(Show(0).IconState, Is.EqualTo("a"));
        Assert.That(Show(29).Direction, Is.EqualTo(AtomDirection.North));
        Assert.That(Show(30).IconState, Is.EqualTo("b"));

        Set(a => a.IconState = "c");
        Assert.That(Show(10).IconState, Is.EqualTo("c"));
        Assert.That(Show(10).Direction, Is.EqualTo(AtomDirection.North));
    }

    [TestCase(0, 1)]
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    public void Loops(int loop, int times) {
        Animate(0, 20, a => a.PixelOffset = new(200, 0), loop: loop);
        Animate(0, 20, a => a.PixelOffset = new(100, 0), chained: true);
        AssertPixelX(10, 100); // From 0 the first time, and then from its end
        AssertPixelX(50, times > 1 ? 150 : 100);
        AssertPixelX(40 * times, 100);
        Assert.That(_animations.IsEmpty);
    }

    [Test]
    public void LoopsForever() {
        Animate(0, 20, a => a.PixelOffset = new(200, 0), loop: -1);
        Animate(0, 20, a => a.PixelOffset = new(0, 0), chained: true);
        Set(a => a.PixelOffset = new(100, 0));
        AssertPixelX(40010, 200);

        Animate(40010, 0, _ => { }); // animate(D) stops it
        AssertPixelX(40010, 100);
        Assert.That(_animations.IsEmpty);
    }

    [Test]
    public void InfinityLoops() {
        Animate(0, 6000, a => a.PixelOffset = new(200, 0), loop: int.MaxValue); // These take longer than a TimeSpan can be
        AssertPixelX(3000, 100);
        AssertPixelX(6000 * 5 + 3000, 200);
    }

    [TestCase(-1, 2)]
    [TestCase(2, 1)]
    public void LoopsFromAJump(int loop, int timesLeft) {
        Animate(0, 0, a => a.PixelOffset = new(260, 0), loop: loop);
        Animate(0, 25, a => a.PixelOffset = new(0, 0), chained: true);
        AssertPixelX(0, 260);
        AssertPixelX(10, 156);
        AssertPixelX(35, 156);
        AssertPixelX(60, timesLeft > 1 ? 156 : 0);
    }

    [Test]
    public void LoopOfAChainedCallIsIgnored() {
        Animate(0, 20, a => a.PixelOffset = new(130, 0));
        Animate(0, 20, a => a.PixelOffset = new(0, 0), chained: true, loop: -1);
        AssertPixelX(20, 130);
        AssertPixelX(60, 0);
        Assert.That(_animations.IsEmpty);
    }

    [Test]
    public void ParallelOnesAddUp() {
        Animate(0, 50, a => a.PixelOffset = new(130, 0));
        Animate(0, 100, a => a.PixelOffset = new(260, 0), AnimationFlags.AnimationParallel);
        AssertPixelX(25, 98);
        AssertPixelX(50, 195);
        AssertPixelX(75, 228);
        AssertPixelX(100, 260);
    }

    [Test]
    public void EndNow() {
        Animate(0, 100, a => a.PixelOffset = new(260, 0));
        Animate(40, 60, a => a.PixelOffset = new(130, 0), AnimationFlags.AnimationEndNow);
        AssertPixelX(40, 260);
        AssertPixelX(70, 195);
    }

    [Test]
    public void AlphaAndColor() {
        Set(a => a.Color = Color.Red);
        Animate(0, 100, a => { a.Color = Color.Lime; a.Alpha = 0; });
        Assert.That(Show(50).Alpha, Is.EqualTo(128).Within(1));
        Assert.That(Show(50).Color.R, Is.EqualTo(0.5f).Within(0.01f));
        Assert.That(Show(50).Color.G, Is.EqualTo(0.5f).Within(0.01f));

        Set(a => a.Alpha = 100);
        Assert.That(Show(25).Alpha, Is.EqualTo(255)); // 100 + 191
    }

    [Test]
    public void ColorMatrixToColor() {
        // Swaps red and blue
        Set(a => a.ColorMatrix = new ColorMatrix(0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0));
        Animate(0, 100, a => { a.ColorMatrix = ColorMatrix.Identity; a.Color = new Color(0.5f, 0.5f, 0.5f); });

        // What becomes of red, halfway
        var shown = Show(50);
        Assert.That(shown.ColorMatrix.c11 * shown.Color.R, Is.EqualTo(0.25f).Within(0.01f));
        Assert.That(shown.ColorMatrix.c13 * shown.Color.B, Is.EqualTo(0.5f).Within(0.01f));
    }

    // Transforms are in DM's order, and the expected ones are from 25.8% of the way
    [TestCase(new float[] { 1, 0, 0, 1 }, new float[] { 0, 1, -1, 0 }, new[] { 0.92f, 0.39f, -0.39f, 0.92f }, TestName = "TransformTurn90")]
    [TestCase(new float[] { 1, 0, 0, 1 }, new float[] { -1, 0, 0, -1 }, new[] { 0.48f, 0, 0, 0.48f }, TestName = "TransformTurn180")]
    [TestCase(new float[] { 1, 0, 0, 1 }, new float[] { 0, -1, 1, 0 }, new[] { 0.92f, -0.39f, 0.39f, 0.92f }, TestName = "TransformTurn270")]
    [TestCase(new float[] { 1, 0, 0, 1 }, new float[] { -1, 0, 0, 1 }, new[] { 0.48f, 0, 0, 1 }, TestName = "TransformMirror")]
    [TestCase(new float[] { 1, 0, 0, 1 }, new[] { 0, 0.75f, -1.5f, 0 }, new[] { 1.04f, 0.37f, -0.45f, 0.86f }, TestName = "TransformScaleAndTurn")]
    [TestCase(new float[] { 1, 0, 0, 1 }, new[] { 1, 0.5f, 0, 1 }, new[] { 1, 0.13f, 0, 1 }, TestName = "TransformSkew")]
    [TestCase(new float[] { -1, 0, 0, 1 }, new float[] { 0, 1, 1, 0 }, new[] { -0.45f, -0.19f, -0.19f, 0.45f }, TestName = "TransformTurnMirrored")]
    public void Transform(float[] from, float[] to, float[] expected) {
        Set(a => a.Transform = [from[0], from[2], from[1], from[3], 0, 0]);
        Animate(0, 1000, a => a.Transform = [to[0], to[2], to[1], to[3], 40, 0]);

        var shown = Show(258).Transform;
        Assert.That(shown, Is.EqualTo(new[] { expected[0], expected[2], expected[1], expected[3], 10.32f, 0 }).Within(0.01f));
    }

    [Test]
    public void TransformLeavesOthersAlone() {
        Animate(0, 100, a => a.Transform = [0, -1, 1, 0, 0, 0]);
        Show(50);
        Assert.That(MutableAppearance.Default.Transform, Is.EqualTo(new float[] { 1, 0, 0, 1, 0, 0 }));
    }

    [Test]
    public void TransformChangedWhileTurning() {
        Animate(0, 1000, a => a.Transform = [0, -1, 1, 0, 0, 0]);
        Set(a => a.Transform = [1.5f, 0, 0, 0.75f, 0, 0]);
        Assert.That(Show(508).Transform, Is.EqualTo(new[] { 1.08f, 0.51f, -1.04f, 0.54f, 0, 0 }).Within(0.02f));
    }

    /// <summary>Times are in DM's deciseconds</summary>
    private void Animate(float time, float duration, Action<MutableAppearance> change, AnimationFlags flags = AnimationFlags.None,
        float delay = 0, int loop = 0, bool chained = false, bool restart = false) {
        var start = _appearance;

        Set(change);
        _animations.Start(start, _appearance, new AnimateCall {
            Time = Deciseconds(time),
            Duration = Deciseconds(duration),
            Loop = loop,
            Flags = flags,
            Delay = Deciseconds(delay),
            Chained = chained,
            Restart = restart
        }, Deciseconds(time));
    }

    /// <summary>DM sets vars</summary>
    private void Set(Action<MutableAppearance> change) {
        using var appearance = _appearance.ToMutable();

        change(appearance);
        _appearance = new ImmutableAppearance(appearance, null);
    }

    private ImmutableAppearance Show(float time) => _animations.Apply(_appearance, Deciseconds(time));

    private void AssertPixelX(float time, int expected) {
        Assert.That(Show(time).PixelOffset.X, Is.EqualTo(expected).Within(1), $"pixel_x at {time}");
    }

    private static TimeSpan Deciseconds(float time) => TimeSpan.FromMilliseconds(time * 100);
}
