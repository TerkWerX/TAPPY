using Tappy.App.Runtime;

namespace Tappy.App.Services;

internal sealed record ShutdownPreparation(bool OutputsReleased, bool ProfilesSaved, bool WindowStateSaved, bool AnimationsSaved)
{
    internal bool PersistenceSucceeded => ProfilesSaved && WindowStateSaved && AnimationsSaved;
    internal bool CanCompleteCleanly => OutputsReleased && PersistenceSucceeded;

    // Stop output before any disk I/O. The window callback runs on the caller's
    // dispatcher before the first await; profile persistence must be context-free
    // so Windows' synchronous session-ending callback can wait without pumping UI.
    internal static async Task<ShutdownPreparation> RunAsync(
        Func<RuntimeOperation> stopOutput,
        Func<Task<bool>> saveProfiles,
        Action saveWindowState,
        Func<bool>? saveAnimations = null)
    {
        var released = false;
        var windowSaved = false;
        var profilesSaved = false;
        var animationsSaved = false;
        try { released = stopOutput().Succeeded; }
        catch { /* Still attempt persistence; never report a clean shutdown. */ }
        try { saveWindowState(); windowSaved = true; }
        catch { /* A window-settings failure must not skip the profiles. */ }
        try { animationsSaved = saveAnimations?.Invoke() ?? true; }
        catch { /* An animation save failure must not skip the profiles. */ }
        try { profilesSaved = await saveProfiles().ConfigureAwait(false); }
        catch { /* Preserve the recovery marker and let the caller offer a retry. */ }
        return new(released, profilesSaved, windowSaved, animationsSaved);
    }
}
