using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;
using OpenDreamShared.Interface.DMF;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Utility;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The colors and fonts of HTML in an output control, such as the admin messages in vgstation13's Special tab
/// </summary>
[TestFixture]
public sealed class OutputTextTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void Setup() {
        ClientResources.Mount();

        // RobustUnitTest leaves these uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();
        IoCManager.Resolve<MarkupTagManager>().Initialize();

        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        prototypes.Initialize();
        prototypes.LoadString("""
                              - type: font
                                id: Default
                                path: /Fonts/NotoSans-Regular.ttf
                              """);
        prototypes.ResolveResults();

        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("InitializeTesting")!.Invoke(uiManager, null);
    }

    // vgstation13's Special tab. It gives it the style when a player connects, in a quote it never closes.
    private const string Skin = """
                                window "window1"
                                	elem "window1"
                                		type = MAIN
                                		size = 640x480
                                	elem "msay_output"
                                		type = OUTPUT
                                		size = 640x480
                                """;

    private const string Style = """
                                 window1.msay_output.style="body {font-family: Verdana, sans-serif;}
                                 .prefix					{					font-weight: bold;}
                                 .notice					{color: #000099;}
                                 .warning				{color: #ff0000;	font-style: italic;}
                                 .siliconsay				{font-family: 'Courier New', Courier, monospace;}
                                 .huge					{font-size: 10000%;}
                                 /* If you're adding a new class here, add it to browserOutput.css too! */
                                 ;
                                 """;

    private static RichTextLabel Output(string html) {
        var serialization = IoCManager.Resolve<ISerializationManager>();
        var parser = new DMFParser(new DMFLexer(Skin), serialization);
        var window = new ControlWindow(parser.Interface().WindowDescriptors.Single());
        Assert.That(parser.Errors, Is.Empty);
        window.CreateChildControls();

        var output = window.ChildControls.OfType<ControlOutput>().Single();
        var (key, value) = ParamsHelpers.EnumerateWinsetParams(Style).Single();
        var winset = DMFParser.GlobalWinSet(key, value, serialization)!;
        Assert.That(winset.Element, Is.EqualTo("window1.msay_output"));
        output.SetProperty(winset.Attribute, winset.Value, manualWinset: true);

        output.Output(html, null);
        return Descendants(output.UIElement).OfType<RichTextLabel>().Single();
    }

    private static IEnumerable<Control> Descendants(Control control) =>
        control.Children.SelectMany(child => Descendants(child).Prepend(child));

    /// <summary>The innermost font and color of each piece of text. No color is the control's text-color.</summary>
    private static List<(string Text, string? Font, Color? Color)> Runs(RichTextLabel label) {
        var runs = new List<(string, string?, Color?)>();
        var open = new Stack<MarkupNode>();

        foreach (var node in label.Nodes) {
            if (node.Name == null) {
                var color = open.Select(tag => tag.Attributes.GetValueOrDefault("color").ColorValue).FirstOrDefault(tagColor => tagColor != null);
                runs.Add((node.Value.StringValue!, open.Peek().Value.StringValue, color));
            } else if (node.Closing) {
                open.Pop();
            } else {
                open.Push(node);
            }
        }

        return runs;
    }

    [Test]
    public void ClassesAndTagsGiveColorsAndFonts() {
        Assert.That(Runs(Output("[16:26] <span class='notice'>PM to-<b>Admins</b>: hi</span>")), Is.EqualTo(new (string, string?, Color?)[] {
            ("[16:26] ", null, null),
            ("PM to-", MapTextFonts.SansRegular, Color.FromHex("#000099")),
            ("Admins", MapTextFonts.SansBold, Color.FromHex("#000099")),
            (": hi", MapTextFonts.SansRegular, Color.FromHex("#000099"))
        }));

        Assert.That(Runs(Output("<font color='red'>PM from-<b>key</b>: hi</font>")), Is.EqualTo(new (string, string?, Color?)[] {
            ("PM from-", MapTextFonts.SansRegular, Color.Red),
            ("key", MapTextFonts.SansBold, Color.Red),
            (": hi", MapTextFonts.SansRegular, Color.Red)
        }));

        Assert.That(Runs(Output("<span class='prefix'>MOD: <span class='warning'>a</span></span><i>b</i><span class='siliconsay'>c</span>")),
            Is.EqualTo(new (string, string?, Color?)[] {
                ("MOD: ", MapTextFonts.SansBold, null),
                ("a", MapTextFonts.SansBoldItalic, Color.Red),
                ("b", MapTextFonts.SansItalic, null),
                ("c", MapTextFonts.MonoRegular, null)
            }));
    }

    /// <summary>
    /// The engine's labels skip every tag but a few of its own unless told otherwise, so all text was the same size and color
    /// </summary>
    [Test]
    public void LabelUsesTheFonts() {
        var normal = Width("Administrator");

        Assert.That(normal, Is.GreaterThan(0));
        Assert.That(Width("<font size=4>Administrator</font>"), Is.GreaterThan(normal));
        Assert.That(Width("<b>Administrator</b>"), Is.GreaterThan(normal));
        Assert.That(Width("<font color='red'>Administrator</font>"), Is.EqualTo(normal));
    }

    /// <summary>Text from players can have any size in it, and letters that are too large for the engine's font textures make it throw</summary>
    [Test]
    public void SizesAreLimited() {
        var largest = Width("<font size=7>W</font>");

        Assert.That(Width("<font size=20>W</font>"), Is.EqualTo(largest));
        Assert.That(Width("<font size=+9>W</font>"), Is.EqualTo(largest));
        Assert.That(Width("<font size=99999999999>W</font>"), Is.EqualTo(largest));
        Assert.That(Width("<font size=7><font size=7><big>W</big></font></font>"), Is.EqualTo(largest));

        // Sizes in CSS aren't used
        var normal = Width("W");
        Assert.That(Width("<span style='font-size: 10000px'>W</span>"), Is.EqualTo(normal));
        Assert.That(Width("<span style='font: 10000px sans-serif'>W</span>"), Is.EqualTo(normal));
        Assert.That(Width("<font style='font-size: 10000%'>W</font>"), Is.EqualTo(normal));
        Assert.That(Width("<span class='huge'>W</span>"), Is.EqualTo(normal));
    }

    private static float Width(string html) {
        var label = Output(html);
        label.Measure(new Vector2(1000, 1000));
        return label.DesiredSize.X;
    }
}
