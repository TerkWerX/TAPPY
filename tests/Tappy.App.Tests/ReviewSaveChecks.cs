using Tappy.App.Services;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class InputLifecycleRegressionTests
{
    [Fact]
    public async Task Assessment_CombinationSaveMustReportWriteFailure()
    {
        await using var rig = new BankRig();
        await rig.Start();
        var vm = rig.Workspace.Tabs[0].ViewModel;
        var runtime = rig.Runtimes[0];
        var store = new AtomicProfileStore(Path.Combine(rig.Root, "slot-1"));
        Assert.True((await runtime.SaveProfileAsync()).Succeeded);
        // Deny replacement of only the temporary fixture's profile.
        using var busy = File.Open(store.GetProfilePath("default"), FileMode.Open, FileAccess.Read, FileShare.Read);
        var members = new[] { BankRig.Key, RazerTartarusLayout.Key(0x50) };
        var result = await vm.CreateCombinationAsync(runtime.GetBankEndpoint()!, members);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Assessment_ResizeMustNotClaimSuccessAfterWriteFailure()
    {
        await using var rig = new BankRig();
        await rig.Start();
        var vm = rig.Workspace.Tabs[0].ViewModel;
        var runtime = rig.Runtimes[0];
        var store = new AtomicProfileStore(Path.Combine(rig.Root, "slot-1"));
        Assert.True((await runtime.SaveProfileAsync()).Succeeded);
        var path = store.GetProfilePath("default");
        var original = File.ReadAllBytes(path);
        using var busy = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var tile = vm.Controls.Single(c => c.ControlId == BankRig.Key);
        vm.SelectControl(tile);
        await vm.ResizeGroupSelectionAsync(177, 161);
        Assert.Equal(177, tile.TileWidth);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.DoesNotContain("and saved", vm.MappingStatus);
    }

    [Fact]
    public async Task Assessment_ProfileSaveShouldIncludeSnapCheckbox()
    {
        await using var rig = new BankRig();
        await rig.Start();
        var vm = rig.Workspace.Tabs[0].ViewModel;
        var store = new AtomicProfileStore(Path.Combine(rig.Root, "slot-1"));
        var desired = !vm.SnapLayoutToGrid;
        vm.SnapLayoutToGrid = desired;
        await vm.SaveProfileAsync();
        var profile = await store.LoadAsync("default");
        Assert.Equal(desired, Assert.Single(profile.Controllers).Layout.SnapToGrid);
    }
}
