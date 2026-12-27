using Tappy.Windows.Input;

namespace Tappy.App.Runtime;

public sealed partial class DeviceAwareControllerRuntime
{
    // Guarded by the slot gate. Transitions do not call providers or publish events.
    private interface IControllerSession
    {
        RuntimeInputDevice? Candidate { get; }
        RuntimeInputDevice? Confirmed { get; }
        RuntimeInputDevice? Remembered { get; set; }
        bool Reconnecting { get; set; }
        string? StartupId { get; set; }
        LifecycleResumeSession? Retention { get; set; }
        bool Suspended { get; }
        bool Locked { get; }
        RuntimeInputDevice? Reserved { get; }
        void Select(RuntimeInputDevice device, bool reconnect);
        void ClearSelection();
        void Confirm(RuntimeInputDevice device);
        RuntimeInputDevice? ReconnectTarget(IEnumerable<RuntimeInputDevice> devices, RuntimeInputDevice remembered);
        void Pause(WindowsLifecycleSignal signal, bool shutdown, bool rehearsal);
        bool Resume(WindowsLifecycleSignal signal, bool unsafeOutput);
    }

    private sealed class ControllerSession : IControllerSession
    {
        public RuntimeInputDevice? Candidate { get; private set; }
        public RuntimeInputDevice? Confirmed { get; private set; }
        public RuntimeInputDevice? Remembered { get; set; }
        public bool Reconnecting { get; set; }
        public string? StartupId { get; set; }
        public LifecycleResumeSession? Retention { get; set; }
        public bool Suspended { get; private set; }
        public bool Locked { get; private set; }
        public RuntimeInputDevice? Reserved => Confirmed ?? Candidate ?? Remembered ?? Retention?.Device;

        public void Select(RuntimeInputDevice device, bool reconnect)
        {
            Candidate = device;
            Confirmed = null;
            Reconnecting = reconnect;
        }

        public void ClearSelection()
        {
            Candidate = null;
            Confirmed = null;
            Reconnecting = false;
        }

        public void Confirm(RuntimeInputDevice device)
        {
            Confirmed = device;
            Candidate = null;
            Remembered = null;
            Reconnecting = false;
            StartupId = null;
        }

        public RuntimeInputDevice? ReconnectTarget(IEnumerable<RuntimeInputDevice> devices, RuntimeInputDevice remembered)
        {
            var matches = devices.Where(d => d.ProviderId == remembered.ProviderId &&
                d.PersistentId == remembered.PersistentId).Take(2).ToArray();
            if (matches.Length != 1 || matches[0].IsAmbiguous) { return null; }
            var target = matches[0];
            return target.VendorId == remembered.VendorId && target.ProductId == remembered.ProductId &&
                target.UsagePage == remembered.UsagePage && target.Usage == remembered.Usage ? target : null;
        }

        public void Pause(WindowsLifecycleSignal signal, bool shutdown, bool rehearsal)
        {
            if (shutdown)
            {
                Retention = null;
            }
            else
            {
                if (Retention is null && Confirmed is { IsAmbiguous: false } device)
                {
                    Retention = new LifecycleResumeSession(device, rehearsal, false);
                }
                if (signal == WindowsLifecycleSignal.Suspending)
                {
                    Suspended = true;
                    if (Retention is { } retained)
                    {
                        Retention = retained with { HasSlept = true };
                    }
                }
                else { Locked = true; }
            }
            Remembered = null;
            Reconnecting = false;
        }

        public bool Resume(WindowsLifecycleSignal signal, bool unsafeOutput)
        {
            if (signal == WindowsLifecycleSignal.Resuming) { Suspended = false; }
            else { Locked = false; }
            if (Suspended || Locked) { return false; }

            if (Retention is { HasSlept: true } paused && !unsafeOutput)
            {
                Remembered = paused.Device;
            }
            else
            {
                // A standalone Windows lock retains the existing manual-rearm
                // policy. Only an observed sleep/wake cycle restores normal mode.
                Retention = null;
            }
            return true;
        }
    }
}
