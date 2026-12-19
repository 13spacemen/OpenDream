using System;
using System.IO;
using NUnit.Framework;
using OpenDreamRuntime;
using OpenDreamRuntime.Objects.Types;
using OpenDreamShared.Network.Messages;

namespace Content.Tests;

public sealed partial class DMTests {
    /// <summary>
    /// client.Topic()'s href_list is params2list(href). The values were decoded twice and cut at an encoded ';' or '&amp;',
    /// so vgstation13's canvases could only be painted on once.
    /// </summary>
    [Test]
    public void TopicHrefList() {
        string initialDirectory = Directory.GetCurrentDirectory();
        string? compiledFile = Compile(new DMCompiler.DMCompiler(), Path.Join(initialDirectory, TestsDirectory, "Builtins", "client_topic_href_list.dm"));
        DreamObjectClient? client = null;

        try {
            Assert.That(compiledFile is not null && _dreamMan.LoadJson(compiledFile), "Failed to load the world");
            _dreamMan.LastDMException = null;
            _dreamMan.StartWorld();

            // What DreamConnection.HandleConnection() does, without a session
            var connection = new DreamConnection("TopicTester");
            client = new DreamObjectClient(_objectTree.Client.ObjectDefinition, connection, null, null);
            client.InitSpawn(new());
            typeof(DreamConnection).GetProperty(nameof(DreamConnection.Client))!.SetValue(connection, client);

            // TEST_HREF, as the client's browser sends it
            connection.HandleMsgTopic(new MsgTopic { Query = "?part=a%3D%2523%252C%3Bb%3D%26;text=50%25+%2B" });

            (bool successfulRun, DreamValue? returned, Exception? exception) = RunTest("CheckTopic");
            Assert.That(successfulRun, $"A DM runtime exception was thrown: \"{exception}\"");
            Assert.That(returned?.IsTruthy(), Is.True, "CheckTopic() did not return TRUE");
        } finally {
            client?.Delete();
            GC.Collect();
            _dreamMan.Update();
            Cleanup(compiledFile);
            Directory.SetCurrentDirectory(initialDirectory);
        }
    }
}
