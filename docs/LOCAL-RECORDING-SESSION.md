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

`RecordingTakePackageStore` now persists one rendered source as a versioned `anyapp.recording-take.v1` file. The package contains source/endpoint/session identity, native sample rate/channel count/bit depth/encoding, the selected channel and explicit conversion policy, the SFX source and rendered digests, channel identities, propagation evidence identity, and canonical little-endian float32 source/rendered payloads. Verification recomputes the SFX source and multichannel digests from the stored payloads as well as checking the outer package digest. It writes to a same-directory `.pending` file, flushes the payload, appends a SHA-256 integrity digest, verifies the completed pending package, and atomically renames it without overwriting an existing take. `RecoverPending` promotes only a fully written, digest-valid pending package; invalid pending data is preserved for inspection. `Verify` checks the envelope digest, schema, channel identity, and payload dimensions. The Recording Bay now exposes explicit **RENDER + SAVE** actions for each independently converted source. The host creates request-bound Physics evidence using a clearly labelled illustrative room geometry, invokes SFX rendering, and writes the resulting take through `RecordingTakePackageStore` after the user chooses a local `.take` path. The UI reports the verified package path, byte count, and digest. Packages are bounded to 256 MiB before hashing or reconstruction. `RecordingTakePackageStore.Read` first runs the complete integrity and payload-digest verification, then reconstructs the SFX source signal and each receiver channel as independent `RenderedSignal` instances with microphone IDs and channel indices intact. The read path holds a read-only file handle across verification and decoding to prevent a package swap between those stages.

The **PLAY VERIFIED CHANNEL** action asks for a `.take` package and a receiver channel index. It verifies and reconstructs the package, converts only that selected channel into a temporary mono PCM16 WAV, and plays it through the Windows default multimedia output using WPF `MediaPlayer`. The playback derivative clips samples outside [-1, 1] and reports the clipped-sample count; it does not normalize or rewrite the archival float32 package. The temporary WAV is removed on completion, stop, failure, or window close where the OS permits. This is real local playback, not a reconstructed multichannel hardware output route: channel selection is explicit, and no automatic channel mixing occurs. The separate **EXPORT VERIFIED CHANNEL WAV** action repeats package verification, requires an explicit receiver channel and user-selected destination, and writes a durable mono PCM16 WAV without overwriting an existing file. It reports the output sample rate, frame count, clipped samples, and byte length. This creates a portable local media artifact for later creator review; it does not upload, publish, or assert rights. This is not measured venue calibration; the room model is illustrative. CreatorNetwork upload, publishing, and handoff remain unavailable.

The UI states these limits and offers **DISCARD SESSION**. Closing a live session attempts to stop and dispose native sources; if stop cannot be confirmed, closing is cancelled so the user can retry. No microphone or loopback capture begins automatically.

## Tests

`RecordingCaptureSessionTests` cover no implicit acquisition, exact endpoint consent matching, separate source streams, native format retention, partial-start rollback, cancellation before acquisition, retry after stop failure, and bounded capture retention. `RecordingNativeAudioConverterTests` cover PCM16 and float32 decoding, explicit stereo channel selection, endpoint identity, format consistency, unsupported formats, non-finite samples, and opt-in linear interpolation. These are fake-backed tests, not proof of physical device capture. Manual Windows hardware verification remains outstanding.
