using System.IO;
using System.Reflection;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Rendering;
using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Shared.IoC;
using Robust.Shared.Timing;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The textures sprites are drawn with (<see cref="DreamIcon.GetTexture"/>)
/// </summary>
[TestFixture]
public sealed class DreamIconTextureTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    /// <summary>
    /// An icon that had a color matrix is drawn plain once it doesn't, and not with the texture it had before
    /// </summary>
    [TestCase(1f)]
    [TestCase(0.5f)]
    public void ColorMatrixDoesNotComeBack(float alpha) {
        var clyde = IoCManager.Resolve<IClyde>();
        var dmi = new DMIResource(1, File.ReadAllBytes(Path.Join(TestContext.CurrentContext.TestDirectory, "DMProject", "Tests", "Icon", "hanoi.dmi")));
        var icon = new DreamIcon(new RenderTargetPool(clyde), IoCManager.Resolve<IDreamInterfaceManager>(), IoCManager.Resolve<IGameTiming>(), clyde, new ClientAppearanceSystem());
        SetMember("Appearance", new ImmutableAppearance(MutableAppearance.Default, null));
        SetMember("DMI", dmi);

        var handle = new Mock<DrawingHandleWorld>(Texture.White).Object;
        var sprite = new RendererMetaData { MainIcon = icon, AlphaToApply = alpha };
        var plain = dmi.GetState("gradient")!.Value.GetFrames(AtomDirection.South)[0];
        SetField("_iconState", "gradient");

        sprite.ColorMatrixToApply = new ColorMatrix(0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0);
        var tinted = sprite.GetTexture(null!, handle);
        Assert.That(tinted, Is.Not.Null.And.Not.SameAs(plain));
        Assert.That(sprite.GetTexture(null!, handle), Is.SameAs(tinted), "Nothing changed");

        // As at the end of animate(), which has the icon looked at again without changing its appearance
        SetField("_textureDirty", true);
        sprite.ColorMatrixToApply = ColorMatrix.Identity;
        Assert.That(sprite.GetTexture(null!, handle), Is.SameAs(plain));
        Assert.That(sprite.GetTexture(null!, handle), Is.SameAs(plain), "The next frame");

        void SetMember(string name, object value) => typeof(DreamIcon).GetProperty(name)!.SetValue(icon, value);
        void SetField(string name, object value) =>
            typeof(DreamIcon).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(icon, value);
    }
}
