# Shared first-person host boundary

## Purpose

AnyApp is the native reference host for the Workshop's shared first-person experience. WebApp and MyVR are separate manifestations of that host capability; they should adapt their own device and presentation surfaces to the same player/observer semantics rather than creating independent movement vocabularies.

The implementation tracker is [AnyApp #75](https://github.com/TrentBest/AnyApp/issues/75). This document records the ownership boundary and the source-grounded starting point; it does not claim that a reusable FPS controller or Holodeck is already implemented.

## Existing contracts to consume

- **FSM_UserIO** supplies platform-neutral semantic observations, expressions, intents, interaction context, and capability/mode contracts. Its [first-person consumer issue #15](https://github.com/TrentBest/FSM_UserIO/issues/15) keeps raw device acquisition and lifecycle in the consumer/host. ConstructorBots is a second consumer proving that the existing semantic envelope can express application worksite actions without adding core types.
- **Renderer** owns observer-relative selection and representation. AnyApp's current `ObserverFrameEnvelope` and `ObserverPanelFrameRouter` associate an immutable Renderer frame with host observer/source revisions and fan it out to presentation panels. They do not own or calculate player movement.
- **Visualize** owns scene manifestation and GPU resources. Its Starbase 01 WebGPU runner is a useful provider sample, not a reusable cross-host controller.
- **FSM_COS** owns composition and RuntimeAssembly construction.
- **Experiences** owns authored destinations, domain behavior, and transition request semantics. [Experiences #79](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/79) explicitly leaves camera, locomotion, collision/reachability, input dispatch, and session lifecycle to concrete hosts.
- **StoryBuilder** owns authored narrative continuity and scene/beat semantics.

## Host responsibilities

The concrete manifestation host owns:

1. Device/source acquisition and release (keyboard/mouse, browser input, touch/gamepad, or VR).
2. Source leases and cancellation on key-up, pointer/touch cancellation, focus/visibility loss, window deactivation, endpoint loss, and shutdown.
3. Authoritative player/observer position and orientation.
4. Deterministic application of separately expressed movement and look intent, including coordinate frame, units, finite-value validation, and revision ordering.
5. Collision, reachability, interaction range, and host authorization before inspect/activate requests.
6. Publication of one immutable observer snapshot to Renderer/Visualize for each accepted update.
7. Transition orchestration around Experiences' canonical destination identity and FSM_COS composition lifecycle.

A missing, denied, cancelled, stale, or unsupported input source must not fabricate movement or leave the player moving. UI controls and Experience metadata are requests, not authority.

## Current AnyApp state

The current development source references FSM_UserIO in repository-source mode and owns the native WPF process/window lifecycle. It has Renderer frame provenance/routing support in `ObserverFrameEnvelope.cs`. The current `MainWindow` startup path resolves explicit protocol and manifest-file requests before default Experience startup.

The inspected development source does **not** yet contain the shared first-person player/camera controller, source-lease lifecycle, collision/reachability service, or a native walkabout proof scene. The frame envelope must not be mistaken for those capabilities.

## Implementation sequence

The next implementation should be consumer-driven and testable:

- Reuse the existing FSM_UserIO semantic contracts; add no package type unless a concrete AnyApp/WebApp/MyVR consumer demonstrates a stable missing abstraction.
- Keep raw device adapters manifestation-specific. Shared host logic must not import browser APIs, WPF types, or VR SDKs.
- Keep movement/look separate from inspect/activate interactions.
- Reject non-finite values and stale observations; invalidate leases on all release/cancel/focus-loss/shutdown paths.
- Make the authoritative observer revision explicit and ensure Renderer/Visualize consume that exact immutable snapshot.
- Prove host reachability and authorization independently from semantic intent/capability declaration.
- Start with a small native walkabout proof scene. It is not a completed Holodeck, Garden, catalogue, or claim that any Experience is enterable.
- Coordinate Experience door/transition semantics with Experiences #79 and narrative continuity with StoryBuilder. Do not modify manifest v1 to solve a host lifecycle problem.

## Verification and publication

Every implementation claim must be tied to an exact development commit and its .NET/test/CiAi evidence. Pages deployment is a preview of the verified development revision, not evidence of native runtime behavior. Keep `master` immutable and NuGet frozen; no merge, release, or branch deletion is part of this work.
