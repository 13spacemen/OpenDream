using System;
using System.Numerics;
using NUnit.Framework;
using OpenDreamShared.Rendering;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// The skies made with opendream_sky(), as both clients and the server have them
/// </summary>
[TestFixture]
public sealed class DreamSkyTests {
    private static readonly Vector3 Day = new(1f, 0.95f, 0.9f);
    private static readonly Vector3 Night = new(0f, 0.04f, 0.07f);

    [Test]
    public void FadesFromOneLightToTheOther() {
        var sky = new DreamSky(new(1, 1), new(10, 10), Day, Night, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20));

        Assert.Multiple(() => {
            Assert.That(sky.LightAt(TimeSpan.FromSeconds(5)), Is.EqualTo(Day), "Before it starts");
            Assert.That(sky.LightAt(TimeSpan.FromSeconds(20)), Is.EqualTo(Night), "Once it's done");
            Assert.That(sky.LightAt(TimeSpan.FromSeconds(30)), Is.EqualTo(Night));
            Assert.That(sky.IsFading(TimeSpan.FromSeconds(19)), Is.True);
            Assert.That(sky.IsFading(TimeSpan.FromSeconds(20)), Is.False);

            var halfway = sky.LightAt(TimeSpan.FromSeconds(15));
            Assert.That((halfway - (Day + Night) / 2).Length(), Is.LessThan(0.005f), "Halfway");
        });
    }

    [Test]
    public void FadesInStepsThatShow() {
        var sky = new DreamSky(new(1, 1), new(1, 1), Vector3.Zero, Vector3.One, TimeSpan.Zero, TimeSpan.FromSeconds(100));

        // A hundredth of the way is between steps; it's rounded to one
        var light = sky.LightAt(TimeSpan.FromSeconds(1.3));
        Assert.That(light.X * DreamSky.FadeSteps, Is.EqualTo(MathF.Round(light.X * DreamSky.FadeSteps)).Within(1e-3f));

        // So a moment later it's often the same, and there's nothing to draw again
        Assert.That(sky.LightAt(TimeSpan.FromSeconds(1.31)), Is.EqualTo(light));
    }

    [Test]
    public void NewestSkyIsOverATile() {
        var planet = new DreamSky(new(1, 1), new(100, 100), Day, Day, TimeSpan.Zero, TimeSpan.Zero);
        var clearing = new DreamSky(new(40, 40), new(50, 50), Night, Night, TimeSpan.Zero, TimeSpan.Zero);
        DreamSky[] skies = [planet, clearing];

        Assert.Multiple(() => {
            Assert.That(DreamSkiesComponent.SkyOver(skies, new(10, 10)), Is.EqualTo(0));
            Assert.That(DreamSkiesComponent.SkyOver(skies, new(45, 50)), Is.EqualTo(1));
            Assert.That(DreamSkiesComponent.SkyOver(skies, new(100, 100)), Is.EqualTo(0), "Its corners are in it");
            Assert.That(DreamSkiesComponent.SkyOver(skies, new(101, 100)), Is.EqualTo(-1));
            Assert.That(DreamSkiesComponent.SkyOver(skies, new(0, 5)), Is.EqualTo(-1));
        });
    }

    [Test]
    public void LitWithAnyLight() {
        var dark = new DreamSky(Vector2i.Zero, Vector2i.One, Vector3.Zero, Vector3.Zero, TimeSpan.Zero, TimeSpan.Zero);

        Assert.Multiple(() => {
            Assert.That(dark.IsLit, Is.False);
            Assert.That((dark with { To = Night }).IsLit, Is.True, "A night sky still lets the ground be seen, as vg's night lights do");
            Assert.That((dark with { From = Night }).IsLit, Is.True, "While it fades out");
        });
    }
}
