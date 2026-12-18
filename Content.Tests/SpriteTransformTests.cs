using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using Robust.Shared.Maths;

namespace Content.Tests;

/// <summary>
/// Where <see cref="DreamViewOverlay.CalculateDrawingMatrix"/> puts the pixels of a sprite that has a transform
/// </summary>
[TestFixture]
public sealed class SpriteTransformTests {
    private static readonly Vector2i RenderTargetSize = new(480, 480);
    private static readonly Vector2 Position = new(100, 200);

    // Each takes the sprite's right edge (16, 0) and top edge (0, 16) from its center to somewhere, as BYOND 516.1690 draws it.
    // The transforms are in BYOND's order: a, b, c, d, e, f.
    [TestCase("nothing", 1, 0, 0, 0, 1, 0, 16, 0, 0, 16)]
    [TestCase("moved", 1, 0, 10, 0, 1, 6, 26, 6, 10, 22)]
    [TestCase("turned 90 degrees clockwise", 0, 1, 0, -1, 0, 0, 0, -16, 16, 0)]
    [TestCase("mirrored", -1, 0, 0, 0, 1, 0, -16, 0, 0, 16)]
    [TestCase("resized", 1.5f, 0, 0, 0, 0.75f, 0, 24, 0, 0, 12)]
    [TestCase("resized and moved", 1.5f, 0, 10, 0, 1.5f, 6, 34, 6, 10, 30)]
    [TestCase("resized, then turned 90 degrees clockwise", 0, 0.75f, 0, -1.5f, 0, 0, 0, -24, 12, 0)]
    [TestCase("its top skewed to the right", 1, 0.5f, 0, 0, 1, 0, 16, 0, 8, 16)]
    [TestCase("its right skewed upwards", 1, 0, 0, 0.5f, 1, 0, 16, 8, 0, 16)]
    [TestCase("without a width", 0, 0, 0, 0, 1, 0, 0, 0, 0, 16)]
    public void PlacesPixelsAsByond(string _, float a, float b, float c, float d, float e, float f, float rightX, float rightY, float topX, float topY) {
        foreach (var size in new Vector2i[] { new(32, 32), new(21, 13) }) {
            var transform = DreamViewOverlay.CreateTransformMatrix([a, d, b, e, c, f]);
            var matrix = DreamViewOverlay.CalculateDrawingMatrix(transform, Position, size, RenderTargetSize);
            var center = (Vector2)size / 2;

            AssertIsAt(new(rightX, rightY), new(16, 0));
            AssertIsAt(new(topX, topY), new(0, 16));
            continue;

            // Both are from the center of the sprite, with y going up
            void AssertIsAt(Vector2 expected, Vector2 pixel) {
                var result = Vector2.Transform(center + pixel, matrix);
                var fromCenter = new Vector2(result.X, RenderTargetSize.Y - result.Y) - Position - center; // A render target's y goes down

                Assert.That(Vector2.Distance(fromCenter, expected), Is.LessThan(0.001f), $"{pixel} of a {size} sprite is at {fromCenter} instead of {expected}");
            }
        }
    }
}
