using System.Collections.Generic;
using NUnit.Framework;
using OpenDreamClient.Interface.Html;

namespace Content.Tests;

/// <summary>
/// The CSS reader for a control's style parameter, which maptext classes use (e.g. SS13 runechat's "center black_outline")
/// </summary>
[TestFixture]
public sealed class StyleSheetTests {
    private const string MapStyle =
        ".center { text-align: center; } /* comment { color: red } */ .black_outline { -dm-text-outline: 1px black } " +
        ".maptext { font-family: 'Small Fonts'; color: white; } .redtext { color: #FF0000; } span.ignored { color: blue } .a, .b { font-weight: bold }";

    [Test]
    public void AppliesMatchingClasses() {
        var style = new Dictionary<string, string>();
        new StyleSheet(MapStyle).Apply("center maptext say black_outline", style);

        Assert.That(style["text-align"], Is.EqualTo("center"));
        Assert.That(style["-dm-text-outline"], Is.EqualTo("1px black"));
        Assert.That(style["color"], Is.EqualTo("white"));
        Assert.That(style["font-family"], Is.EqualTo("'Small Fonts'"));
    }

    [Test]
    public void LaterRuleWins() {
        // Source order decides between classes of equal specificity, not the order in the class attribute
        var style = new Dictionary<string, string>();
        new StyleSheet(MapStyle).Apply("redtext maptext", style);

        Assert.That(style["color"], Is.EqualTo("#FF0000"));
    }

    [Test]
    public void SkipsCommentsAndOtherSelectors() {
        var style = new Dictionary<string, string>();
        var sheet = new StyleSheet(MapStyle);
        sheet.Apply("comment ignored", style);
        Assert.That(style, Is.Empty);

        sheet.Apply("b", style);
        Assert.That(style["font-weight"], Is.EqualTo("bold"));
    }

    [Test]
    public void ParsesInlineDeclarations() {
        var declarations = StyleSheet.ParseDeclarations("color: #81e881; TEXT-ALIGN: right !important;; bad");

        Assert.That(declarations, Is.EqualTo(new List<(string, string)> {
            ("color", "#81e881"),
            ("text-align", "right")
        }));
    }

    [Test]
    public void FontShorthandWithOnlyAFamilyIsDropped() {
        // vgstation13's status displays. font:'Arial Black' has no size, so it isn't a valid font shorthand,
        // and CSS drops it: the 5pt before it stands.
        var style = new Dictionary<string, string>();
        foreach (var (property, value) in StyleSheet.ParseDeclarations("font-size:5pt;color:#09f;font:'Arial Black';text-align:center;"))
            StyleSheet.SetDeclaration(style, property, value);

        Assert.That(style, Is.EqualTo(new Dictionary<string, string> {
            ["font-size"] = "5pt",
            ["color"] = "#09f",
            ["text-align"] = "center"
        }));
    }

    [Test]
    public void FontShorthandReadsQuotedFamilies() {
        // A quoted family is one word, spaces and all
        var style = new Dictionary<string, string>();
        StyleSheet.SetDeclaration(style, "font", "bold 6pt 'Arial Black'");
        Assert.That(style["font-weight"], Is.EqualTo("bold"));
        Assert.That(style["font-size"], Is.EqualTo("6pt"));
        Assert.That(style["font-family"], Is.EqualTo("'Arial Black'"));

        var list = new Dictionary<string, string>();
        StyleSheet.SetDeclaration(list, "font", "condensed italic 7px/1.1 \"Small Fonts\", 'Arial Black', sans-serif");
        Assert.That(list["font-style"], Is.EqualTo("italic"));
        Assert.That(list["font-size"], Is.EqualTo("7px"));
        Assert.That(list["line-height"], Is.EqualTo("1.1"));
        Assert.That(list["font-family"], Is.EqualTo("\"Small Fonts\", 'Arial Black', sans-serif"));
    }

    [Test]
    public void InvalidFontShorthandIsDropped() {
        // As in CSS, a font shorthand without a valid size, line-height or family changes nothing
        string[] invalid = [
            "'Arial Black'", "\"Arial Black\"", "Arial Black", "bold Arial", "bold 'Arial Black'", "'Arial Black' 6pt",
            "6pt", "bold 6pt", "6pt/", "6pt/ Arial", "6pt/big Arial", "-6pt Arial", "big Arial"
        ];

        foreach (var value in invalid) {
            var style = new Dictionary<string, string> { ["font-size"] = "5pt", ["font-weight"] = "bold" };
            StyleSheet.SetDeclaration(style, "font", value);

            Assert.That(style, Is.EqualTo(new Dictionary<string, string> { ["font-size"] = "5pt", ["font-weight"] = "bold" }), value);
        }
    }
}
