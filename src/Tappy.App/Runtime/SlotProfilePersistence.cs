using Tappy.Core.Profiles;
using Tappy.Windows.Profiles;

namespace Tappy.App.Runtime;

internal delegate Task CommitRestore(TappyProfileSnapshot before, TappyProfileSnapshot restored);

internal sealed class SlotProfilePersistence(AtomicProfileStore store)
{
    private const string Id = AtomicProfileStore.DefaultProfileId;
    private readonly SemaphoreSlim _writes = new(1, 1);
    internal Func<Task>? BeforeWrite { get; set; }

    internal Task<ProfileLoadResult> LoadAsync(CancellationToken token) =>
        store.LoadWithRecoveryAsync(Id, token);

    internal Task<IReadOnlyList<ProfileVersion>> HistoryAsync() => store.HistoryAsync(Id);

    internal async Task<RuntimeOperation> SaveAsync(Func<TappyProfileSnapshot?> capture, CancellationToken token)
    {
        await _writes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var snapshot = capture();
            if (snapshot is null)
            { return RuntimeOperation.Failed("Profile loading did not complete. Existing files were left untouched."); }
            if (BeforeWrite is { } barrier) { await barrier().ConfigureAwait(false); }
            await store.SaveAsync(Id, snapshot, token).ConfigureAwait(false);
            return RuntimeOperation.Ok($"Profile saved atomically to {store.GetProfilePath(Id)}.");
        }
        finally { _writes.Release(); }
    }

    internal async Task<RuntimeOperation> RestoreAsync(
        Func<CommitRestore, Task<RuntimeOperation>> restore)
    {
        if (!await _writes.WaitAsync(0).ConfigureAwait(false))
        { return RuntimeOperation.Failed("A save is in progress. Retry after it finishes."); }
        try { return await restore(CommitAsync).ConfigureAwait(false); }
        finally { _writes.Release(); }
    }

    private async Task CommitAsync(TappyProfileSnapshot before, TappyProfileSnapshot restored)
    {
        if (BeforeWrite is { } barrier) { await barrier().ConfigureAwait(false); }
        await store.SaveAsync(Id, before).ConfigureAwait(false);
        await store.SaveAsync(Id, restored).ConfigureAwait(false);
    }

    internal async Task DrainAsync()
    {
        await _writes.WaitAsync().ConfigureAwait(false);
        _writes.Release();
    }
}
