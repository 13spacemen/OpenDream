using System;
using System.IO;
using NUnit.Framework;
using OpenDreamRuntime;
using OpenDreamRuntime.Objects;
using OpenDreamRuntime.Objects.Types;

namespace Content.Tests;

public sealed partial class DMTests {
    /// <summary>
    /// A client holds one reference to its eye and one to its statobj, whether DM code or a change of mob sets them,
    /// and a mob the player leaves lives at least until its Logout().
    /// DM tests have no client, so this logs one in and hands it to the procs in client_eye_statobj_held_once.dm.
    /// </summary>
    [TestCase("ClientEyeTest")]
    [TestCase("ClientStatObjTest")]
    public void ClientRefcount(string procName) {
        string initialDirectory = Directory.GetCurrentDirectory();
        string? compiledFile = Compile(new DMCompiler.DMCompiler(), Path.Join(initialDirectory, TestsDirectory, "Refcount", "client_eye_statobj_held_once.dm"));
        DreamObjectClient? client = null;

        try {
            Assert.That(compiledFile is not null && _dreamMan.LoadJson(compiledFile), "Failed to load the world");
            _dreamMan.LastDMException = null;
            _dreamMan.StartWorld();

            // What DreamConnection.HandleConnection() does, without a session.
            // /client/New() makes a new mob the client's mob, eye and statobj.
            var connection = new DreamConnection("RefcountTester");
            client = new DreamObjectClient(_objectTree.Client.ObjectDefinition, connection, null, null);
            client.InitSpawn(new());

            var firstMob = connection.Mob;
            Assert.That(firstMob, Is.Not.Null, "/client/New() gave the client no mob");
            Assert.That(connection.Eye, Is.SameAs(firstMob));
            Assert.That(connection.StatObj.TryGetValueAsDreamObject(out var statObj) && statObj == firstMob, "The first mob is not the statobj");
            var loginRefCount = firstMob!.RefCount;

            (bool successfulRun, DreamValue? returned, Exception? exception) = RunTest(procName, new DreamValue(client));
            Assert.Multiple(() => {
                Assert.That(loginRefCount, Is.EqualTo(3), "The client's mob, eye and statobj should hold one reference each to the first mob");
                Assert.That(successfulRun, $"A DM runtime exception was thrown: \"{exception}\"");
                Assert.That(returned?.IsTruthy(), Is.True, $"{procName}() did not return TRUE");
            });
        } finally {
            client?.Delete();
            GC.Collect();
            _dreamMan.Update();
            Cleanup(compiledFile);
            Directory.SetCurrentDirectory(initialDirectory);
        }
    }
}
