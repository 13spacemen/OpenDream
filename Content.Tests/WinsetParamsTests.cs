using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamShared.Dream;
using OpenDreamShared.Interface.DMF;

namespace Content.Tests;

/// <summary>
/// Decoding the parameters of a winset()
/// </summary>
[TestFixture]
public sealed class WinsetParamsTests {
    private static Dictionary<string, string> Parse(string winsetParams) {
        return ParamsHelpers.EnumerateWinsetParams(winsetParams).ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    [Test]
    public void IgnoresSpacesAroundKeysAndValues() {
        // vgstation13's dark mode winsets colors this way, and BYOND accepts it
        var winsets = Parse("background-color = #282828; text-color = #a4bad6");

        Assert.That(winsets, Has.Count.EqualTo(2));
        Assert.That(winsets["background-color"], Is.EqualTo("#282828"));
        Assert.That(winsets["text-color"], Is.EqualTo("#a4bad6"));
    }

    [Test]
    public void KeepsSpacesInsideQuotesAndEncodedSpaces() {
        var winsets = Parse("text = \" padded \" ; title=a%20b%20");

        Assert.That(winsets["text"], Is.EqualTo("\" padded \""));
        Assert.That(winsets["title"], Is.EqualTo("a b "));
    }

    [Test]
    public void QuotedValuesKeepSeparators() {
        var winsets = Parse("command=\".winset \\\"a=1;b=2\\\"\";is-visible=true");

        Assert.That(winsets["command"], Is.EqualTo("\".winset \\\"a=1;b=2\\\"\""));
        Assert.That(winsets["is-visible"], Is.EqualTo("true"));
    }

    [Test]
    public void SpacesSeparateParameters() {
        // vgstation13's Tab macro. Only the macro set used to change, so the command bar never got the focus.
        var winsets = Parse("mainwindow.macro=macro hotkey_toggle.is-checked=false input.focus=true");

        Assert.That(winsets, Is.EqualTo(new Dictionary<string, string> {
            ["mainwindow.macro"] = "macro",
            ["hotkey_toggle.is-checked"] = "false",
            ["input.focus"] = "true"
        }));

        winsets = Parse("a.text=\"foo bar\" a.is-checked = true;b.text=c%20d+e b.image='my icon.png' b.size=1x1");

        Assert.That(winsets, Is.EqualTo(new Dictionary<string, string> {
            ["a.text"] = "\"foo bar\"",
            ["a.is-checked"] = "true",
            ["b.text"] = "c d e",
            ["b.image"] = "'my icon.png'",
            ["b.size"] = "1x1"
        }));
    }

    [Test]
    public void SpacesEndUnquotedValues() {
        var winsets = Parse("text=foo bar;is-checked=true");

        Assert.That(winsets["text"], Is.EqualTo("foo"));
        Assert.That(winsets["is-checked"], Is.EqualTo("true"));
    }

    [TestCase("toggle.is-checked=true ? a.text=b a.size=1x1 : a.text=c", "toggle.is-checked")]
    [TestCase("window.macro!=macro ? window.macro=macro input.focus=true : window.macro=hotkeymode", "window.macro!")]
    public void ConditionalsStayWhole(string winset, string key) {
        Assert.That(Parse(winset), Is.EqualTo(new Dictionary<string, string> {
            [key] = winset.Substring(key.Length + 1)
        }));
    }

    [Test]
    public void ElementValuesLoseTheirQuotes() {
        // tgui tells the server its window closed with winset(client, id, "on-close=\"uiclose [id]\"")
        var winsets = Parse("on-close=\"uiclose tgui-window-1\";title=\"say \\\"hi\\\"\";size=480x480");

        Assert.That(DMFParser.ElementWinSetValue(winsets["on-close"]), Is.EqualTo("uiclose tgui-window-1"));
        Assert.That(DMFParser.ElementWinSetValue(winsets["title"]), Is.EqualTo("say \"hi\""));
        Assert.That(DMFParser.ElementWinSetValue(winsets["size"]), Is.EqualTo("480x480"));
        Assert.That(DMFParser.ElementWinSetValue("\"a\" \"b\""), Is.EqualTo("\"a\" \"b\""));
    }
}
