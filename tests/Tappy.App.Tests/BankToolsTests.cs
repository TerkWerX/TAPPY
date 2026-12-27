using Tappy.App.Runtime;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Profiles;
using Tappy.Windows.Input;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class DeviceAwareControllerRuntimeTests
{
    private static async Task BankToolsRig(Func<DeviceAwareControllerRuntime, FakeMessageHost, AtomicProfileStore, Task> run)
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var store = new AtomicProfileStore(root);
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), store);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("private text")).Succeeded);
            await run(runtime, host, store);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public Task BankTools_CopyKeepsOtherBanksAndHistory() => BankToolsRig(async (runtime, _, store) =>
    {
        var endpoint = runtime.GetBankEndpoint()!;
        var file = runtime.ExportBank(endpoint, "layer-1");
        Assert.DoesNotContain(endpoint.PersistentId, file);
        var preview = runtime.PreviewBank(endpoint, "layer-2", file);
        Assert.DoesNotContain("private text", preview.Summary);
        Assert.Equal(1, preview.Changes);
        Assert.True((await runtime.ApplyBankAsync(preview)).Succeeded);
        var layers = (await store.LoadAsync("default")).Controllers[0].Layers;
        Assert.Single(layers[0].Bindings);
        Assert.Equal("private text", Assert.Single(layers[1].Bindings).Name);
        Assert.Empty(layers[2].Bindings);
        Assert.Single(await runtime.HistoryAsync());
        Assert.True(runtime.IsRehearsal);
        Assert.Equal(0, runtime.PreviewBank(endpoint, "layer-2", file).Changes);
    });

    [Fact]
    public Task BankTools_SameSizeDifferentIdsCannotOverwrite() => BankToolsRig(async (runtime, _, _) =>
    {
        var endpoint = runtime.GetBankEndpoint()!;
        var layer = PortableBank.Read(runtime.ExportBank(endpoint, "layer-1"));
        layer.Bindings[0].ControlId = new ControlId("other:one");
        var preview = runtime.PreviewBank(endpoint, "layer-1", PortableBank.Export(layer));
        Assert.Equal(0, preview.Changes);
        Assert.Contains("missing ID", preview.Summary);
        Assert.Contains("destination only", preview.Summary);
        Assert.False((await runtime.ApplyBankAsync(preview)).Succeeded);
    });

    [Fact]
    public Task BankTools_StaleDestinationAndHeldKeysBlockApply() => BankToolsRig(async (runtime, host, _) =>
    {
        var endpoint = runtime.GetBankEndpoint()!;
        var preview = runtime.PreviewBank(endpoint, "layer-2", runtime.ExportBank(endpoint, "layer-1"));
        host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Make));
        Assert.False((await runtime.ApplyBankAsync(preview)).Succeeded);
        host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Break));
        Assert.True(runtime.ChangeBank(endpoint, BankControlOperation.Next).Succeeded);
        Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
        Assert.False((await runtime.ApplyBankAsync(preview)).Succeeded);
    });

    [Fact]
    public void BankTools_RejectsFutureOrDuplicateData()
    {
        var layer = InputLayerDefinition.Create(0);
        var file = PortableBank.Export(layer);
        Assert.Throws<InvalidDataException>(() => PortableBank.Read(file.Replace("\"Version\": 1", "\"Version\": 2")));
        var item = new ControlBindingDefinition { ControlId = new ControlId("test:a") };
        layer.Bindings.AddRange([item, item]);
        Assert.Throws<InvalidDataException>(() => PortableBank.Read(PortableBank.Export(layer)));
    }

    [Fact]
    public Task BankTools_BackupRoundTripUsesUnsavedSnapshotAndDisarms() => BankToolsRig(async (runtime, _, store) =>
    {
        var path = Path.Combine(store.RootDirectory, "portable.tappy-slot.json");
        await runtime.ExportBackupAsync(path);
        var copy = await SlotBackup.ReadAsync(path);
        Assert.Equal(1, copy.AssignmentCount);
        Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
        runtime.IsRehearsal = false;
        Assert.True((await runtime.RestoreAsync(copy)).Succeeded);
        Assert.Null(runtime.ReservedDevice);
        Assert.True(runtime.IsRehearsal);
        var saved = await store.LoadAsync("default");
        Assert.Null(saved.RememberedReconnectPersistentId);
        Assert.Equal("private text", saved.Controllers[0].Layers[0].Bindings[0].Name);
        File.WriteAllText(path, "{}");
        await Assert.ThrowsAsync<InvalidDataException>(() => SlotBackup.ReadAsync(path));
    });

    [Fact]
    public async Task BankTools_DoctorPassesAllChecksWithoutOutput()
    {
        var result = await ReadinessSmokeRunner.DoctorAsync(AppContext.BaseDirectory);
        Assert.True(result.Ready);
        Assert.Equal(5, result.Checks.Count);
        Assert.Contains(result.Checks, c => c.Name == "joyride-rehearsal" && c.Passed);
        Assert.All(result.Checks, check => Assert.True(check.Passed));
        Assert.Equal(0, result.InjectedInputCount);
        Assert.DoesNotContain("Failed", ReadinessSmokeRunner.Guidance(result));
    }

    [Fact]
    public async Task BankTools_DoctorReportsMissingRegistryIndependently()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var result = await ReadinessSmokeRunner.DoctorAsync(root);
            Assert.False(result.Ready);
            Assert.False(result.Checks[0].Passed);
            Assert.True(result.Checks[1].Passed);
            Assert.True(result.Checks[2].Passed);
            Assert.Contains("ControllerPacks", ReadinessSmokeRunner.Guidance(result));
            Assert.Empty(Directory.GetFileSystemEntries(root));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public Task BankTools_BatchCopyAndClearPreserveUnselectedControls() => BankToolsRig(async (runtime, host, store) =>
    {
        var endpoint = runtime.GetBankEndpoint()!;
        var other = ControlId.FromRawInputKeyboard(0x50).Value;
        host.Emit(Packet(91, 0x50, 0x62, RawKeyboardFlags.Make));
        host.Emit(Packet(91, 0x50, 0x62, RawKeyboardFlags.Break));
        var plan = runtime.PreviewBatch(endpoint, "layer-1", "layer-2", FeatureKey, [other, FeatureKey, other], false);
        Assert.Equal(2, plan.Changes);
        Assert.DoesNotContain("private text", plan.Summary);
        Assert.True((await runtime.ApplyBankAsync(plan)).Succeeded);
        var before = (await store.LoadAsync("default")).Controllers[0].Layers[1];
        Assert.Equal(2, before.Bindings.Count);
        var clear = runtime.PreviewBatch(endpoint, "layer-1", "layer-2", null, [other], true);
        Assert.Equal(1, clear.Changes);
        Assert.True((await runtime.ApplyBankAsync(clear)).Succeeded);
        var after = (await store.LoadAsync("default")).Controllers[0].Layers;
        Assert.Equal(FeatureKey, Assert.Single(after[1].Bindings).ControlId.Value);
        Assert.Single(after[0].Bindings);
        Assert.Empty(after[2].Bindings);
        Assert.Equal(2, before.Bindings.Count);
    });

    [Fact]
    public Task BankTools_ContextChangesInvalidatePreview() => BankToolsRig(async (runtime, host, _) =>
    {
        var endpoint = runtime.GetBankEndpoint()!;
        var plan = runtime.PreviewBank(endpoint, "layer-2", runtime.ExportBank(endpoint, "layer-1"));
        host.Emit(Packet(91, 0x50, 0x62, RawKeyboardFlags.Make));
        host.Emit(Packet(91, 0x50, 0x62, RawKeyboardFlags.Break));
        Assert.False((await runtime.ApplyBankAsync(plan)).Succeeded);
        Assert.Empty(PortableBank.Read(runtime.ExportBank(endpoint, "layer-2")).Bindings);
    });

    [Fact]
    public Task BankTools_InvalidActionsDoNotEnterBank() => BankToolsRig((runtime, _, _) =>
    {
        var endpoint = runtime.GetBankEndpoint()!;
        var source = PortableBank.Read(runtime.ExportBank(endpoint, "layer-1"));
        var press = source.Bindings.Single().PressSequence;
        press.Mode = ControllerActionSequenceMode.RepeatWhileHeld;
        press.Steps = [new() { Type = ControllerActionStepType.LaunchProgram, Value = "private-path" }];
        var plan = runtime.PreviewBank(endpoint, "layer-2", PortableBank.Export(source));
        Assert.Equal(0, plan.Changes);
        Assert.Contains("cannot repeat", plan.Summary);
        Assert.DoesNotContain("private-path", plan.Summary);
        return Task.CompletedTask;
    });

    [Fact]
    public void BankTools_LearningCountsOnlyUniqueConfirmedPhysicalPresses()
    {
        var tracker = new ControlWalkthrough("pad");
        var press = new RuntimeControlUpdate("pad", "a", "A", true, false, "secret", 1, 1);
        (string, string)[] controls = [("a", "A"), ("b", "B")];
        foreach (var ignored in new[] { press with { IsRepeat = true }, press with { IsSnapshot = true },
            press with { IsPressed = false }, press with { ControllerPersistentId = "other" }, press with { CanAssign = false } })
        { tracker.Observe(null, ignored); }
        Assert.Contains("0 of 2", tracker.Report(controls));
        tracker.Observe(null, press);
        tracker.Observe(null, press);
        Assert.Contains("1 of 2", tracker.Report(controls));
        Assert.Contains("Next · B", tracker.Report(controls));
        Assert.DoesNotContain("secret", tracker.Report(controls));
        tracker.Observe(null, press with { ControlId = "b" });
        Assert.Contains("2 of 2", tracker.Report(controls));
    }

    [Fact]
    public async Task BankTools_HistoryRecoveryStaysDisarmedAcrossSaveAndRestart()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AtomicProfileStore(root);
            var host = new FakeMessageHost();
            await using (var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), store))
            {
                await runtime.InitializeAsync();
                IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
                Assert.True(runtime.AssignMapping(FeatureKey, "F23").Succeeded);
                await runtime.SaveProfileAsync();
                Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
                await runtime.SaveProfileAsync();
            }
            File.WriteAllText(store.GetProfilePath("default"), "{");
            File.WriteAllText(store.GetLastKnownGoodPath("default"), "{");
            for (var i = 0; i < 2; i++)
            {
                await using var recovered = new DeviceAwareControllerRuntime(
                    ReviewKeyboard(new FakeMessageHost()), new RecordingOutput(), store);
                await recovered.InitializeAsync();
                recovered.PollRememberedReconnect();
                Assert.Null(recovered.ReservedDevice);
                Assert.True(recovered.IsRehearsal);
                Assert.True((await recovered.SaveProfileAsync()).Succeeded);
                var snapshot = await store.LoadAsync("default");
                Assert.Null(snapshot.RememberedReconnectPersistentId);
                Assert.Equal("F23", snapshot.Controllers[0].Layers[0].Bindings[0].PressAction.Keys[0].Value);
            }
        }
        finally { Directory.Delete(root, true); }
    }
}
