using System.Linq;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls.UI;
using Robust.Client.UserInterface;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// How verb panels lay out their verbs
/// </summary>
[TestFixture]
public sealed class VerbPanelTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    /// <summary>BYOND fits as many columns as it can, and doesn't spread them over the rest of the width</summary>
    [TestCase(950, 6)]
    [TestCase(700, 4)]
    [TestCase(400, 2)]
    [TestCase(150, 1)]
    public void ColumnsAreAsWideAsTheWidestVerb(int width, int columns) {
        var grid = new VerbPanelGrid();
        for (int i = 0; i < 8; i++)
            grid.AddChild(new Control {MinSize = new Vector2(i == 5 ? 149 : 60, 19)});

        grid.Measure(new Vector2(width, float.PositiveInfinity));
        grid.Arrange(UIBox2.FromDimensions(Vector2.Zero, new Vector2(width, 250)));

        Assert.That(grid.Children.Select(child => child.Position), Is.EqualTo(
            Enumerable.Range(0, 8).Select(i => new Vector2(i % columns * 149, i / columns * 19))));
    }
}
