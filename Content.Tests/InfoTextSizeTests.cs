using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamShared.Dream;
using OpenDreamShared.Interface.Descriptors;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The size of the text in an info control's panels
/// </summary>
[TestFixture]
public sealed class InfoTextSizeTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void Setup() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();

        // Empty ones, as there's nothing to load them with. Their fonts have a size all the same.
        var resources = IoCManager.Resolve<IResourceCache>();
        foreach (var texture in new[] { "PanelBorder", "TabButton", "cross.svg" })
            resources.CacheResource($"/Textures/Interface/{texture}.png", new TextureResource());
        foreach (var font in new[] { "Regular", "Bold" })
            resources.CacheResource($"/Fonts/NotoSans-{font}.ttf", new FontResource());
    }

    private static IEnumerable<Control> Descendants(Control control) {
        return control.Children.SelectMany(child => Descendants(child).Prepend(child));
    }

    /// <summary>The size of the font of each of the panel's labels, in points</summary>
    private static int[] GetFontSizes<T>(InfoPanel panel) where T : Control {
        panel.Stylesheet = DreamStylesheet.Make();
        panel.ForceRunStyleUpdate();

        return Descendants(panel).OfType<T>()
            .Select(label => label.TryGetStyleProperty<Font>(Label.StylePropertyFont, out var font) ? ((VectorFont)font).Size : 0)
            .ToArray();
    }

    /// <summary>BYOND uses 8pt for both when the skin has no font-size for the control</summary>
    [Test]
    public void StatLinesAreTheSizeOfVerbs() {
        var info = new ControlInfo(new ControlDescriptorInfo(), null!);
        var stats = new StatPanel(info, IoCManager.Resolve<IEntitySystemManager>(), "Status");
        stats.UpdateLines([("Game Mode:", "Secret", null, 0), ("Player", "(Playing)", null, 0)]);

        var verbs = new VerbPanel("OOC");
        verbs.RefreshVerbs([(0, ClientObjectReference.Client, new VerbSystem.VerbInfo {Name = "Who", Category = "OOC", Arguments = []})]);

        Assert.Multiple(() => {
            Assert.That(GetFontSizes<RichTextLabel>(stats), Is.EqualTo(new[] { 8, 8, 8, 8 }));
            Assert.That(GetFontSizes<Label>(verbs), Is.EqualTo(new[] { 8 }));
        });
    }
}
