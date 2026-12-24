using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamClient.Interface.Html;
using OpenDreamClient.Rendering;
using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamShared.Dream;
using OpenDreamShared.Interface.DMF;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Robust.UnitTesting;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Tests;

/// <summary>
/// The colors, fonts and links of HTML in an output control, such as the admin messages in vgstation13's Special tab
/// </summary>
[TestFixture]
public sealed class OutputTextTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);

        var uriOpener = new Mock<IUriOpener>();
        uriOpener.Setup(opener => opener.OpenUri(It.IsAny<Uri>())).Callback<Uri>(uri => _opened.Add(uri.AbsoluteUri));
        IoCManager.RegisterInstance<IUriOpener>(uriOpener.Object, overwrite: true);
    }

    /// <summary>What clicks did: the commands that ran and the websites that were opened</summary>
    private readonly List<string> _opened = new();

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

        ((DummyDreamInterfaceManager)IoCManager.Resolve<IDreamInterfaceManager>()).CommandRun += _opened.Add;
    }

    [SetUp]
    public void ForgetClicks() {
        _opened.Clear();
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

    private static RichTextLabel Output(string html, string style = Style) => Descendants(CreateOutput(html, style)).OfType<RichTextLabel>().Single();

    private static Control CreateOutput(string html, string style) {
        var output = CreateOutput(style);
        output.Output(html, null);
        return output.UIElement;
    }

    private static ControlOutput CreateOutput(string style) {
        var serialization = IoCManager.Resolve<ISerializationManager>();
        var parser = new DMFParser(new DMFLexer(Skin), serialization);
        var window = new ControlWindow(parser.Interface().WindowDescriptors.Single());
        Assert.That(parser.Errors, Is.Empty);
        window.CreateChildControls();

        var output = window.ChildControls.OfType<ControlOutput>().Single();
        var (key, value) = ParamsHelpers.EnumerateWinsetParams(style).Single();
        var winset = DMFParser.GlobalWinSet(key, value, serialization)!;
        Assert.That(winset.Element, Is.EqualTo("window1.msay_output"));
        output.SetProperty(winset.Attribute, winset.Value, manualWinset: true);

        return output;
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
        label.Stylesheet = CreateStylesheet();
        label.ForceRunStyleUpdate();
        label.Measure(new Vector2(1000, 1000));
        return label.DesiredSize.X;
    }

    /// <summary>The default font in the game. Its height is also that of a label's first line.</summary>
    private static Stylesheet CreateStylesheet() {
        var font = new VectorFont(IoCManager.Resolve<IResourceCache>().GetResource<FontResource>("/Fonts/NotoSans-Regular.ttf"), 12);

        return new Stylesheet([StylesheetHelpers.Element().Prop("font", font)]);
    }

    /// <summary>Puts the text in a window of this width, and draws it</summary>
    private static OutputLabel Show(string html, float width = 1000, float scale = 1, string style = Style) {
        var root = IoCManager.Resolve<IUserInterfaceManager>().RootControl;
        root.GetType().GetProperty("UIScaleSet", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(root, scale);

        var output = CreateOutput(html, style);
        output.Orphan(); // From the window of the skin
        output.SetSize = new Vector2(width, 400);
        output.HorizontalAlignment = Control.HAlignment.Left;
        output.VerticalAlignment = Control.VAlignment.Top;
        output.Stylesheet = CreateStylesheet();

        foreach (var previous in root.Children.OfType<OutputControl>().ToArray())
            previous.Orphan();
        root.AddChild(output);
        CallManager("FrameUpdate", new FrameEventArgs(0.01f));

        var label = Descendants(output).OfType<OutputLabel>().Single();
        Draw(label);
        return label;
    }

    /// <summary>Draws the label, and returns its underlines, in pixels</summary>
    private static List<(UIBox2 Box, Color Color)> Draw(RichTextLabel label) {
        var underlines = new List<(UIBox2, Color)>();
        var handle = new Mock<DrawingHandleScreen>(Texture.Transparent);
        handle.Setup(mock => mock.DrawRect(It.IsAny<UIBox2>(), It.IsAny<Color>(), It.IsAny<bool>()))
            .Callback<UIBox2, Color, bool>((box, color, _) => underlines.Add((box, color)));

        label.GetType().GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(DrawingHandleScreen)])!.Invoke(label, [handle.Object]);
        return underlines;
    }

    private static object? CallManager(string method, params object?[] arguments) {
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        return uiManager.GetType().GetMethods().Single(candidate => candidate.Name == method).Invoke(uiManager, arguments);
    }

    private static ScreenCoordinates Pointer(Vector2 position) =>
        new(position, IoCManager.Resolve<IUserInterfaceManager>().RootControl.Window.Id);

    /// <summary>Does what the input manager does when the mouse button goes down here and up there, in pixels</summary>
    private static void Drag(Vector2 from, Vector2 to) {
        CallManager("HandleCanFocusDown", Pointer(from), null);
        CallManager("KeyBindDown", new BoundKeyEventArgs(EngineKeyFunctions.UIClick, BoundKeyState.Down, Pointer(from), true));
        CallManager("KeyBindUp", new BoundKeyEventArgs(EngineKeyFunctions.UIClick, BoundKeyState.Up, Pointer(to), true));
        CallManager("HandleCanFocusUp");
    }

    /// <summary>Just above the middle of an underline, in the window</summary>
    private static Vector2 Above(OutputLabel label, UIBox2 underline) => label.GlobalPixelPosition + new Vector2(underline.Center.X, underline.Top - 4);

    [TestCase(1f)]
    [TestCase(1.5f)]
    public void LinksAreClicked(float scale) {
        // An admin's copy of a PM
        var label = Show("<span class='notice'>PM:<a href='?priv_msg=[0x2100001]'>Bob</a>(<A HREF='?src=[0x2100002];adminmoreinfo=[0x3000003]'>?</A>)</span>", scale: scale);
        var underlines = Draw(label);

        Assert.That(underlines.Select(underline => underline.Color), Is.EqualTo(new[] { Color.Blue, Color.Blue }));
        if (scale == 1) {
            Assert.That(underlines[0].Box.Left, Is.EqualTo(Width("<span class='notice'>PM:</span>")).Within(1));
            Assert.That(underlines[0].Box.Right, Is.EqualTo(Width("<span class='notice'>PM:Bob</span>")).Within(1));
        }

        var bob = Above(label, underlines[0].Box);
        var info = Above(label, underlines[1].Box);
        Drag(bob, bob);
        Assert.That(_opened, Is.EqualTo(new[] { "byond://?priv_msg=[0x2100001]" }));
        Drag(info, info);
        Assert.That(_opened[1..], Is.EqualTo(new[] { "byond://?src=[0x2100002];adminmoreinfo=[0x3000003]" }));

        // Only a click that starts and ends on the same link follows it
        _opened.Clear();
        var plain = bob with { X = label.GlobalPixelPosition.X + 3 };
        Drag(plain, plain);
        Drag(plain, bob);
        Drag(bob, plain);
        Drag(bob, info);
        Drag(bob, bob + new Vector2(0, 200));
        Assert.That(_opened, Is.Empty);

        // The mouse only changes over a link, and the rest of the text lets it through
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        Assert.That(uiManager.MouseGetControl(Pointer(bob)), Is.SameAs(label));
        Assert.That(label.DefaultCursorShape, Is.EqualTo(Control.CursorShape.Hand));
        Assert.That(uiManager.MouseGetControl(Pointer(plain)), Is.Not.SameAs(label));
    }

    // The first five were clicked in BYOND 516.1689. Nothing but Topic() and websites is opened.
    [TestCase("<a href='?x=1;y=[0x3000000]'>link</a>", "byond://?x=1;y=[0x3000000]")]
    [TestCase("<a href='byond://?x=2'>link</a>", "byond://?x=2")]
    [TestCase("<A HREF=\"?x=3&amp;z=4\">link</A>", "byond://?x=3&z=4")]
    [TestCase("<b><a href='?x=8'>link</a></b>", "byond://?x=8")]
    [TestCase("<a href=''>link</a>", null)]
    [TestCase("<a href=?x=1>link</a>", "byond://?x=1")]
    [TestCase("<a href='?x=%2541&amp;amp;b'>link</a>", "byond://?x=%2541&amp;b")]
    [TestCase("<a href='https://wiki.example/index.php?title=A&amp;b=c'>link</a>", "https://wiki.example/index.php?title=A&b=c")]
    [TestCase("<a href=http://wiki.example/a/>link</a>", "http://wiki.example/a/")]
    [TestCase("<a href='file:///C:/Windows/System32/calc.exe'>link</a>", null)]
    [TestCase("<a href='C:\\Windows\\System32\\calc.exe'>link</a>", null)]
    [TestCase("<a href='\\\\server\\share\\a.exe'>link</a>", null)]
    [TestCase("<a href='ms-settings:'>link</a>", null)]
    [TestCase("<a href='javascript:alert(1)'>link</a>", null)]
    [TestCase("<a href='.quit'>link</a>", null)]
    [TestCase("<a href='byond://winset?command=.quit'>link</a>", null)]
    [TestCase("<a href='byond://other.example:1234'>link</a>", null)]
    [TestCase("<a href='ss14://other.example'>link</a>", null)]
    [TestCase("<a href='/wiki'>link</a>", null)]
    public void OnlyTopicsAndWebsitesAreOpened(string html, string? opened) {
        var label = Show(html);
        var link = Above(label, Draw(label).Single().Box);

        Drag(link, link);
        Assert.That(_opened, Is.EqualTo(opened == null ? [] : new[] { opened }));
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public void LinksWrap(float scale) {
        var label = Show("PM <a href='?x=1'>a link that is <b>much</b> longer than the window is wide</a> and <a href='?x=2'>another</a>", width: 130, scale: scale);
        var underlines = Draw(label);
        var lines = underlines.GroupBy(underline => underline.Box.Top).ToList();

        Assert.That(lines, Has.Count.GreaterThan(2));
        foreach (var (box, _) in underlines)
            Drag(Above(label, box), Above(label, box));

        Assert.That(_opened, Has.Count.EqualTo(underlines.Count));
        Assert.That(_opened.Distinct(), Is.EqualTo(new[] { "byond://?x=1", "byond://?x=2" }));

        // It can be pressed on one line and released on the next
        _opened.Clear();
        Drag(Above(label, lines[0].First().Box), Above(label, lines[1].First().Box));
        Assert.That(_opened, Is.EqualTo(new[] { "byond://?x=1" }));
    }

    [Test]
    public void ScrollsWithTheMouseOverALink() {
        var label = Show("<a href='?x=1'>link</a>" + string.Concat(Enumerable.Repeat("<br>line", 100)));
        var link = Above(label, Draw(label).Single().Box);
        ScrollContainer? scroll = null;
        for (Control? parent = label; scroll == null; parent = parent!.Parent)
            scroll = parent as ScrollContainer;

        CallManager("MouseWheel", new MouseWheelEventArgs(new Vector2(0, -1), Pointer(link)));
        CallManager("FrameUpdate", new FrameEventArgs(1));
        Assert.That(scroll.GetScrollValue().Y, Is.GreaterThan(0));
        Assert.That(_opened, Is.Empty);
    }

    /// <summary>As BYOND 516.1689 draws them, apart from the style sheet's color</summary>
    [Test]
    public void LinkColors() {
        Assert.That(UnderlineColors("<font color=red><a href='?x=5'>in red</a></font>"), Is.EqualTo(new[] { Color.Blue }));
        Assert.That(UnderlineColors("<a href='?x=6'><font color=green>green</font>rest</a>"), Is.EqualTo(new[] { ColorHelpers.Colors["green"], Color.Blue }));
        Assert.That(UnderlineColors("<a href='?x=1'>link</a><a name='q'>no href</a>"), Is.EqualTo(new[] { Color.Blue }));

        Assert.That(UnderlineColors("<a href='?x=1'>link</a>", "window1.msay_output.link-color=#123456"), Is.EqualTo(new[] { Color.FromHex("#123456") }));
        Assert.That(UnderlineColors("<a href='?x=1'>link</a>", "window1.msay_output.style=\"a, a:link {color: #654321;} a:hover, .motd a {color: red;}\""),
            Is.EqualTo(new[] { Color.FromHex("#654321") }));

        static IEnumerable<Color> UnderlineColors(string html, string style = Style) => Draw(Show(html, style: style)).Select(underline => underline.Color);
    }

    /// <summary>The text of a link is the size it'd be without it, and text without links has nothing of them</summary>
    [Test]
    public void LinksKeepTheirFonts() {
        Assert.That(Width("<font size=4><a href='?x=1'>big</a></font>"), Is.EqualTo(Width("<font size=4>big</font>")));
        Assert.That(Width("<font size=4><a href='?x=1'><b>big</b></a></font>"), Is.EqualTo(Width("<font size=4><b>big</b></font>")));
        Assert.That(Width("<a href='?x=1'><font size=4>big</font></a>"), Is.EqualTo(Width("<font size=4>big</font>")));

        Assert.That(Draw(Show("<a href='?x=1'>link</a>")), Has.Count.EqualTo(1));
        Assert.That(Draw(Show("<a name='x'>anchor</a>")), Is.Empty);
    }

    /// <summary>
    /// An icon is 16x16 and stands on the line that text is written on, which makes only the line it's in taller, as
    /// measured in BYOND 516.1689's output
    /// </summary>
    [Test]
    public void IconsMakeTheirLineTaller() {
        var (height, icons) = Lay($"{Icon(5)} text");
        var plain = Lay($"{Icon(5)} text\ntext").Height - height;
        Assert.That(icons.Single().Size, Is.EqualTo(new Vector2(16, 16)));
        Assert.That(icons.Single().TopLeft, Is.EqualTo(Vector2.Zero));
        Assert.That(height, Is.GreaterThan(plain));

        // Nothing overlaps: every line is below the one before it, and only those with an icon are taller
        Assert.That(Lay($"{Icon(5)} text\ntext\n{Icon(5)}").Height, Is.EqualTo(height * 2 + plain));
        Assert.That(Lay($"text\n{Icon(5)}").Icons.Single().Top, Is.EqualTo(plain));

        // As many as fit go on each line
        icons = Lay(new StringBuilder().Insert(0, Icon(5), 25).ToString(), width: 165).Icons;
        Assert.That(icons.Select(icon => icon.Left), Is.EqualTo(Enumerable.Range(0, 25).Select(i => i % 10 * 16)));
        Assert.That(icons.Select(icon => icon.Top).Distinct().Count(), Is.EqualTo(3));
    }

    private static (float Height, List<UIBox2> Icons) Lay(string html, float width = 1000) {
        var label = Output(html);
        label.Orphan();
        label.Measure(new Vector2(width, float.PositiveInfinity));
        label.Arrange(UIBox2.FromDimensions(Vector2.Zero, label.DesiredSize));

        return (label.DesiredSize.Y, label.Children.Select(icon => icon.Rect).ToList());
    }

    /// <summary>Each pixel is the average of the four it covers, over the background, unless they're all empty</summary>
    [Test]
    public void IconsShrinkOverTheBackground() {
        Rgba32 black = new(0, 0, 0), none = default;
        var shrunk = new Rgba32[4];
        DMIResource.Shrink([
            black, none, none, none,
            none, none, none, none,
            black, black, black, black,
            none, none, black, black
        ], new Vector2i(4, 4), shrunk, 2, new Rgba32(255, 255, 255));

        Assert.That(shrunk, Is.EqualTo(new Rgba32[] { new(192, 192, 192), none, new(128, 128, 128), black }));
    }

    private static string Icon(uint appearanceId) {
        var text = new StringBuilder();
        StringFormatting.AppendIcon(text, appearanceId);
        return text.ToString();
    }

    /// <summary>
    /// The number of an icon's appearance reaches the parser whatever it is, though it has the same bytes as a tab, a tag,
    /// half a surrogate pair or a formatting marker
    /// </summary>
    [TestCase(0u)]
    [TestCase(9u)]
    [TestCase(10u)]
    [TestCase(60u)]
    [TestCase(0xD83Du)]
    [TestCase(0xFF21u)]
    [TestCase(0x12345u)]
    [TestCase(uint.MaxValue)]
    public void IconsKeepTheirNumber(uint appearanceId) {
        var text = $"<B>a-{Icon(appearanceId)}[5]\uFF10</B>";
        var output = StringFormatDecoder.RemoveFormatting(text, keepIcons: true);
        output = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(output)).Replace("\t", "    ");

        var message = new FormattedMessage();
        HtmlParser.Parse(output, message);
        Assert.That(message.Nodes.Where(node => node is { Name: "icon", Closing: false }).Select(node => node.Value.LongValue),
            Is.EqualTo(new long?[] { appearanceId }));
        Assert.That(string.Concat(message.Nodes.Where(node => node.Name == null).Select(node => node.Value.StringValue)), Is.EqualTo("a-[5]"));

        Assert.That(StringFormatDecoder.RemoveFormatting(text), Is.EqualTo("<B>a-[5]</B>"));
    }

    /// <summary>An icon is a control in the label, which its font doesn't draw</summary>
    [Test]
    public void IconsInLinks() {
        var icon = Icon(5);
        var message = new FormattedMessage();
        HtmlParser.ParseForLabel($"{icon}<a href='?x=1'>{icon}</a>{icon}", message, linkColor: Color.Blue);
        Assert.That(message.Nodes.Where(node => node is { Name: "icon", Closing: false }).Select(node => node.Attributes.GetValueOrDefault("href").StringValue),
            Is.EqualTo(new[] { null, "?x=1", null }));

        var label = Show("<a href='?x=2'>link</a>");
        var control = new Control { SetSize = new Vector2(32, 32) };
        control.SetValue(OutputLabel.HrefProperty, "?x=1");
        label.AddChild(control);
        control.Arrange(UIBox2.FromDimensions(100, 0, 32, 32));
        Assert.That(label.GetLinkAt(new Vector2(110, 10)), Is.EqualTo("?x=1"));
        Assert.That(label.GetLinkAt(new Vector2(90, 10)), Is.Null);
    }

    /// <summary>Headings and paragraphs are on lines of their own, with an empty line between them and other text, as in BYOND</summary>
    [TestCase("<h1>big</h1>", "big\n")]
    [TestCase("<h2>two</h2>same", "two\n\nsame")]
    [TestCase("before<h3>inside</h3>after", "before\n\ninside\n\nafter")]
    [TestCase("<h3>x</h3><h3>y</h3>", "x\ny\n")]
    [TestCase("<br><h3>after br</h3>", "\nafter br\n")]
    [TestCase("<h3>line br</h3><br>next", "line br\n\n\nnext")]
    [TestCase("a<p>par</p>tail", "a\n\npar\n\ntail")]
    [TestCase("<p>one<p>two", "one\ntwo")]
    [TestCase("a<pre>pre</pre>b", "apreb")]
    [TestCase("<b>plain</b>", "plain")]
    public void Blocks(string html, string expected) {
        var message = new FormattedMessage();
        HtmlParser.ParseForLabel(html, message);
        Assert.That(string.Concat(message.Nodes.Where(node => node.Name == null).Select(node => node.Value.StringValue)), Is.EqualTo(expected));
    }

    /// <summary>The largest headings are larger than the text they're in</summary>
    [TestCase("<h1>x</h1>", 4)]
    [TestCase("<h2>x</h2>", 3)]
    [TestCase("<h3>x</h3>", null)]
    [TestCase("<h1><small>x</small></h1>", 3)]
    [TestCase("<font size=4><h1>x</h1></font>", 6)]
    public void HeadingSizes(string html, int? size) {
        var message = new FormattedMessage();
        HtmlParser.ParseForLabel(html, message);

        var tags = message.Nodes.TakeWhile(node => node.Name != null).ToList();
        Assert.That(tags.Select(node => node.Attributes.GetValueOrDefault("size").LongValue).LastOrDefault(value => value != null), Is.EqualTo((long?)size));
        Assert.That(tags[^1].Value.StringValue, Is.EqualTo(MapTextFonts.SansBold));
    }

    /// <summary>The only fixed-width font has no bold and italic faces</summary>
    [Test]
    public void BoldFixedWidthText() {
        var message = new FormattedMessage();
        HtmlParser.ParseForLabel("<b><i><tt>x</tt></i></b>", message);

        var tag = message.Nodes.TakeWhile(node => node.Name != null).Last();
        Assert.That(tag.Value.StringValue, Is.EqualTo(MapTextFonts.MonoRegular));
        Assert.That(tag.Attributes.Keys, Is.SupersetOf(new[] { "bold", "italic" }));
    }

    /// <summary>BYOND makes links of web addresses without an &lt;a&gt; around them</summary>
    [TestCase("CODE @ http://github.com/a/b", "http://github.com/a/b")]
    [TestCase("<b>See https://wiki.example/a?b=c&amp;d.</b>", "https://wiki.example/a?b=c&d")]
    [TestCase("(https://wiki.example/a)", "https://wiki.example/a")]
    public void WebAddressesAreLinks(string html, string opened) {
        var label = Show(html);
        var link = Above(label, Draw(label).Single().Box);

        Drag(link, link);
        Assert.That(_opened, Is.EqualTo(new[] { opened }));
    }

    [TestCase("ftp://files.example/a")]
    [TestCase("file:///C:/a.exe byond://other.example:1 http:// nothttp://")]
    public void OtherAddressesAreText(string html) {
        Assert.That(Draw(Show(html)), Is.Empty);
    }

    [TestCase("<html><head><title>How to Play</title></head>x</html>", "How to Play")]
    [TestCase("<TITLE>\n A &amp;\n B </TITLE>", "A & B")]
    [TestCase("<b>none</b>", "")]
    public void PageTitles(string page, string title) {
        Assert.That(HtmlParser.GetTitle(page), Is.EqualTo(title));
    }

    [Test]
    public void FollowsNewLinesUnlessScrolledUp() {
        var label = Show("<a href='?x=1'>link</a>");
        ScrollContainer? scroll = null;
        OutputControl? output = null;
        for (Control? parent = label; output == null; parent = parent!.Parent) {
            scroll ??= parent as ScrollContainer;
            output = parent as OutputControl;
        }

        AddLines(100);
        Assert.That(output.IsScrolledToEnd);
        var end = scroll!.GetScrollValue().Y;
        Assert.That(end, Is.GreaterThan(0));

        AddLines(5);
        Assert.That(scroll.GetScrollValue().Y, Is.GreaterThan(end));

        scroll.SetScrollValue(new Vector2(0, 10));
        AddLines(5);
        Assert.That(scroll.GetScrollValue().Y, Is.EqualTo(10));
        Assert.That(output.IsScrolledToEnd, Is.False);

        void AddLines(int count) {
            for (int i = 0; i < count; i++)
                output.AddMessage(FormattedMessage.FromUnformatted("line"));
            for (int i = 0; i < 4; i++)
                CallManager("FrameUpdate", new FrameEventArgs(0.1f));
        }
    }

    // As in BYOND 516.1689, which has its own green and gold
    [TestCase("green", "#00C000")]
    [TestCase("Green", "#00C000")]
    [TestCase("lime", "#00FF00")]
    [TestCase("gold", "#808000")]
    [TestCase("#123456", "#123456")]
    [TestCase("#0f0", "#00FF00")]
    public void ColorNames(string name, string expected) {
        var color = Color.FromHex(expected);

        Assert.That(Runs(Output($"<font color={name}>a</font>")).Single().Color, Is.EqualTo(color));
        Assert.That(Runs(Output($"<span style='color: {name}'>a</span>")).Single().Color, Is.EqualTo(color));
        Assert.That(HtmlBlocks.Split($"<div style='background-color: {name}'>a</div>").Single().Background, Is.EqualTo(color));
    }

    [Test, Description("Dragging selects letters, a double-click a word and a triple-click a message")]
    public void SelectsText() {
        var output = ShowLines("one two  three", "", $"{Icon(5)}<b>four</b>\nfive", "six");
        var labels = Descendants(output).OfType<OutputLabel>().ToArray();

        Press(At(0, 4));
        Assert.That(output.HasSelection, Is.False);
        Move(At(0, 7));
        Assert.That(output.GetSelectedText(), Is.EqualTo("two"));
        Move(At(0, 0)); // Back over where it started
        Assert.That(output.GetSelectedText(), Is.EqualTo("one "));
        Move(At(3, 2)); // Without the icon, and with the empty line
        Assert.That(output.GetSelectedText(), Is.EqualTo("two  three\r\n\r\nfour\r\nfive\r\nsi"));
        Move(new Vector2(500, 390)); // Below it all
        Assert.That(output.GetSelectedText(), Does.EndWith("\r\nsix"));
        Release(new Vector2(500, 390));
        Move(At(0, 0));
        Assert.That(output.GetSelectedText(), Does.StartWith("two").And.EndWith("six"));

        // The spaces after a word are part of it, and a drag goes on by words
        Press(At(0, 5));
        Release(At(0, 5));
        Press(At(0, 5));
        Assert.That(output.GetSelectedText(), Is.EqualTo("two  "));
        Move(At(0, 1));
        Assert.That(output.GetSelectedText(), Is.EqualTo("one two  "));
        Release(At(0, 1));

        // A third press soon after selects it all
        for (var i = 0; i < 3; i++) {
            Press(At(2, 3));
            Release(At(2, 3));
        }

        Assert.That(output.GetSelectedText(), Is.EqualTo("four\r\nfive"));

        output.SelectAll();
        Assert.That(output.GetSelectedText(), Is.EqualTo("one two  three\r\n\r\nfour\r\nfive\r\nsix"));

        // What's added later isn't selected, and removing what is ends it
        output.AddMessage(FormattedMessage.FromUnformatted("seven"));
        Assert.That(output.GetSelectedText(), Does.EndWith("six"));
        output.RemoveLast(1);
        Assert.That(output.HasSelection, Is.True);
        output.RemoveLast(1);
        Assert.That(output.HasSelection, Is.False);
        Assert.That(output.GetSelectedText(), Is.Empty);
        output.SelectAll();
        output.Clear();
        Assert.That(output.HasSelection, Is.False);
        output.SelectAll();
        Assert.That(output.HasSelection, Is.False);

        // In the window, just right of the left edge of a letter
        Vector2 At(int message, int letter) {
            var label = labels[message];
            for (var x = 0f; x < 300; x++) {
                if (label.GetPositionAt(new Vector2(x, 3)) == letter)
                    return label.GlobalPixelPosition + new Vector2(x, 3);
            }

            throw new ArgumentException($"There's no letter {letter}");
        }
    }

    [Test, Description("The shape of the selection: behind the letters, and a space wider where the end of the line is selected")]
    public void DrawsSelection() {
        var output = ShowLines("one", "two\nthree", "");
        var labels = Descendants(output).OfType<OutputLabel>().ToArray();
        var space = Width("a b") - Width("ab");

        Assert.That(labels.SelectMany(Draw), Is.Empty);
        output.SelectAll();

        var boxes = labels.Select(label => Draw(label).Select(drawn => drawn.Box).ToArray()).ToArray();
        Assert.That(Draw(labels[0]).Single().Color.ToHexNoAlpha(), Is.EqualTo("#9BCAEF"));
        Assert.That(boxes.Select(drawn => drawn.Length), Is.EqualTo(new[] { 1, 2, 1 }));
        Assert.That(boxes[0][0].Width, Is.EqualTo(Width("one") + space).Within(0.1f));
        Assert.That(boxes[1][0].Width, Is.EqualTo(Width("two") + space).Within(0.1f));
        Assert.That(boxes[1][1].Width, Is.EqualTo(Width("three") + space).Within(0.1f));
        Assert.That(boxes[1][1].Top, Is.EqualTo(boxes[1][0].Bottom));
        Assert.That(boxes[2][0].Width, Is.EqualTo(space).Within(0.1f));
        Assert.That(boxes[2][0].Height, Is.EqualTo(boxes[0][0].Height).Within(1));
    }

    private static OutputControl ShowLines(params string[] lines) {
        Show(lines[0]);
        var root = IoCManager.Resolve<IUserInterfaceManager>().RootControl;
        var output = root.Children.OfType<OutputControl>().Single();
        foreach (var line in lines[1..]) {
            var message = new FormattedMessage();
            HtmlParser.ParseForLabel(line, message);
            output.AddMessage(message);
        }

        for (var i = 0; i < 3; i++)
            CallManager("FrameUpdate", new FrameEventArgs(0.01f));

        return output;
    }

    private static void Press(Vector2 position) {
        CallManager("HandleCanFocusDown", Pointer(position), null);
        CallManager("KeyBindDown", new BoundKeyEventArgs(EngineKeyFunctions.UIClick, BoundKeyState.Down, Pointer(position), true));
    }

    private static void Move(Vector2 position) {
        CallManager("MouseMove", new MouseMoveEventArgs(Vector2.Zero, Pointer(position)));
    }

    private static void Release(Vector2 position) {
        CallManager("KeyBindUp", new BoundKeyEventArgs(EngineKeyFunctions.UIClick, BoundKeyState.Up, Pointer(position), true));
        CallManager("HandleCanFocusUp");
    }

    [Test, Description("Output that ends with \\... has what's output next on its line")]
    public void UnfinishedLine() {
        var output = CreateOutput(Style);

        output.Output("before", null);
        output.Output($"<b>one</b>, {StringFormatDecoder.NoNewline}", null);
        Assert.That(Lines(), Is.EqualTo(new[] { "before", "one, " }));
        output.Output($"two, {StringFormatDecoder.NoNewline}", null);
        Assert.That(Lines(), Is.EqualTo(new[] { "before", "one, two, " }));
        output.Output("", null);
        output.Output("after", null);
        Assert.That(Lines(), Is.EqualTo(new[] { "before", "one, two, ", "after" }));

        string[] Lines() => Descendants(output.UIElement).OfType<RichTextLabel>()
            .Select(label => string.Concat(Runs(label).Select(run => run.Item1))).ToArray();
    }
}
