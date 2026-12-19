using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The INPUT control that commands are typed in, at the bottom of vgstation13's window
/// </summary>
[TestFixture]
public sealed class CommandBarTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private const string Skin = """
                                macro "letters"
                                	elem
                                		name = "B"
                                		command = "x"
                                	elem
                                		name = "SPACE"
                                		command = "x"
                                macro "others"
                                	elem
                                		name = "SPACE"
                                		command = "x"
                                	elem
                                		name = "DELETE"
                                		command = "x"
                                	elem
                                		name = "SHIFT"
                                		command = "x"
                                	elem
                                		name = ";"
                                		command = "x"
                                	elem
                                		name = "WEST"
                                		command = "x"
                                	elem
                                		name = "CTRL+A"
                                		command = "x"
                                window "main"
                                	elem "main"
                                		type = MAIN
                                		size = 640x480
                                	elem "input"
                                		type = INPUT
                                		size = 640x20
                                """;

    private InterfaceDescriptor _skin = default!;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void ParseSkin() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();

        var parser = new DMFParser(new DMFLexer(Skin), IoCManager.Resolve<ISerializationManager>());
        _skin = parser.Interface();
        Assert.That(parser.Errors, Is.Empty);
    }

    private InputLineEdit CreateInput() {
        var window = new ControlWindow(_skin.WindowDescriptors.Single());
        window.CreateChildControls();
        return (InputLineEdit)window.ChildControls.Single().UIElement;
    }

    private InterfaceMacroSet CreateMacroSet(string name) {
        return new InterfaceMacroSet(_skin.MacroSetDescriptors.Single(set => set.Id.Value == name),
            IoCManager.Resolve<IEntitySystemManager>(), IoCManager.Resolve<IInputManager>(), IoCManager.Resolve<IUserInterfaceManager>());
    }

    [Test]
    public void LettersInMacroSetKeepTypingFromInput() {
        Assert.That(CreateMacroSet("letters").LeavesTypingToInput, Is.False);
        Assert.That(CreateMacroSet("others").LeavesTypingToInput, Is.True);
    }

    /// <summary>
    /// Until the player types, the macros run as they do with the map focused
    /// </summary>
    [Test]
    public void MacrosRunWhileWaitingForTyping() {
        var input = CreateInput();
        var macros = CreateMacroSet("others").Macros.Values;

        input.WaitForTyping();
        Assert.That(macros.Where(macro => macro.WorksIn(input)).Select(macro => ((MacroDescriptor)macro.ElementDescriptor).Name.Value),
            Is.EqualTo(new[] { "SPACE", "DELETE", "SHIFT", "WEST", "CTRL+A" }));

        input.StartTyping();
        Assert.That(macros.Where(macro => macro.WorksIn(input)).Select(macro => ((MacroDescriptor)macro.ElementDescriptor).Name.Value),
            Is.EqualTo(new[] { "WEST", "CTRL+A" }));
    }

    /// <summary>
    /// Vanishing without a word made it look as if the command was run
    /// </summary>
    [Test]
    public void InvalidCommandStays() {
        var interfaceManager = (DummyDreamInterfaceManager)IoCManager.Resolve<IDreamInterfaceManager>();
        var input = CreateInput();

        input.Text = "say hello";
        interfaceManager.UnderstandsCommands = false;
        input.ForceSubmitText();
        Assert.That(input.Text, Is.EqualTo("say hello"));

        input.Text = "say \"hello";
        interfaceManager.UnderstandsCommands = true;
        input.ForceSubmitText();
        Assert.That(input.Text, Is.Empty);
    }
}
