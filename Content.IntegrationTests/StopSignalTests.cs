using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NUnit.Framework;
using OpenDreamRuntime;
using OpenDreamShared.Replays;
using Robust.Shared.Replays;

namespace Content.IntegrationTests;

/// <summary>
/// Stops a server process with SIGTERM, as a supervisor does, see <see cref="StopSignal"/>
/// </summary>
[TestFixture, Platform(Include = "Linux")]
public sealed class StopSignalTests {
    private string _directory = default!;

    [SetUp]
    public void MakeDirectory() {
        _directory = Directory.CreateTempSubdirectory("opendream-stop-").FullName;
    }

    [TearDown]
    public void RemoveDirectory() {
        Directory.Delete(_directory, true);
    }

    [Test]
    public void SigTermFinishesTheReplay() {
        var dme = Path.Combine(_directory, "stop.dme");
        File.Copy(Path.Combine(SetupCompileDm.TestFilesDirectory, "icons.dmi"), Path.Combine(_directory, "icons.dmi"));
        File.WriteAllText(dme, """
            /world
            	name = "Stop test"
            	maxx = 3
            	maxy = 3
            	maxz = 1
            /turf
            	icon = 'icons.dmi'
            """);

        DMCompiler.DMCompiler compiler = new();
        Assert.That(compiler.Compile(new() { Files = [dme], StoreMessages = true }), string.Join("\n", compiler.CompilerMessages));

        using var recording = new ManualResetEventSlim();
        var output = new StringBuilder();
        using var server = StartServer(Path.ChangeExtension(dme, "json"), line => {
            lock (output)
                output.AppendLine(line);
            if (line.Contains("Started recording replay"))
                recording.Set();
        });

        string Output() {
            lock (output)
                return output.ToString();
        }

        try {
            Assert.That(recording.Wait(TimeSpan.FromMinutes(1)), () => $"The server didn't start recording:\n{Output()}");
            Thread.Sleep(1000); // Record a few ticks

            using (var kill = Process.Start("kill", ["-TERM", server.Id.ToString()]))
                kill.WaitForExit();

            Assert.That(server.WaitForExit(TimeSpan.FromMinutes(1)), () => $"The server didn't stop:\n{Output()}");
            server.WaitForExit(); // For the rest of the output
            Assert.That(server.ExitCode, Is.Zero, Output);
        } finally {
            if (!server.HasExited)
                server.Kill();
        }

        var replay = Directory.GetFiles(Path.Combine(_directory, "data", "replays")).Single();
        using var zip = ZipFile.OpenRead(replay); // Throws if the server didn't close it

        Assert.That(zip.Entries.Select(entry => entry.FullName), Is.SupersetOf(new[] {
            (ReplayConstants.ReplayZipFolder / ReplayConstants.FileMetaFinal).ToString(),
            (ReplayConstants.ReplayZipFolder / OpenDreamReplay.ResourceIndexFile).ToString(),
            (ReplayConstants.ReplayZipFolder / OpenDreamReplay.ResourcePackFile(0)).ToString()
        }), Output);
    }

    private Process StartServer(string json, Action<string> onOutput) {
        var start = new ProcessStartInfo(Path.Combine(SetupCompileDm.BaseDirectory, "..", "Content.Server", "OpenDreamServer")) {
            RedirectStandardOutput = true,
            ArgumentList = { "--data-dir", Path.Combine(_directory, "data") }
        };

        var cvars = new Dictionary<string, string> {
            ["opendream.json_path"] = json,
            ["opendream.replay_record_rounds"] = "true",
            ["opendream.topic_port"] = "0", // Any free one
            ["net.port"] = FreePort().ToString(),
            ["status.enabled"] = "false",
            ["log.enabled"] = "false"
        };
        foreach (var (name, value) in cvars) {
            start.ArgumentList.Add("--cvar");
            start.ArgumentList.Add($"{name}={value}");
        }

        var server = new Process { StartInfo = start };
        server.OutputDataReceived += (_, args) => {
            if (args.Data != null)
                onOutput(args.Data);
        };
        server.Start();
        server.BeginOutputReadLine();
        return server;
    }

    private static int FreePort() {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
