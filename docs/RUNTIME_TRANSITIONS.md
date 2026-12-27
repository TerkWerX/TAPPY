# Runtime transitions

The slot runtime serializes input and activation with its own gate. Acquire the profile write semaphore before entering the slot gate to snapshot a save or commit a restore. Leave the slot gate before awaiting disk operations. Reconnection can proceed during a save. The file contains the immutable snapshot from the start of the save. A restore disarms before writing and excludes identification until it finishes.

Shutdown disarms under the slot gate, detaches providers and drains the write semaphore outside that gate. A restore that finishes after disposal starts may finish its disk commit but must skip engine activation. A queued save checks disposal again after acquiring the semaphore.

The slot may call the mapping engine under its gate. Action dispatch serializes each output transition and owned release under the dispatch gate. Stop marks all matching executions stopped there, then cancels workers outside the dispatch gate. Never synchronously wait on the UI or a profile write from an output adapter.

State and control events can run on the provider thread. Bank changes validate connection generation and reject held input under the slot gate, then publish snapshots and state. A disconnect clears capture and releases owned output. Some reconnect paths raise callbacks under a reentrant slot gate. Subscribers must queue UI work without waiting for another slot. Old endpoints cannot select a bank after reconnection.

Regression coverage includes Remote_ReconnectDuringSaveAndHeldBankChange, Remote_ShutdownDrainsRestoreWithoutRearming, Remote_SharedHoldsSurviveConcurrentTabCleanup and Remote_StopAtDispatchBoundaryReportsReleaseFailure. The fake dispatch test bounds completion after the adapter returns. It cannot bound a stalled native call.
