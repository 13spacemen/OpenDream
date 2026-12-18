using NUnit.Framework;
using OpenDreamClient.Interface;

namespace Content.Tests;

[TestFixture]
public sealed class MacroKeybindTests {
    /// <summary>
    /// Which macros BYOND 516.1690 doesn't run while the player types in an INPUT control
    /// </summary>
    [Test]
    [TestCase("A", ExpectedResult = true)]
    [TestCase("A+UP", ExpectedResult = true)]
    [TestCase("SHIFT+B+UP", ExpectedResult = true)]
    [TestCase("1", ExpectedResult = true)]
    [TestCase(",+UP", ExpectedResult = true)]
    [TestCase("SHIFT", ExpectedResult = true)]
    [TestCase("CTRL+UP", ExpectedResult = true)]
    [TestCase("CTRL+A", ExpectedResult = false)]
    [TestCase("CTRL+A+UP", ExpectedResult = false)]
    [TestCase("ALT+1", ExpectedResult = false)]
    [TestCase("TAB", ExpectedResult = false)]
    [TestCase("NORTH", ExpectedResult = false)]
    [TestCase("F1", ExpectedResult = false)]
    // Their presses type or edit, but their releases are free
    [TestCase("SPACE", ExpectedResult = true)]
    [TestCase("SPACE+UP", ExpectedResult = false)]
    [TestCase("BACK", ExpectedResult = true)]
    [TestCase("BACK+UP", ExpectedResult = false)]
    [TestCase("DELETE", ExpectedResult = true)]
    [TestCase("DELETE+UP", ExpectedResult = false)]
    [TestCase("RETURN", ExpectedResult = true)]
    [TestCase("RETURN+UP", ExpectedResult = false)]
    // Both are on the numpad's 5, but it isn't CENTER when it types one
    [TestCase("NUMPAD5", ExpectedResult = false)]
    [TestCase("CENTER", ExpectedResult = true)]
    [TestCase("CENTER+REP", ExpectedResult = true)]
    [TestCase("CENTER+UP", ExpectedResult = true)]
    public bool KeyTypesInInput(string macroName) {
        return ParsedKeybind.Parse(macroName).TypesInInput;
    }
}
