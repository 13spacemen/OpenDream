using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using NUnit.Framework;
using OpenDreamClient.Input.ContextMenu;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Prompts;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The sizes and positions of what's in the prompts and menus, as measured in BYOND 516.1689's windows
/// </summary>
[TestFixture]
public sealed class ByondPromptTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    /// <summary>With lines as high as in BYOND's font. The widths of its texts are made with letters 1 pixel wide.</summary>
    private sealed class ThinFont : Font {
        public override int GetAscent(float scale) => 11;
        public override int GetHeight(float scale) => 13;
        public override int GetDescent(float scale) => 2;
        public override int GetLineHeight(float scale) => 13;
        public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color, bool fallback = true) => 1;
        public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, TextOutline outline, bool fallback = true) => 1;
        public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) => new CharMetrics(0, 11, 1, 1, 13);
    }

    [OneTimeSetUp]
    public void InitializeUserInterface() {
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("InitializeTesting")!.Invoke(uiManager, null);
    }

    private static T LayOut<T>(T prompt) where T : PromptWindow {
        prompt.Stylesheet = new Stylesheet([
            StylesheetHelpers.Element().Prop("font", new ThinFont()),
            StylesheetHelpers.Element<ContainerButton>().Prop(ContainerButton.StylePropertyStyleBox, new StyleBoxEmpty())
        ]);
        prompt.Measure(Vector2Helpers.Infinity);
        prompt.SetSize = prompt.DesiredSize;
        prompt.HorizontalAlignment = Control.HAlignment.Left;
        prompt.VerticalAlignment = Control.VAlignment.Top;

        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        foreach (var previous in uiManager.RootControl.Children.OfType<PromptWindow>().ToArray())
            previous.Orphan();
        uiManager.RootControl.AddChild(prompt);
        for (var i = 0; i < 2; i++) // What's shown can depend on the first layout
            uiManager.GetType().GetMethod("FrameUpdate")!.Invoke(uiManager, [new FrameEventArgs(0.01f)]);
        return prompt;
    }

    private static IEnumerable<Control> Descendants(Control control) =>
        control.Children.SelectMany(child => Descendants(child).Prepend(child));

    private static UIBox2 GetBox(PromptWindow prompt, Control control) => control.GlobalRect.Translated(-prompt.GlobalPosition);

    private static float[] GetButtonsLeft(PromptWindow prompt) =>
        Descendants(prompt).OfType<Button>().Select(button => GetBox(prompt, button).Left).ToArray();

    [TestCase(1, "OK", null, null, 113, 66, 25f)]
    [TestCase(158, "Yes", "No", "Cancel", 271, 66, 12f, 100f, 187f)]
    [TestCase(10, "Yes", "No", null, 192, 66, 16f, 108f)]
    public void AlertIsAsLargeAsByonds(int textWidth, string first, string? second, string? third, int width, int height, params float[] buttons) {
        var prompt = LayOut(new AlertWindow("Title", new string('i', textWidth), first, second, third, (_, _) => { }));
        var button = Descendants(prompt).OfType<Button>().First();

        Assert.Multiple(() => {
            Assert.That(GetButtonsLeft(prompt), Is.EqualTo(buttons));
            Assert.That(GetBox(prompt, button).Top, Is.EqualTo(33));
            Assert.That(button.Size, Is.EqualTo(new Vector2(75, 23)));
            Assert.That(prompt.Width, Is.EqualTo(width));
            Assert.That(prompt.Height, Is.EqualTo(height));
        });
    }

    [Test]
    public void TextPromptIsAsLargeAsByonds([Values] bool canCancel, [Values(1, 3)] int lines) {
        var message = string.Join('\n', Enumerable.Repeat("Message", lines));
        var prompt = LayOut(new TextPrompt("Title", message, "Bob", canCancel, (_, _) => { }));
        var added = (lines - 1) * 13;

        Assert.Multiple(() => {
            Assert.That(prompt.Size, Is.EqualTo(new Vector2(302, 103 + added)));
            Assert.That(GetBox(prompt, Descendants(prompt).OfType<LineEdit>().Single()), Is.EqualTo(UIBox2.FromDimensions(11, 34 + added, 281, 23)));
            Assert.That(GetButtonsLeft(prompt), Is.EqualTo(canCancel ? new[] { 56f, 187f } : [121f]));
        });
    }

    [Test]
    public void NumberPromptIsAsLargeAsByonds() {
        var prompt = LayOut(new NumberPrompt("Title", "Message", "5", false, (_, _) => { }));

        Assert.Multiple(() => {
            Assert.That(prompt.Size, Is.EqualTo(new Vector2(302, 103)));
            Assert.That(GetBox(prompt, Descendants(prompt).OfType<LineEdit>().Single()), Is.EqualTo(UIBox2.FromDimensions(11, 34, 59, 23)));
            Assert.That(GetBox(prompt, Descendants(prompt).OfType<Label>().Single(label => label.Text == "as number")).TopLeft, Is.EqualTo(new Vector2(80, 37)));
        });
    }

    [Test]
    public void MessagePromptIsAsLargeAsByonds() {
        var prompt = LayOut(new MessagePrompt("Title", "Message", "Text", false, (_, _) => { }));

        Assert.Multiple(() => {
            Assert.That(prompt.Size, Is.EqualTo(new Vector2(402, 316)));
            Assert.That(GetButtonsLeft(prompt), Is.EqualTo(new[] { 171f }));
            Assert.That(Descendants(prompt).OfType<TextEdit>().Single().Children.OfType<VScrollBar>().Single().Visible, Is.False);
        });
    }

    /// <summary>However many entries it has, and however long they are</summary>
    [Test]
    public void ListPromptKeepsItsSize([Values(1, 5, 100)] int count, [Values(5, 500)] int length) {
        var entries = Enumerable.Repeat(new string('i', length), count).ToArray();
        var size = LayOut(new ListPrompt("Title", "Message", "", true, entries, (_, _) => { })).Size;

        Assert.That(size, Is.EqualTo(LayOut(new ListPrompt("Title", "Message", "", true, ["Zero"], (_, _) => { })).Size));
        Assert.That(size.X, Is.EqualTo(302));
    }

    [TestCase("turf", 21)]
    [TestCase("ID card", 46)]
    [TestCase("radio", 33)]
    [TestCase("p", 8)]
    public void MenuNamesAreMeasuredInSystemFont(string name, int width) {
        Assert.That(ContextMenuItem.MeasureName(name), Is.EqualTo(width));
    }
}
