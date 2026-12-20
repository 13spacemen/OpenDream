using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Tests;

/// <summary>
/// Finding the sprite under the mouse without the graphics card (<see cref="ClickMap"/>)
/// </summary>
[TestFixture]
public sealed class ClickMapTests {
    private const int Size = 4;

    private static readonly Vector2[] WholeUV = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };

    private ClickMap _map = default!;
    private TextureMasks _masks = default!;

    [SetUp]
    public void SetUp() {
        _map = new ClickMap();
        _masks = new TextureMasks();
    }

    [Test]
    public void FindsTheFrontSprite() {
        var back = AddSprite(new Vector2(0, 0), null);
        var front = AddSprite(new Vector2(2, 0), null);

        Assert.That(Find(1, 1), Is.SameAs(back));
        Assert.That(Find(2, 1), Is.SameAs(front));
        Assert.That(Find(5, 1), Is.SameAs(front));
        Assert.That(Find(6, 1), Is.Null);
        Assert.That(Find(1, 4), Is.Null);
    }

    [Test]
    public void FindsWhatIsBehindAnAtom() {
        var atom = new EntityUid(5);
        var back = AddSprite(Vector2.Zero, null);
        AddQuad(Vector2.Zero, null, _map.AddSprite(new RendererMetaData { ClickUid = atom }));
        AddQuad(Vector2.Zero, null, _map.AddSprite(new RendererMetaData { ClickUid = atom })); // Such as its overlay

        Assert.That(Find(1, 1)?.ClickUid, Is.EqualTo(atom));
        Assert.That(FindStack().Select(found => found.Sprite.ClickUid), Is.EqualTo(new[] { atom, back.ClickUid }));
    }

    [Test]
    public void FindsWhatLetsTheMouseThrough() {
        RendererMetaData Add(int uid, bool letsMouseThrough) {
            var sprite = new RendererMetaData { ClickUid = new EntityUid(uid) };
            AddQuad(Vector2.Zero, null, _map.AddSprite(sprite, letsMouseThrough));
            return sprite;
        }

        Add(1, false); // Two that can be clicked are in front of it
        var back = Add(2, false);
        var between = Add(3, true);
        var front = Add(4, false);
        var first = Add(5, true);

        Assert.That(Find(1, 1), Is.SameAs(front));
        Assert.That(FindStack(), Is.EqualTo(new[] { (first, true), (front, false), (between, true), (back, false) }));
    }

    private List<(RendererMetaData Sprite, bool LetsMouseThrough)> FindStack() {
        var stack = new List<(RendererMetaData, bool)>();
        _map.FindStack(Vector2i.One, false, _masks, stack);
        return stack;
    }

    [Test]
    public void SeesThroughTransparentPixels() {
        var back = AddSprite(Vector2.Zero, null);
        var front = AddSprite(Vector2.Zero, MakeTexture("#...", "....", "....", "..#."));

        for (var y = 0; y < Size; y++) {
            for (var x = 0; x < Size; x++) {
                var filled = (x, y) is (0, 0) or (2, 3); // From the top-left, as the image is
                Assert.That(Find(x, y), Is.SameAs(filled ? front : back), $"{x},{y}");
            }
        }
    }

    [Test]
    public void FaintPixelsCanBeClicked() {
        var texture = new TestTexture(new Vector2i(2, 1));
        _masks.Set(texture, PixelMask.OfVisible(texture.Size, new Rgba32[] { new(0, 0, 0, 1), new(255, 255, 255, 0) }));
        var sprite = AddSprite(Vector2.Zero, texture);

        Assert.That(Find(1, 2), Is.SameAs(sprite));
        Assert.That(Find(3, 2), Is.Null);
    }

    [Test]
    public void BlockersStopClicks() {
        var back = AddSprite(Vector2.Zero, null);
        AddQuad(new Vector2(2, 0), null, Color.Black);
        var front = AddSprite(new Vector2(3, 0), null);

        Assert.That(Find(1, 1), Is.SameAs(back));
        Assert.That(Find(2, 1), Is.Null);
        Assert.That(Find(3, 1), Is.SameAs(front));
    }

    /// <summary>
    /// With PASS_MOUSE, clicks go to the render_source and not to what's behind. An AI's static has it: the AI could click
    /// on everything its cameras don't see.
    /// </summary>
    [Test]
    public void PassMouseGivesClicksToTheRenderSource() {
        var pass = new RendererMetaData { RenderSource = "*static", AppearanceFlags = AppearanceFlags.PassMouse };
        var passToNone = new RendererMetaData { RenderSource = "*gone", AppearanceFlags = AppearanceFlags.PassMouse };
        var passToPlane = new RendererMetaData { RenderSource = "plane", AppearanceFlags = AppearanceFlags.PassMouse };
        var keep = new RendererMetaData { RenderSource = "*static" };
        var source = new RendererMetaData { RenderTarget = "*static" };
        var plane = new RendererMetaData { RenderTarget = "plane", AppearanceFlags = AppearanceFlags.PlaneMaster };
        List<RendererMetaData> sprites = [pass, passToNone, passToPlane, keep, source, plane];

        sprites.Sort();
        DreamViewOverlay.LinkPassMouse(sprites, new());
        Assert.Multiple(() => {
            Assert.That(pass.ClickTarget, Is.SameAs(source));
            Assert.That(passToNone.ClickTarget, Is.Null);
            Assert.That(passToPlane.ClickTarget, Is.Null);
            Assert.That(keep.ClickTarget, Is.SameAs(keep));
            Assert.That(source.ClickTarget, Is.SameAs(source));
        });

        AddSprite(Vector2.Zero, null);
        AddQuad(Vector2.Zero, null, _map.AddSprite(pass));
        Assert.That(Find(1, 1)?.ClickTarget, Is.SameAs(source));
    }

    [Test]
    public void ShadowsHideOnlyWhatIsMasked() {
        var shown = AddSprite(Vector2.Zero, null);
        var sprite = new RendererMetaData();
        AddQuad(Vector2.Zero, null, _map.AddSprite(sprite), isShadowMasked: true);

        Assert.That(_map.Find(Vector2i.One, false, _masks), Is.SameAs(sprite));
        Assert.That(_map.Find(Vector2i.One, true, _masks), Is.SameAs(shown));
    }

    [Test]
    public void FollowsTheTrianglesOfASkewedQuad() {
        // Leaning over, as the far corners of a tile do in the 3D view. Its left half is filled.
        var texture = MakeTexture("##..", "##..", "##..", "##..");
        var sprite = new RendererMetaData();
        Vector2[] corners = { new(0, 10), new(10, 10), new(8, 0), new(2, 0) };
        _map.AddQuad(corners, WholeUV, texture, _map.AddSprite(sprite));

        Assert.That(Find(1, 9), Is.SameAs(sprite));
        Assert.That(Find(9, 9), Is.Null);
        Assert.That(Find(3, 1), Is.SameAs(sprite));
        Assert.That(Find(0, 1), Is.Null); // Outside its slanted side, though in the box around it
    }

    [Test]
    public void ColorsStandForSprites() {
        var sprites = Enumerable.Range(0, 70000).Select(_ => new RendererMetaData()).ToArray();
        var colors = sprites.Select(sprite => _map.AddSprite(sprite)).ToArray();

        Assert.That(colors.Distinct().Count(), Is.EqualTo(sprites.Length));
        Assert.That(colors, Has.None.EqualTo(Color.Black));
        Assert.That(_map.SpriteOf(Color.Black), Is.Null);
        foreach (var index in new[] { 0, 254, 255, 256, 65535, 69999 })
            Assert.That(_map.SpriteOf(colors[index]), Is.SameAs(sprites[index]));
    }

    [Test]
    public void LooksIntoRenderTargets() {
        // A group with a pixel moved up and right on it, within another drawn faded
        var icon = MakeTexture("....", "....", "....", "#...");
        var groupSize = new Vector2i(8, 8);
        var inner = new TextureLayers();
        inner.Add(icon, null, DreamViewOverlay.CreateRenderTargetFlipMatrix(groupSize, new Vector2(3, 2)));
        var innerTexture = new TestTexture(groupSize);
        var outer = new TextureLayers();
        outer.Add(innerTexture, inner, DreamViewOverlay.CreateRenderTargetFlipMatrix(groupSize, Vector2.Zero));

        var outerTexture = new TestTexture(groupSize);
        var sprite = new RendererMetaData { DrawnTexture = outerTexture, DrawnLayers = outer };
        AddQuad(Vector2.Zero, outerTexture, _map.AddSprite(sprite), size: 8);

        for (var y = 0; y < groupSize.Y; y++) {
            for (var x = 0; x < groupSize.X; x++)
                Assert.That(Find(x, y), Is.SameAs((x, y) == (3, 5) ? sprite : null), $"{x},{y}");
        }

        Assert.That(outerTexture.TimesRead + innerTexture.TimesRead, Is.Zero);
    }

    [Test]
    public void ReadsUnknownPixelsBackOnce() {
        var texture = new TestTexture(new Vector2i(Size, Size)) { VisiblePixel = new Vector2i(1, 2) };
        var sprite = new RendererMetaData { DrawnTexture = texture, DrawnLayers = TextureLayers.Unknown() };
        AddQuad(Vector2.Zero, texture, _map.AddSprite(sprite));

        Assert.That(Find(1, 2), Is.SameAs(sprite));
        Assert.That(Find(1, 2), Is.SameAs(sprite));
        Assert.That(texture.TimesRead, Is.EqualTo(1));
        Assert.That(Find(2, 2), Is.Null);
        Assert.That(texture.TimesRead, Is.EqualTo(2));
    }

    [Test]
    public void ClearedLayersForgetWhatWasThere() {
        var icon = MakeTexture("####", "####", "####", "####");
        var texture = new TestTexture(new Vector2i(Size, Size)) { VisiblePixel = Vector2i.Zero };
        var layers = new TextureLayers();
        var sprite = new RendererMetaData { DrawnTexture = texture, DrawnLayers = layers };
        AddQuad(Vector2.Zero, texture, _map.AddSprite(sprite));

        layers.Add(icon, null, DreamViewOverlay.CreateRenderTargetFlipMatrix(texture.Size, Vector2.Zero));
        Assert.That(Find(0, 0), Is.SameAs(sprite));
        layers.Clear();
        Assert.That(Find(0, 0), Is.Null);

        layers.SetUnknown();
        Assert.That(Find(0, 0), Is.SameAs(sprite));
        texture.VisiblePixel = null; // Something else is drawn on it in the next frame
        layers.Clear();
        layers.SetUnknown();
        Assert.That(Find(0, 0), Is.Null);
    }

    [Test]
    public void AllOfATextureShowsIfItCannotBeRead() {
        _masks.CanReadBack = false;
        var texture = new TestTexture(new Vector2i(Size, Size));
        var sprite = new RendererMetaData { DrawnTexture = texture, DrawnLayers = TextureLayers.Unknown() };
        AddQuad(Vector2.Zero, texture, _map.AddSprite(sprite));

        Assert.That(Find(2, 2), Is.SameAs(sprite));
        Assert.That(texture.TimesRead, Is.Zero);
    }

    [Test]
    public void MasksArePerPixel() {
        // Wider than the 64 pixels that share a number, and with a part of it set later
        var size = new Vector2i(70, 3);
        var mask = new PixelMask(size);
        mask.SetVisible(new Vector2i(62, 1), new Vector2i(4, 1), new Rgba32[] { new(0, 0, 0), default, new(0, 0, 0), new(0, 0, 0) });
        mask.SetVisible(new Vector2i(65, 1), new Vector2i(1, 1), new Rgba32[1]);

        var visible = from y in Enumerable.Range(-1, size.Y + 2) from x in Enumerable.Range(-1, size.X + 2)
            where mask[new Vector2i(x, y)] select (x, y);
        Assert.That(visible, Is.EqualTo(new[] { (62, 1), (64, 1) }));
    }

    [Test]
    public void ColorMatricesThatChangeWhatShows() {
        Assert.That(ColorMatrix.Identity.KeepsVisibility(), Is.True);
        Assert.That(new ColorMatrix(Color.Red.WithAlpha(0.3f)).KeepsVisibility(), Is.True);
        Assert.That(new ColorMatrix(Color.White.WithAlpha(0)).KeepsVisibility(), Is.False);
        Assert.That(new ColorMatrix(ColorMatrix.Identity) { c14 = 1 }.KeepsVisibility(), Is.False); // Red makes it show
        Assert.That(new ColorMatrix(ColorMatrix.Identity) { c54 = 1 }.KeepsVisibility(), Is.False); // All of it shows
    }

    private RendererMetaData? Find(int x, int y) => _map.Find(new Vector2i(x, y), false, _masks);

    private RendererMetaData AddSprite(Vector2 topLeft, Texture? texture) {
        var sprite = new RendererMetaData { DrawnTexture = texture };

        AddQuad(topLeft, texture, _map.AddSprite(sprite));
        return sprite;
    }

    /// <summary>Adds a square, with its corners from its bottom-left as sprites have theirs</summary>
    private void AddQuad(Vector2 topLeft, Texture? texture, Color color, bool isShadowMasked = false, int size = Size) {
        Vector2[] corners = {
            topLeft + new Vector2(0, size), topLeft + new Vector2(size, size), topLeft + new Vector2(size, 0), topLeft
        };

        _map.AddQuad(corners, WholeUV, texture, color, isShadowMasked);
    }

    private TestTexture MakeTexture(params string[] rows) {
        var texture = new TestTexture(new Vector2i(rows[0].Length, rows.Length));
        var pixels = string.Concat(rows).Select(pixel => pixel == '#' ? new Rgba32(200, 200, 200) : default).ToArray();

        _masks.Set(texture, PixelMask.OfVisible(texture.Size, pixels));
        return texture;
    }

    private sealed class TestTexture(Vector2i size) : Texture(size) {
        public Vector2i? VisiblePixel;
        public int TimesRead;

        public override Color GetPixel(int x, int y) {
            TimesRead++;
            return new Vector2i(x, y) == VisiblePixel ? Color.White : default;
        }
    }
}
