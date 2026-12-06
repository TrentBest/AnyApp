# AnyApp Windows system-audio loopback diagnostic

AnyApp can host the FSM_UserIO Windows loopback adapter in an explicitly launched native diagnostic window.

## Scope and privacy

- Captures **Windows system playback** from the selected render endpoint; it does not capture a microphone.
- Capture starts only after the user presses **Start capture**.
- The host counts callback buffers and bytes and displays the adapter-reported sample rate, channel count, bit depth, and encoding.
- FSM_UserIO makes the callback buffer copy required by its event contract. AnyApp reads only the buffer length and metadata; it does not make another payload copy, retain the payload after the callback, record, store, export, or send audio to a service.
- FSM_UserIO owns native capture and lifecycle behavior. AnyApp owns this opt-in presentation and the diagnostic evidence.

## Launch from a repository-source workspace

Check out AnyApp, FSM_UserIO, and the other source dependencies in the shared Workshop workspace. Build and launch AnyApp in source mode:

```powershell
dotnet run --project .\AnyApp.csproj -p:WorkshopUseRepositorySources=true -p:WorkshopSourceRoot="C:\path\to\Workshop" -- --audio-loopback-diagnostic
```

Replace the workspace path with the directory containing the `FSM_UserIO` checkout. The Windows adapter project is `FSM_UserIO\src\FSM_UserIO.WindowsAudio\FSM_UserIO.WindowsAudio.csproj`; it is referenced only in repository-source mode. The published `TheSingularityWorkshop.FSM_UserIO` Alpha 1 package reference and ordinary package-mode dependency graph are unchanged.

## Manual Windows verification

1. Record the Windows edition/build and AnyApp commit SHA.
2. Launch the diagnostic window. Confirm it says capture is off and lists active playback endpoints.
3. Identify the endpoint labelled **WINDOWS DEFAULT**. Confirm that it is the intended Windows multimedia render endpoint. The diagnostic selects it initially when available but never changes the OS default.
4. Select the intended output endpoint. If testing a non-default endpoint, record that distinction explicitly.
5. Start known playback on that endpoint, then press **Start capture**.
6. Confirm the observed status becomes `Capturing`, buffer and byte totals increase above zero, and the native format is displayed.
7. Press **Stop capture**. Confirm the state returns to a stopped/ready condition and the UI reports that native resources were released.
8. Start and stop a second time. Confirm counters continue accumulating and no stale session blocks restart.
9. If practical, change or remove the selected output endpoint during capture. Record the observed status/error and verify stop/close cleanup. Do not interpret endpoint loss as successful capture.
10. Close the window while capture is active. The window attempts stop and disposal; if the adapter cannot confirm native stop, closing is cancelled so the user can retry rather than silently abandon a live native session.

## Evidence record

Record these fields with any manual verification report:

- Windows edition/build:
- AnyApp development commit:
- FSM_UserIO development commit:
- Selected endpoint friendly name:
- Was the selected endpoint marked **WINDOWS DEFAULT**?:
- Native format:
- Buffer count and byte count during playback:
- Stop/restart result:
- Endpoint change/removal result:
- Cleanup/close result:
- Errors or limitations:

## Evidence boundary

A passing build or fake-based test proves compilation and deterministic lifecycle behavior only. It does **not** prove a physical Windows playback endpoint delivered audio. Physical verification is complete only when a real Windows session records non-zero buffer and byte totals during known playback and confirms stop/restart/cleanup.
