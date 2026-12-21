# AnyApp local recording session

## Launch

From a Windows repository-source workspace:

```powershell
dotnet run --project .\AnyApp.csproj -p:WorkshopUseRepositorySources=true -p:WorkshopSourceRoot="C:\path\to\Workshop" -- --recording-session
```

The host enumerates active microphone input and system playback endpoints. Enumeration does not acquire either source. Both consent checkboxes start unchecked. The user must affirm each selected source and press **START CAPTURE**.

## Ownership and lifecycle

- AnyApp owns the user-facing source selection, per-source consent, manifest binding, session lifecycle, and local in-memory capture buffers.
- FSM_UserIO owns the native Windows microphone and system-output loopback adapters.
- Microphone and system playback are separate `AudioCaptureSourceKind` streams. Their buffers and native format metadata are never merged by the host.
- A partial source-start failure rolls back every source already started. A stop timeout retains the source so the user can retry teardown.
- Consent is an explicit host action record tied to the exact configured source set. Source enumeration, readiness, and manifest creation do not grant consent.
- The session manifest is a SFX `RecordingSessionManifest`. Its local venue and receiver are explicitly `Illustrative`, not measured room data.

## Current evidence boundary

The current vertical slice captures native callback buffers into process memory and preserves sample rate, channel count, bit depth, and adapter encoding for each buffer. It does not yet:

- convert native PCM/IEEE-float input into canonical SFX `RenderedSignal` data;
- reconcile native source formats or resample channels;
- request or consume Physics propagation evidence;
- render a take through SingularitySFX;
- atomically persist a take package or recovery record;
- play back, upload, publish, or hand the take to CreatorNetwork.

The UI states these limits and offers **DISCARD SESSION**. Closing a live session attempts to stop and dispose native sources; if stop cannot be confirmed, closing is cancelled so the user can retry. No microphone or loopback capture begins automatically.

## Tests

`RecordingCaptureSessionTests` cover no implicit acquisition, exact consent matching, separate source streams, native format retention, partial-start rollback, cancellation before acquisition, and retry after stop failure. These are fake-backed lifecycle tests, not proof of physical device capture. Manual Windows hardware verification remains outstanding.
