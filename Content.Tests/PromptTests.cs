using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Prompts;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The windows input() opens. What they do was measured with BYOND 516.1689.
/// </summary>
[TestFixture]
public sealed class PromptTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private readonly List<(DreamValueType Type, object? Value)> _answers = new();

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    /// <summary>Gives the controls a font. ItemList needs one for its items.</summary>
    [OneTimeSetUp]
    public void InitializeUserInterface() {
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("InitializeTesting")!.Invoke(uiManager, null);
    }

    [SetUp]
    public void ClearAnswers() {
        _answers.Clear();
    }

    /// <summary>The default number is 100</summary>
    private LineEdit CreateNumberPrompt() =>
        GetLineEdit(new NumberPrompt("Title", "Message", "100", false, (type, value) => _answers.Add((type, value))));

    private static LineEdit GetLineEdit(PromptWindow prompt) => Descendants(prompt).OfType<LineEdit>().Single();

    private static IEnumerable<Control> Descendants(Control control) =>
        control.Children.SelectMany(child => Descendants(child).Prepend(child));

    private static void Type(LineEdit lineEdit, string text) {
        foreach (var character in text) {
            lineEdit.InsertAtCursor(character.ToString());
        }
    }

    [TestCase("50", 50f)]
    [TestCase("-1", -1f)]
    [TestCase(".5", 0.5f)]
    [TestCase("-.5", -0.5f)]
    [TestCase("1.5.2", 1.52f)]
    [TestCase("5a", 5f)]
    [TestCase("abc", 100f)]
    public void TypingReplacesTheDefaultNumber(string typed, float expected) {
        var lineEdit = CreateNumberPrompt();

        Type(lineEdit, typed);
        lineEdit.ForceSubmitText();

        Assert.That(_answers, Is.EqualTo(new[] { (DreamValueType.Num, (object)expected) }));
    }

    [TestCase("")]
    [TestCase("-")]
    [TestCase(".")]
    public void NumberPromptWaitsForNumber(string text) {
        var lineEdit = CreateNumberPrompt();

        lineEdit.Text = text;
        Assert.That(lineEdit.Text, Is.EqualTo(text));
        lineEdit.ForceSubmitText();
        Assert.That(_answers, Is.Empty);

        lineEdit.Text = "7";
        lineEdit.ForceSubmitText();
        Assert.That(_answers, Is.EqualTo(new[] { (DreamValueType.Num, (object)7f) }));
    }

    [Test]
    public void TypingReplacesTheDefaultText() {
        var lineEdit = GetLineEdit(new TextPrompt("Title", "Message", "hello", false, (type, value) => _answers.Add((type, value))));

        Type(lineEdit, "bye");
        lineEdit.ForceSubmitText();

        Assert.That(_answers, Is.EqualTo(new[] { (DreamValueType.Text, (object)"bye") }));
    }

    /// <summary>
    /// The window is as high as what's in it needs, so a message of several lines left no room for a list without a height
    /// of its own. With vgstation13's bank security setting only the explanation showed, and nothing could be chosen.
    /// </summary>
    [Test]
    public void ListAndMultiLineTextKeepRoomForThemselves() {
        Control[] controls = [
            Descendants(new ListPrompt("Title", "Message", "", true, ["Zero", "One", "Two"], null)).OfType<ItemList>().Single(),
            Descendants(new MessagePrompt("Title", "Message", "", true, null)).OfType<TextEdit>().Single()
        ];

        foreach (var control in controls) {
            // They ask for no height at all themselves
            Assert.That(control.MinHeight, Is.GreaterThanOrEqualTo(72), control.GetType().Name);
        }
    }

    /// <summary>
    /// The color prompt had white text on the window's light background, and a box darker than the color in it
    /// </summary>
    [Test]
    public void ColorPromptIsReadableAndShowsItsColor() {
        ClientResources.Mount();

        // What draws the sliders
        IoCManager.Resolve<ISerializationManager>().Initialize();
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        prototypes.Initialize();
        prototypes.LoadString("""
                              - type: shader
                                id: ColorPicker
                                kind: canvas
                              """);
        prototypes.ResolveResults();

        DreamStylesheet.Make();
        var prompt = new ColorPrompt("Title", "Message", "#7a7173", true, null);
        prompt.ForceRunStyleUpdate();

        var sliders = Descendants(prompt).OfType<ColorSelectorSliders>().Single();
        foreach (var label in Descendants(sliders).OfType<Label>()) {
            Assert.That(label.TryGetStyleProperty(Label.StylePropertyFontColor, out Color color), Is.True, label.Text);
            Assert.That(color, Is.EqualTo(Color.Black), label.Text);
        }

        var preview = Descendants(prompt).OfType<PanelContainer>().Select(panel => panel.PanelOverride).OfType<StyleBoxFlat>().Single();
        Assert.That(preview.BackgroundColor, Is.EqualTo(Color.FromHex("#7a7173")));

        var hex = Descendants(prompt).OfType<LineEdit>().Last();
        hex.Text = "#00ff00";
        hex.ForceSubmitText();
        Assert.That(sliders.Color, Is.EqualTo(Color.FromHex("#00ff00")));
        Assert.That(preview.BackgroundColor, Is.EqualTo(Color.FromHex("#00ff00")));
    }
}
