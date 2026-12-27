using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using Tappy.Core.Models;
using Tappy.App.Runtime;
using Tappy.App.Services;
using System.Windows;

namespace Tappy.App.Tests;

public sealed class RemotePhaseTests
{
    [Fact]
    public void VirtualHoldsFreezeBindingsAndGateAcrossDevices()
    {
        var playback = new OfflinePlayback();
        var binding = new ControlBindingDefinition { ReleaseAction = KeyboardActionDefinition.Tap("F21") };
        playback.Toggle("B", binding, "A");
        Assert.False(playback.Down("B"));
        playback.Toggle("A", binding);
        playback.Toggle("B", binding, "A");
        binding.ReleaseAction = KeyboardActionDefinition.Tap("F22");
        playback.Advance(250);
        playback.Toggle("B", binding);
        Assert.Contains("250 ms • B Tap F21", playback.Timeline());
        Assert.True(playback.Down("A"));
    }

    [Fact]
    public void VirtualLayoutsAreIndependent()
    {
        var fire = MidiControllerModelCatalog.OfflineLayout(true);
        fire.Rows.Clear();
        Assert.NotEmpty(MidiControllerModelCatalog.OfflineLayout(true).Rows);
        Assert.NotEmpty(MidiControllerModelCatalog.OfflineLayout(false).Rows);
        Assert.NotEmpty(DeviceAwareControllerRuntime.CreateLogitechG13Layout().Rows);
        Assert.NotEmpty(TargusKeypadLayout.Create().Rows);
    }

    [Fact]
    public void MapRedactsAndEncodes()
    {
        var bank = InputLayerDefinition.Create(0);
        bank.Id = "<sample>";
        bank.Bindings.Add(new()
        {
            ControlId = new("test:x"),
            PressSequence = ControllerActionSequenceDefinition.Once("hidden", new ControllerActionStepDefinition
            {
                Type = ControllerActionStepType.PowerShellCommand,
                Value = "private"
            })
        });
        var html = MainWindow.PrintableMap(bank, null);
        Assert.Contains("&lt;sample&gt;", html);
        Assert.Contains("PowerShellCommand", html);
        Assert.DoesNotContain("private", html);
        var grid = ControllerLayoutDefinition.CreateGrid(bank.Bindings.Select(b => b.ControlId));
        var tile = grid.Rows.First().Controls.First();
        tile.X = 25;
        tile.Y = 45;
        var spatial = MainWindow.PrintableMap(bank, grid);
        Assert.Contains("x='25' y='45'", spatial);
        Assert.DoesNotContain("private", spatial);
    }

    [Fact]
    public void PresetsRejectAmbiguousOrDifferentControllers()
    {
        var destination = new MainWindow.Destination("midi", "a", "bank", "desk");
        var endpoint = new ControllerBankEndpoint("s", "a", "midi", 1, "pad", "bank", [new("bank", "Bank")]);
        Assert.True(MainWindow.Matches(destination, endpoint));
        Assert.False(MainWindow.Matches(destination, endpoint with { RequiresSessionBinding = true }));
        Assert.False(MainWindow.Matches(destination, endpoint with { PersistentId = "b" }));
    }

    [Fact]
    public void PickupWaitsUntilCrossing()
    {
        Assert.Equal("Waiting for 64\nWaiting for 64\nCC 67\nCC 40", TriggerSimulator.Preview("pickup 64,20,60,67,40"));
        Assert.Equal("Waiting for 64\nCC 64", TriggerSimulator.Preview("pickup 64,110,64"));
        Assert.Throws<ArgumentException>(() => TriggerSimulator.Preview("pickup 64,128"));
    }

    [Fact]
    public void OfflineBankStepsHideTextAcrossRoundTrip()
    {
        var bank = InputLayerDefinition.Create(0);
        bank.Bindings.Add(new()
        {
            ControlId = new("test:a"),
            PressAction = KeyboardActionDefinition.Tap("F24"),
            ReleaseSequence = ControllerActionSequenceDefinition.Once("Hidden", new ControllerActionStepDefinition
            {
                Type = ControllerActionStepType.Text,
                Value = "private"
            })
        });
        var copy = Tappy.Core.Profiles.PortableBank.Read(Tappy.Core.Profiles.PortableBank.Export(bank));
        var lines = MainWindow.DescribeSteps(copy.Bindings.Single());
        Assert.Contains("F24", lines[0]);
        Assert.DoesNotContain("private", lines[1]);
        Assert.Contains("Release", lines[1]);
    }

    [Fact]
    public void PreviewIsSinglePass()
    {
        Assert.Equal("A{control}B", KeyboardAssignmentWindow.Expand("{control}{v}{layer}", "v={control}", "A", "B"));
        Assert.Throws<ArgumentException>(() => KeyboardAssignmentWindow.Expand("", "control=x", "", ""));
    }

    [Fact]
    public Task IndependentSides() => WpfTestHost.RunAsync(() =>
    {
        var editor = new KeyboardAssignmentWindow("A", null, () => []);
        editor.TimingBox.SelectedIndex = 2;
        editor.SwapSide_Click(editor, new RoutedEventArgs());
        Assert.Equal(3, editor.TimingBox.SelectedIndex);
        editor.SwapSide_Click(editor, new RoutedEventArgs());
        Assert.Equal(2, editor.TimingBox.SelectedIndex);
        editor.Close();
    });

    [Fact]
    public void DiscoveryRequiresOptIn()
    {
        var scene = new ApplicationScene();
        Assert.Null(scene.Resolve("a", () => throw new Exception()));
        scene.Current = new("a", "Editor", "other");
        Assert.Null(scene.Resolve("b", () => throw new Exception()));
        Assert.Null(scene.Resolve("a", () => null));
        Assert.Equal("other", scene.Resolve("a", () => "editor"));
    }

    [Fact]
    public void AllApplicationCommandsUsePortableKeys()
    {
        var commands = ApplicationCommands.Create();
        Assert.Equal(557, commands.Length);
        Assert.All(commands, command => Assert.All(command.Keys, key => Assert.True(Tappy.Core.Output.KeyboardOutputCapabilities.IsSupported(key), key)));
    }

    [Fact]
    public void SimulationRejectsOtherActions()
    {
        Assert.Throws<ArgumentException>(() => StudioData.Preview(new() { Type = ControllerActionStepType.LaunchProgram }));
        Assert.Contains("2F", StudioData.Preview(new() { Type = ControllerActionStepType.Osc, Value = "/a", Target = "localhost", Amount = 9000 }));
        Assert.Contains("port", StudioData.Preview(new() { Type = ControllerActionStepType.Midi, Value = "cc:1:10:100", Target = "port" }));
    }

    [Fact]
    public void ScaleSupportsInversionAndClamps()
    {
        Assert.Equal(127, StudioData.Scale(-1, 100, 0));
        Assert.Equal(64, StudioData.Scale(50, 0, 100));
        Assert.Throws<ArgumentException>(() => StudioData.Scale(0, 1, 1));
    }

    [Fact]
    public void LearnerChecksReportAndHighBits()
    {
        Assert.Equal("a:report-1:bit-39", Assert.Single(HardwareLab.Learn("a", [1, 0, 0, 0, 0, 0], [1, 0, 0, 0, 0, 128])));
        Assert.Throws<ArgumentException>(() => HardwareLab.Learn("a", [1, 0], [2, 1]));
    }

    [Fact]
    public void SignedPackRequiresTrustedPublisher()
    {
        using var rsa = RSA.Create(2048);
        using var stream = new MemoryStream();
        var data = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new HardwareLab.Pack(1, "Demo", ["A"]));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            using (var entry = zip.CreateEntry("controller.json").Open()) entry.Write(data);
            using (var entry = zip.CreateEntry("signature.bin").Open()) entry.Write(rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        }
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => HardwareLab.Verify(stream, []));
        stream.Position = 0;
        Assert.Equal("Demo", HardwareLab.Verify(stream, [rsa.ExportSubjectPublicKeyInfoPem()]).Model);
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            using var entry = zip.GetEntry("controller.json")!.Open();
            entry.WriteByte(0);
        }
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => HardwareLab.Verify(stream, [rsa.ExportSubjectPublicKeyInfoPem()]));
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true)) zip.CreateEntry("other.txt");
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => HardwareLab.Verify(stream, [rsa.ExportSubjectPublicKeyInfoPem()]));
    }

    [Fact]
    public void SearchHelpFiltersTopics()
    {
        Assert.Contains("Pause/Break", StudioData.Help("STOP"));
        Assert.DoesNotContain("MIDI", StudioData.Help("STOP"));
    }

    [Fact]
    public void TemplatesAndDuplicateReview()
    {
        var json = BankHistory.Template("Apps / Microsoft Word", ["test:a", "test:b"]);
        var layer = Tappy.Core.Profiles.PortableBank.Read(json);
        Assert.Equal(2, layer.Bindings.Count);
        Assert.Contains("No duplicate", BankHistory.Duplicates(json));
        layer.Bindings[1].PressAction = layer.Bindings[0].PressAction;
        Assert.Contains("test:a", BankHistory.Duplicates(Tappy.Core.Profiles.PortableBank.Export(layer)));
    }

    [Fact]
    public void NewEditDiscardsRedo()
    {
        var history = new BankHistory();
        var a = new BankPreview(new("s", "p", "k", 1, "name", "bank", []), "bank", "a", "b", 1, "change", "");
        history.Commit(a, 0);
        history.Commit(a with { Before = "b", After = "c" }, 0);
        var undo = history.Preview("bank", true);
        Assert.Equal("b", undo.After);
        history.Commit(undo, -1);
        Assert.Equal("a", history.Preview("bank", true).After);
        Assert.Equal("c", history.Preview("bank", false).After);
        history.Commit(a, 0);
        Assert.Throws<InvalidOperationException>(() => history.Preview("bank", false));
    }

    [Fact]
    public void SceneRulesReplaceAndResetBySession()
    {
        var scene = new ApplicationScene();
        scene.Add(new("a", "one", "bank1"));
        scene.Add(new("a", "two", "bank2"));
        scene.Add(new("a", "ONE", "bank3"));
        Assert.Equal(2, scene.Active.Count);
        Assert.Equal("bank2", scene.Resolve("a", () => "two"));
        Assert.Equal("bank3", scene.Resolve("a", () => "one"));
        scene.Add(new("b", "other", "bank1"));
        Assert.Null(scene.Resolve("a", () => throw new Exception()));
    }

    [Fact]
    public async Task IdentityBoundReportsSuppressRepeatsAndCleanUp()
    {
        await using var provider = new SimulatedHidProvider("pad", [1, 0]);
        var events = new List<Tappy.Core.Input.ControlSignal>();
        provider.SignalReceived += events.Add;
        await provider.StartAsync();
        Assert.Throws<InvalidOperationException>(() => provider.Receive("other", [1, 1]));
        provider.Receive("pad", [1, 3]);
        provider.Receive("pad", [1, 3]);
        provider.Receive("pad", [1, 2]);
        await provider.StopAsync();
        Assert.Equal(4, events.Count);
        Assert.True(events[^1].IsCleanup);
        Assert.False(events[^2].IsCleanup);
        Assert.Empty(provider.ConnectedControllers);
    }

    [Fact]
    public Task EditorLifetimeRegression() => WpfTestHost.RunAsync(() =>
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var count = int.TryParse(Environment.GetEnvironmentVariable("TAPPY_EDITOR_CYCLES"), out var requested)
            ? Math.Clamp(requested, 4, 500) : 4;
        var baseline = process.HandleCount;
        for (var i = 0; i < count; i++)
        {
            var editor = new KeyboardAssignmentWindow("fixture", null, () => []);
            editor.SwapSide_Click(editor, new RoutedEventArgs());
            editor.Close();
            if (i == 0) { process.Refresh(); baseline = process.HandleCount; }
        }
        process.Refresh();
        Assert.True(process.HandleCount - baseline < 128, "Unexpected handle growth while constructing and closing hidden editors.");
    });

    [Fact]
    public void ClockStopsResumesAndResets()
    {
        var clock = new TriggerSimulator();
        Assert.Equal("Start", clock.Transport(0xfa));
        for (var i = 0; i < 23; i++) clock.Transport(0xf8);
        clock.Transport(0xfc);
        Assert.Contains("stopped", clock.Transport(0xf8));
        clock.Transport(0xfb);
        Assert.Equal("Quarter 1", clock.Transport(0xf8));
        clock.Transport(0xfa);
        Assert.Equal("Tick 1", clock.Transport(0xf8));
    }

    [Fact]
    public void SyntheticAxisHasHysteresisAndSysExChecksFraming()
    {
        var lines = TriggerSimulator.Preview("axis -100,100,90,40,0,-95,100\nF0 00 01 02 03 F7").Split('\n');
        Assert.Contains("press positive", lines[0]);
        Assert.Contains("steady", lines[1]);
        Assert.Contains("release", lines[2]);
        Assert.Contains("press negative", lines[3]);
        Assert.Contains("release then press positive", lines[4]);
        Assert.Contains("000102", lines[5]);
        Assert.Throws<ArgumentException>(() => TriggerSimulator.Preview("F0 00 01 F7"));
        Assert.Throws<ArgumentException>(() => TriggerSimulator.Preview("F0 7D FF F7"));
    }

    [Fact]
    public void ShortcutOwnershipAndRollbackUseTemporaryFoldersOnly()
    {
        var fixture = Directory.CreateTempSubdirectory("tappy-signin-");
        try
        {
            var executable = Path.Combine(fixture.FullName, "Tappy.exe");
            File.WriteAllText(executable, "fixture");
            var link = Path.Combine(fixture.FullName, "Tappy.lnk");
            var shortcut = new SignInShortcut(fixture.FullName, fixture.FullName, executable);
            Assert.False(shortcut.Enabled());
            Assert.Throws<IOException>(() => shortcut.Set(true, (_, _) => throw new IOException("interrupted")));
            Assert.False(File.Exists(link));
            shortcut.Set(true, File.WriteAllText);
            Assert.True(shortcut.Enabled());
            shortcut.Set(false);
            Assert.False(File.Exists(link));
            File.WriteAllText(link, "user shortcut");
            Assert.Throws<InvalidOperationException>(() => shortcut.Set(true, File.WriteAllText));
            Assert.Equal("user shortcut", File.ReadAllText(link));
            File.Delete(link);
            shortcut.Set(true, File.WriteAllText);
            File.WriteAllText(link, "custom edits");
            Assert.Throws<InvalidOperationException>(() => shortcut.Set(false));
            Assert.Equal("custom edits", File.ReadAllText(link));
        }
        finally { fixture.Delete(true); }
    }

}
