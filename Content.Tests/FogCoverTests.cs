using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering.View3D;
using OpenDreamShared.Dream;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// The shape of the 3D view's fog. In the pictures of tiles the camera looks up: '.' is seen, '#' a box that's seen, ' ' space
/// and '~' fog.
/// </summary>
[TestFixture]
public sealed class FogCoverTests {
    private static FogCover Cover(params string[] rows) {
        var cover = new FogCover();
        cover.SetUp(0, rows.Length / 2, Vector2.Zero);
        for (var ahead = 0; ahead < rows.Length; ahead++) {
            for (var right = 0; right < rows.Length; right++) {
                cover[right, ahead] = rows[rows.Length - 1 - ahead][right] switch {
                    '.' => TileCover.Seen,
                    '#' => TileCover.Box,
                    '~' => TileCover.Fog,
                    _ => TileCover.Open
                };
            }
        }

        cover.CoverGaps();
        cover.FindCorners();
        return cover;
    }

    [Test]
    public void PlacesGoByTheHeading([Range(0, 3)] int heading) {
        var cover = new FogCover();
        cover.SetUp(heading, 3, new Vector2(10, 20));

        Assert.That(cover.OffsetOf(3, 3), Is.EqualTo(Vector2i.Zero));
        Assert.That(cover.OffsetOf(3, 4), Is.EqualTo(View3DTurn.HeadingStep(heading)));
        Assert.That(cover.OffsetOf(4, 3), Is.EqualTo(View3DTurn.HeadingStep(heading + 1)));
        Assert.That(cover.CenterOf(3, 3), Is.EqualTo(new Vector2(10.5f, 20.5f)));
        for (var ahead = 0; ahead < cover.Width; ahead++) {
            for (var right = 0; right < cover.Width; right++) {
                Assert.That(cover.TryFind(cover.OffsetOf(right, ahead), out var foundRight, out var foundAhead));
                Assert.That((foundRight, foundAhead), Is.EqualTo((right, ahead)));
                Assert.That(cover.CenterOf(right, ahead), Is.EqualTo(new Vector2(10.5f, 20.5f) + (Vector2)cover.OffsetOf(right, ahead)));
            }
        }

        Assert.That(cover.TryFind(View3DTurn.HeadingStep(heading) * 4, out _, out _), Is.False);
    }

    [Test]
    public void ComesDownToTheFloorButNotToBoxes() {
        var cover = Cover(
            "~~~~~",
            "~###~",
            "~#...",
            "~#...",
            "~~~~~");

        Assert.Multiple(() => {
            Assert.That(cover.IsHigh(1, 4), Is.True, "Behind the corner of the room");
            Assert.That(cover.IsHigh(4, 1), Is.False, "Next to the floor in front");
            Assert.That(cover.IsLevel(2, 4, darkest: false), Is.True, "Behind a wall");
            Assert.That(cover.IsLevel(3, 0, darkest: false), Is.False, "Next to the floor");
            Assert.That(cover.IsEdge(4, 1), Is.True);
            Assert.That(cover.IsEdge(2, 4), Is.False, "Meets it behind a wall");
            Assert.That(cover.IsHighAgainst(new Vector2i(-1, 0), new Vector2i(-2, 0)), Is.True, "Covers the wall's outside");
            Assert.That(cover.IsHighAgainst(new Vector2i(1, -1), new Vector2i(1, -2)), Is.False, "Comes down to the floor");
            Assert.That(cover.IsHighAgainst(new Vector2i(0, 0), new Vector2i(1, 0)), Is.False, "There's no fog there");
        });
    }

    [Test]
    public void GetsDarkerFurtherIn() {
        var cover = Cover(
            "~~~~~~~",
            "~~~~~~~",
            "~~~~~~~",
            "~~~~~~~",
            "~~~~~~~",
            "~~~~~~~",
            ".......");

        for (var ahead = 1; ahead <= 7; ahead++)
            Assert.That(cover.DepthAt(3, ahead), Is.EqualTo(System.Math.Min(ahead - 1, FogCover.Fade)), $"{ahead}");
        Assert.That(cover.IsLevel(3, 2, darkest: true), Is.False);
        Assert.That(cover.IsLevel(3, 4, darkest: true), Is.True);
    }

    [Test]
    public void OnlyCoversSpaceThatIsCutOff() {
        var cover = Cover(
            "~~~~~",
            "~ ~~ ",
            "~~~~~",
            ". ~~~",
            "~~~~~");

        Assert.Multiple(() => {
            Assert.That(cover[1, 3], Is.EqualTo(TileCover.Fog), "A gap in the fog");
            Assert.That(cover[4, 3], Is.EqualTo(TileCover.Open), "Reaches the edge");
            Assert.That(cover[1, 1], Is.EqualTo(TileCover.Open), "Next to what's seen");
            Assert.That(cover.EndsAt(2, 1), Is.True);
            Assert.That(cover.EndsAt(1, 4), Is.False);
        });
    }
}
