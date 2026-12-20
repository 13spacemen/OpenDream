using NUnit.Framework;
using OpenDreamClient.Rendering.View3D;

namespace Content.Tests;

/// <summary>
/// Picking the map atoms that the 3D view draws as boxes, doors and so on
/// </summary>
[TestFixture]
public sealed class View3DAtomRulesTests {
    private static bool Matches(string rules, int plane = 4, float layer = 5, string? name = "steel door", string? iconState = "door_closed") {
        var parsed = new AtomRules();
        parsed.Parse(rules);
        return parsed.Matches(plane, layer, name, iconState);
    }

    [TestCase("", false)]
    [TestCase("4:5", true)]
    [TestCase("4:5.5", false)]
    [TestCase("-4:5", false)]
    [TestCase("3:5, 4:5", true)]
    [TestCase("4:4.5-5.5", true)]
    [TestCase("4:5-6", true)]
    [TestCase("4:5.1-6", false)]
    [TestCase("4:5:door", true)]
    [TestCase("4:5:!open", true)]
    [TestCase("4:5:open", false)]
    [TestCase("DOOR", true)]
    [TestCase("window", false)]
    [TestCase("door:closed", true)]
    [TestCase("door:!closed", false)]
    [TestCase("!door", false, Description = "Leaves atoms out, but picks none")]
    [TestCase("4:5, !steel", false)]
    [TestCase("4:5, !steel:open", true, Description = "Only leaves out those with the icon state")]
    [TestCase(" , ,door,", true)]
    public void PicksAtoms(string rules, bool expected) {
        Assert.That(Matches(rules), Is.EqualTo(expected));
    }

    [TestCase("-3:-5--2", -3, -4f, true)]
    [TestCase("-3:-5", -3, -5f, true)]
    [TestCase("-3:-5--2", -3, 0f, false)]
    [TestCase("1:9.9-10.1", 1, 10f, true)]
    public void PicksPlanesAndLayers(string rules, int plane, float layer, bool expected) {
        Assert.That(Matches(rules, plane, layer), Is.EqualTo(expected));
    }

    [Test]
    public void AtomsWithoutANameOrIconState() {
        Assert.That(Matches("door", name: null), Is.False);
        Assert.That(Matches("4:5, !door", name: null), Is.True);
        Assert.That(Matches("4:5:closed", iconState: null), Is.False);
        Assert.That(Matches("4:5:!closed", iconState: null), Is.True);
    }

    [Test]
    public void ParsingAgainReplacesTheRules() {
        var rules = new AtomRules();
        rules.Parse("door, 4:5, !wall");
        rules.Parse("wall");

        Assert.That(rules.Matches(4, 5, "door", null), Is.False);
        Assert.That(rules.Matches(4, 5, "wall", null), Is.True);
    }
}
