using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Prompts;
using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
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
}
