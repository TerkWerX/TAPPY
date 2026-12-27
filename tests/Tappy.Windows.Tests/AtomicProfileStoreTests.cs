using System.Text;
using Tappy.Core.Models;
using Tappy.Windows.Profiles;

namespace Tappy.Windows.Tests;

public sealed class AtomicProfileStoreTests
{
    [Fact]
    public async Task RoundTripsProfileAndCreatesLastKnownGoodCopy()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        var profile = new TappyProfile { Name = "Numpad editing" };

        await store.SaveAsync("main", profile);
        var loaded = await store.LoadWithRecoveryAsync("main");

        Assert.Equal("Numpad editing", loaded.Snapshot.Name);
        Assert.Equal(ProfileRecoveryState.Primary, loaded.RecoveryState);
        Assert.True(File.Exists(store.GetProfilePath("main")));
        Assert.True(File.Exists(store.GetLastKnownGoodPath("main")));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp", SearchOption.TopDirectoryOnly));
    }

    [Fact]
    public async Task CoreProfileStoreInterfaceUsesIsolatedDefaultProfile()
    {
        using var directory = new TemporaryDirectory();
        Tappy.Core.Abstractions.IProfileStore store = new AtomicProfileStore(directory.Path);
        var snapshot = new TappyProfile { Name = "Default through Core" }.CreateSnapshot();

        await store.SaveAsync(snapshot);
        var loaded = await store.LoadAsync();

        Assert.Equal("Default through Core", loaded.Name);
        Assert.True(File.Exists(Path.Combine(
            directory.Path,
            AtomicProfileStore.DefaultProfileId + ProductIdentity.ProfileExtension)));
    }

    [Fact]
    public async Task SerializesImmutableSnapshotBeforeReturningSaveTask()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        var mutableProfile = new TappyProfile { Name = "Before" };

        var saveTask = store.SaveAsync("snapshot", mutableProfile);
        mutableProfile.Name = "After";
        await saveTask;

        var loaded = await store.LoadAsync("snapshot");
        Assert.Equal("Before", loaded.Name);
    }

    [Fact]
    public async Task CorruptPrimaryIsQuarantinedAndLastKnownGoodIsLoaded()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        await store.SaveAsync("main", new TappyProfile { Name = "Known good" });
        await store.SaveAsync("main", new TappyProfile { Name = "New primary" });
        await File.WriteAllTextAsync(store.GetProfilePath("main"), "{ definitely-not-json", Encoding.UTF8);

        var loaded = await store.LoadWithRecoveryAsync("main");

        Assert.Equal(ProfileRecoveryState.LastKnownGood, loaded.RecoveryState);
        Assert.Equal("Known good", loaded.Snapshot.Name);
        Assert.NotNull(loaded.QuarantinedFileName);
        Assert.True(File.Exists(Path.Combine(directory.Path, "quarantine", loaded.QuarantinedFileName)));
        Assert.False(File.Exists(store.GetProfilePath("main")));
    }

    [Fact]
    public async Task ProfileIdsRemainIsolated()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        await store.SaveAsync("controller-a", new TappyProfile { Name = "Alpha" });
        await store.SaveAsync("controller-b", new TappyProfile { Name = "Beta" });

        var alpha = await store.LoadAsync("controller-a");
        var beta = await store.LoadAsync("controller-b");

        Assert.Equal("Alpha", alpha.Name);
        Assert.Equal("Beta", beta.Name);
        Assert.NotEqual(store.GetProfilePath("controller-a"), store.GetProfilePath("controller-b"));
    }

    [Theory]
    [InlineData("{\"Controllers\":[null]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[null]}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[null]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Layout\":{\"Rows\":[null]}}]}")]
    [InlineData("{\"Controllers\":[{\"Layout\":{\"Rows\":[{\"Controls\":[null]}]}}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"PressSequence\":{\"Steps\":[null]}}]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"ReleaseSequence\":{\"Steps\":[null]}}]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Identity\":{\"SessionId\":7}}]}")]
    [InlineData("{\"Controllers\":[{\"Identity\":{}}]}")]
    [InlineData("{\"Controllers\":[{\"Identity\":{\"SessionId\":null}}]}")]
    [InlineData("{\"Controllers\":[{\"Identity\":{\"PersistentId\":\" \"}}]}")]
    [InlineData("{\"Controllers\":[{\"Identity\":{\"PersistentId\":true}}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"ControlId\":7}]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"ControlId\":\"\"}]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"PressAction\":{\"Keys\":[7]}}]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"PressAction\":{\"Keys\":[null]}}]}]}]}")]
    [InlineData("{\"Controllers\":[{\"Layers\":[{\"Bindings\":[{\"PressAction\":{\"Keys\":[\"\"]}}]}]}]}")]
    public async Task StructurallyInvalidJsonRecoversKnownGoodProfile(string invalidJson)
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        await store.SaveAsync("main", new TappyProfile { Name = "Known good" });
        await File.WriteAllTextAsync(store.GetProfilePath("main"), invalidJson, Encoding.UTF8);

        var loaded = await store.LoadWithRecoveryAsync("main");

        Assert.Equal(ProfileRecoveryState.LastKnownGood, loaded.RecoveryState);
        Assert.Equal("Known good", loaded.Snapshot.Name);
        Assert.NotNull(loaded.QuarantinedFileName);
        Assert.False(File.Exists(store.GetProfilePath("main")));
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("..\\escape")]
    [InlineData("C:\\escape")]
    [InlineData("name/child")]
    public async Task RejectsProfilePathTraversal(string unsafeId)
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.SaveAsync(unsafeId, new TappyProfile { Name = "Unsafe" }));
    }

    [Fact]
    public async Task Recovery_UnchangedSavesRetainPreviousVersion()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        await store.SaveAsync("slot", new TappyProfile { Name = "first" });
        await store.SaveAsync("slot", new TappyProfile { Name = "second" });
        await store.SaveAsync("slot", new TappyProfile { Name = "second" });
        File.Delete(store.GetProfilePath("slot"));
        Assert.Equal("first", (await store.LoadAsync("slot")).Name);
    }

    [Fact]
    public async Task Recovery_InterruptedReplaceLeavesCommittedPrimaryAndReleasesLock()
    {
        using var directory = new TemporaryDirectory();
        var interrupt = false;
        var store = new AtomicProfileStore(directory.Path)
        {
            BeforeCommit = () => { if (interrupt) { throw new IOException("Interrupted"); } }
        };
        await store.SaveAsync("slot", new TappyProfile { Name = "committed" });
        interrupt = true;
        await Assert.ThrowsAsync<IOException>(() => store.SaveAsync("slot", new TappyProfile { Name = "pending" }));
        Assert.Equal("committed", (await store.LoadAsync("slot").WaitAsync(TimeSpan.FromSeconds(3))).Name);
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp", SearchOption.AllDirectories));
        interrupt = false;
        await store.SaveAsync("slot", new TappyProfile { Name = "retry" });
        Assert.Equal("retry", (await store.LoadAsync("slot")).Name);
    }

    [Fact]
    public async Task Recovery_SkipsBrokenHistoryAndUncommittedFiles()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        foreach (var name in new[] { "first", "second", "third" })
        { await store.SaveAsync("slot", new TappyProfile { Name = name }); }
        var newest = Directory.GetFiles(directory.Path, "*.version", SearchOption.AllDirectories).OrderDescending().First();
        File.Copy(store.GetProfilePath("slot"), newest + ".tmp");
        foreach (var path in new[] { newest, store.GetProfilePath("slot"), store.GetLastKnownGoodPath("slot") })
        { File.WriteAllText(path, "{"); }
        var restored = await store.LoadWithRecoveryAsync("slot");
        Assert.Equal(ProfileRecoveryState.History, restored.RecoveryState);
        Assert.Equal("first", restored.Snapshot.Name);
        Assert.Equal(2, Directory.GetFiles(Path.Combine(directory.Path, "quarantine")).Length);
        await store.SaveAsync("slot", restored.Snapshot);
        Assert.Equal(ProfileRecoveryState.Primary, (await store.LoadWithRecoveryAsync("slot")).RecoveryState);
    }

    [Fact]
    public async Task Recovery_DamagedPrimaryCannotReplaceHealthyBackup()
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        await store.SaveAsync("slot", new TappyProfile { Name = "safe" });
        File.WriteAllText(store.GetProfilePath("slot"), "{");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.SaveAsync("slot", new TappyProfile()));
        Assert.Equal("safe", (await store.LoadAsync("slot")).Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Recovery_FutureSchemaSurvivesEvenIfItsStructureChanged(bool backup)
    {
        using var directory = new TemporaryDirectory();
        var store = new AtomicProfileStore(directory.Path);
        await store.SaveAsync("slot", new TappyProfile { Name = "old" });
        var path = backup ? store.GetLastKnownGoodPath("slot") : store.GetProfilePath("slot");
        const string future = """{"controllers":"unknown type","schemaVersion":999}""";
        File.WriteAllText(path, future);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.SaveAsync("slot", new TappyProfile()));
        if (backup) { File.Delete(store.GetProfilePath("slot")); }
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync("slot"));
        Assert.Contains("999", error.Message);
        Assert.Equal(future, File.ReadAllText(path));
        Assert.False(Directory.Exists(Path.Combine(directory.Path, "quarantine")));
    }
}
