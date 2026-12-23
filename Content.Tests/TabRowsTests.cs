using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface.Controls.UI;

namespace Content.Tests;

/// <summary>
/// Where tabs go that don't fit in one row. The numbers are from BYOND 516.1689 with the tabs Status, Inventory, Admin and Commands.
/// </summary>
[TestFixture]
public sealed class TabRowsTests {
    private static readonly int[] Widths = [42, 56, 42, 64];

    private static string? Place(int controlWidth, int selected = 0, int[]? widths = null) {
        var places = WindowsTabContainer.PlaceInRows(widths ?? Widths, controlWidth - 2, selected);

        return places == null ? null : string.Join(" ", places.Select(place => $"{place.Row}:{place.Left}+{place.Width}"));
    }

    [TestCase(219)]
    [TestCase(214)]
    [TestCase(210)]
    public void OneRow(int controlWidth) {
        Assert.That(Place(controlWidth), Is.Null);
    }

    [TestCase(206, "1:0+94 1:94+108 0:0+90 0:90+112")]
    [TestCase(202, "1:0+92 1:92+106 0:0+88 0:88+110")]
    [TestCase(198, "1:0+90 1:90+104 0:0+86 0:86+108")]
    [TestCase(192, "1:0+87 1:87+101 0:0+83 0:83+105")]
    [TestCase(165, "1:0+74 1:74+87 0:0+70 0:70+91")]
    [TestCase(137, "1:0+60 1:60+73 0:0+56 0:56+77")]
    [TestCase(124, "1:0+53 1:53+67 0:0+49 0:49+71")]
    [TestCase(114, "1:0+48 1:48+62 0:0+44 0:44+66")]
    [TestCase(106, "2:0+44 2:44+58 0:0+102 1:0+102")]
    public void Rows(int controlWidth, string expected) {
        Assert.That(Place(controlWidth), Is.EqualTo(expected));
    }

    [Test]
    public void SelectedRowIsAtTheBottom() {
        Assert.That(Place(192, 1), Is.EqualTo("1:0+87 1:87+101 0:0+83 0:83+105"));
        Assert.That(Place(192, 2), Is.EqualTo("0:0+87 0:87+101 1:0+83 1:83+105"));

        // With three rows, the other two stay in order
        Assert.That(Place(110, 2), Is.EqualTo("0:0+46 0:46+60 2:0+106 1:0+106"));
        Assert.That(Place(110, 3), Is.EqualTo("0:0+46 0:46+60 1:0+106 2:0+106"));
    }

    [Test]
    public void OneTabToARow() {
        Assert.That(Place(69, 1), Is.EqualTo("0:0+65 3:0+65 1:0+65 2:0+65"));
    }

    [Test]
    public void FirstTabsGetTheOddPixels() {
        // 7 pixels for 4 tabs in the first row
        Assert.That(Place(211, 0, [50, 50, 50, 50, 180]), Is.EqualTo("1:0+52 1:52+52 1:104+52 1:156+51 0:0+207"));
    }
}
