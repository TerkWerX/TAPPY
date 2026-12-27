using Tappy.Core.Input;
using Tappy.Core.Profiles;

namespace Tappy.Core.Execution;

/// <summary>
/// All transitions which can end owned output return the same release result.
/// The mapping engine remains the sole owner of its key and sequence ledgers.
/// </summary>
public interface IOutputOwnership
{
    OutputCleanupResult SetProfile(TappyProfileSnapshot profile);
    OutputCleanupResult SetRehearsalMode(bool enabled);
    OutputCleanupResult DisconnectController(ControllerSessionId sessionId);
    OutputCleanupResult EmergencyStop();
    OutputCleanupResult ReleaseAll();
    OutputCleanupResult ResetForLifecycleTransition();
}
