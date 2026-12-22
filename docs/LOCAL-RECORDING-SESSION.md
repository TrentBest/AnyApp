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
- Consent is an explicit host action record tied to the exact source kind and selected endpoint ID. Changing a device selection clears that source's consent; the session manifest also records the endpoint IDs. Source enumeration, readiness, and manifest creation do not grant consent.
- The session manifest is a SFX `RecordingSessionManifest`. Its local venue and receiver are explicitly `Illustrative`, not measured room data.

## Current evidence boundary

The current vertical slice captures native callback buffers into process memory, capped at 128 MiB total and 60 seconds per source, and preserves sample rate, channel count, bit depth, and adapter encoding for each buffer. `RecordingNativeAudioConverter` can convert one source stream at a time into an SFX mono `RenderedSignal`. It supports PCM 8/16/24/32-bit and IEEE float32/float64 input, requires a selected channel index (no implicit downmix), and requires an explicit sample-rate policy: reject mismatches or use deterministic linear interpolation. It does not normalize samples. The interpolation is a simple deterministic policy, not a band-limited studio resampler.

The Recording Bay UI exposes conversion after Stop. The user selects a native channel index and chooses either reject-rate-mismatch or linear-interpolation-v1; the target rate is read from the SFX session manifest. Each result is a mono SFX RenderedSignal held in memory and bound to the session manifest ID, source kind, and exact endpoint ID. No automatic downmix or normalization occurs. A source-mode host adapter, `RecordingTakeRenderer`, now consumes the converted signal, exact Physics propagation evidence, and the pinned SFX session manifest. It invokes SFX `MultiReceiverConvolutionRenderer` and produces an evidence-bound `RenderedTakeManifest` with source/rendered SHA-256 digests. Each invocation handles exactly one capture source and retains its source kind and endpoint identity; microphone and system-loopback conversions are not mixed. The adapter is covered by focused source-mode tests for both source kinds, session identity, and request/evidence mismatch.

This render adapter is currently an in-memory host boundary, not a Recording Bay UI action. The host still does not:
- expose Physics-backed take rendering in the Recording Bay UI;
- atomically persist a take package or crash-recovery record;
- play back or inspect a completed take;
- upload, publish, or hand the take to CreatorNetwork.

The UI states these limits and offers **DISCARD SESSION**. Closing a live session attempts to stop and dispose native sources; if stop cannot be confirmed, closing is cancelled so the user can retry. No microphone or loopback capture begins automatically.

## Tests

`RecordingCaptureSessionTests` cover no implicit acquisition, exact endpoint consent matching, separate source streams, native format retention, partial-start rollback, cancellation before acquisition, retry after stop failure, and bounded capture retention. `RecordingNativeAudioConverterTests` cover PCM16 and float32 decoding, explicit stereo channel selection, endpoint identity, format consistency, unsupported formats, non-finite samples, and opt-in linear interpolation. These are fake-backed tests, not proof of physical device capture. Manual Windows hardware verification remains outstanding.
