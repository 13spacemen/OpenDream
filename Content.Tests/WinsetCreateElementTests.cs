using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamShared.Dream;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// Creating a control with winset(), e.g. winset(usr, "newbutton", "parent=mainwindow;type=button")
/// </summary>
[TestFixture]
public sealed class WinsetCreateElementTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void InitializeSerialization() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();
    }

    [TestCase("browser")]
    [TestCase("Browser")]
    [TestCase("BROWSER")]
    public void TypeIsCaseInsensitive(string type) {
        var serializationManager = IoCManager.Resolve<ISerializationManager>();
        var mapWindow = new WindowDescriptor("mapwindow");

        // What vgstation13's tooltips winset on every login, before browse()ing into the new control.
        // A lower-case type used to create nothing, so that browse() opened an empty popup window instead.
        var descriptor = mapWindow.CreateChildDescriptor(serializationManager, new Dictionary<string, string> {
            ["id"] = "tooltip123",
            ["parent"] = "mapwindow",
            ["type"] = type,
            ["pos"] = "0,0",
            ["size"] = "1x1",
            ["is-visible"] = "false",
            ["background-color"] = "#000"
        });

        Assert.That(descriptor, Is.InstanceOf<ControlDescriptorBrowser>());
        Assert.That(mapWindow.ControlDescriptors, Does.Contain(descriptor));

        // The same as a DMF-defined browser, which winexists() reports
        Assert.That(descriptor!.Type.Value, Is.EqualTo("BROWSER"));
    }

    // vgstation13's RPD makes its browser as "window.browser", and then sends its page to that
    [TestCase("browser", "browser")]
    [TestCase("browser_[0x210039a0].browser", "browser")]
    [TestCase("mapwindow.tooltip123", "tooltip123")]
    public void WindowIsNotPartOfTheId(string controlId, string expected) {
        Assert.That(DMFParser.GetIdInWindow(controlId), Is.EqualTo(expected));
    }

    /// <summary>
    /// A global winset's parameters, read the way the client's winset reads them
    /// </summary>
    private static Dictionary<string, DMFWinSet?> ParseGlobalWinSet(string winsetParams) {
        var serializationManager = IoCManager.Resolve<ISerializationManager>();

        return ParamsHelpers.EnumerateWinsetParams(winsetParams)
            .ToDictionary(pair => pair.Key, pair => DMFParser.GlobalWinSet(pair.Key, pair.Value, serializationManager));
    }

    [Test]
    public void ByondUiMakesAMapWithAGlobalWinset() {
        // What a camera console's ByondUi winsets through its window's byond://winset link, which quotes every value.
        // Its position and size come from the page's layout, and aren't whole numbers.
        var winsets = ParseGlobalWinSet("id=\"camera_console_[0x2000a1c]_map\";type=\"map\";parent=\"tgui-window-1\";" +
                                        "pos=\"12.5,40.75\";size=\"600.333x400.5\"");

        Assert.That(DMFParser.TryGetParentedWinSet(winsets, out var id, out var attributes), Is.True);
        Assert.That(id, Is.EqualTo("camera_console_[0x2000a1c]_map"));
        Assert.That(attributes, Is.EqualTo(new Dictionary<string, string> {
            ["type"] = "map",
            ["parent"] = "tgui-window-1",
            ["pos"] = "12.5,40.75",
            ["size"] = "600.333x400.5"
        }));

        // What it makes in the window
        var serializationManager = IoCManager.Resolve<ISerializationManager>();
        var window = new WindowDescriptor("tgui-window-1");
        attributes!.Remove("parent");
        attributes["id"] = id!;
        var descriptor = window.CreateChildDescriptor(serializationManager, attributes);

        Assert.That(descriptor, Is.InstanceOf<ControlDescriptorMap>());
        var map = (ControlDescriptorMap)descriptor!;
        Assert.That(map.Id.Value, Is.EqualTo(id));
        Assert.That(map.Pos, Is.EqualTo(new DMFPropertyPos(12, 40)));
        Assert.That(map.Size, Is.EqualTo(new DMFPropertySize(600, 400)));
        Assert.That(map.IsDefault.Value, Is.False);
    }

    [TestCase("parent=\"\";id=\"camera_console_[0x2000a1c]_map\"")] // ByondUi unmounting, through the link
    [TestCase("id=camera_console_map;parent=")] // winset(usr, null, "id=camera_console_map;parent=")
    public void EmptyParentTakesTheElementOut(string winsetParams) {
        var winsets = ParseGlobalWinSet(winsetParams);

        Assert.That(DMFParser.TryGetParentedWinSet(winsets, out var id, out var attributes), Is.True);
        Assert.That(id, Does.StartWith("camera_console_"));
        Assert.That(attributes, Is.EqualTo(new Dictionary<string, string> { ["parent"] = "" }));
    }

    [TestCase("id=button1;text=Hi")] // Only sets attributes
    [TestCase("parent=window1;type=button")] // No id
    [TestCase("id=button1;parent=window1;window1.title=Hi")] // Also sets another element's attribute
    [TestCase("id=button1;parent=window1;command=say")] // Also runs a command
    public void OtherGlobalWinsetsMakeNothing(string winsetParams) {
        var winsets = ParseGlobalWinSet(winsetParams);

        Assert.That(DMFParser.TryGetParentedWinSet(winsets, out _, out _), Is.False);
    }

    [Test]
    public void SecondaryMapFitsItsScreenObjects() {
        // A camera console's map: its view at 1,1, plane masters at CENTER, and a background filling the camera's view
        var objects = new[] {
            (new ScreenLocation("camera_console_[0x2000a1c]_map:1,1"), Vector2i.One),
            (new ScreenLocation("camera_console_[0x2000a1c]_map:CENTER"), Vector2i.One),
            (new ScreenLocation("camera_console_[0x2000a1c]_map:1,1 to 15,13"), Vector2i.One)
        };

        Assert.That(objects[0].Item1.MapControl, Is.EqualTo("CAMERA_CONSOLE_[0X2000A1C]_MAP"));
        Assert.That(SecondaryMapViewExtent(objects), Is.EqualTo((Vector2i.Zero, new Vector2i(15, 13))));

        // A big icon reaches further, and the view starts at the lowest object
        Assert.That(SecondaryMapViewExtent([
            (new ScreenLocation("map1:3,2"), new Vector2i(2, 3)),
            (new ScreenLocation("map1:5:16,5"), Vector2i.One)
        ]), Is.EqualTo((new Vector2i(2, 1), new Vector2i(3, 4))));

        // The end of a range may be the view's edge, which depends on the rest
        Assert.That(SecondaryMapViewExtent([
            (new ScreenLocation("map1:1,1 to 7,5"), Vector2i.One),
            (new ScreenLocation("map1:WEST,SOUTH to EAST,NORTH"), Vector2i.One)
        ]), Is.EqualTo((Vector2i.Zero, new Vector2i(7, 5))));

        // Nothing to fit
        Assert.That(SecondaryMapViewExtent([(new ScreenLocation("map1:CENTER"), Vector2i.One)]), Is.EqualTo((Vector2i.Zero, Vector2i.One)));
    }

    private static (Vector2i, Vector2i) SecondaryMapViewExtent((ScreenLocation, Vector2i)[] objects) {
        return OpenDreamClient.Rendering.SecondaryMapView.GetExtent(objects);
    }
}
