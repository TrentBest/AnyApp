# Shared first-person host boundary

## Purpose

AnyApp is the native reference host for the Workshop's shared first-person experience. WebApp and MyVR are separate manifestations of the same host capability: they adapt device acquisition and presentation while reusing the host-neutral movement/look semantics. Experiences provide destinations, authored content, and domain behavior; they do not fork a player/camera lifecycle.

Implementation tracker: [AnyApp #75](https://github.com/TrentBest/AnyApp/issues/75).

## Ownership

- **AnyApp:** authoritative player/observer state, source leases, movement/look application, native lifecycle, collision/reachability, interaction authorization, and transition orchestration.
- **WebApp / MyVR:** manifestation-specific keyboard/pointer, touch/gamepad, and VR acquisition/presentation adapters. They must not create competing movement semantics.
- **FSM_UserIO:** platform-neutral semantic observations, expressions, intents, interaction context, and payload envelope. It does not own a camera, event loop, pointer lock, or game engine.
- **Renderer:** observer-relative representation and frame selection.
- **Visualize:** scene manifestation, resource preparation, and GPU/backend execution.
- **FSM_COS:** composition and RuntimeAssembly construction.
- **Experiences:** destination identity, authored content, domain behavior, and transition requests.
- **StoryBuilder:** authored narrative continuity and scene/beat semantics.

## Implemented first slice on development

`FirstPersonHostController.cs` is now present on `development`. It consumes the existing FSM_UserIO `SemanticInteraction` envelope and applies two distinct host intents:

- `workshop.navigation.move`
- `workshop.navigation.look`

The versioned payload schema is `fsm-userio.first-person-navigation.v1`. The controller currently provides:

- explicit coordinate frame and spatial unit;
- finite/range validation and rejection of mixed movement/look payloads;
- deterministic yaw-relative movement with host-owned diagonal normalization;
- yaw wrapping and pitch clamping;
- immutable pose snapshots with monotonic revision and non-decreasing observation timestamp;
- per-source leases, stale-lease rejection, cancellation/release, and focus-loss invalidation.

Deterministic tests cover independent movement/look, diagonal speed invariance, invalid payloads, stale/reacquired leases, cancellation/focus loss, pitch/yaw limits, and timestamp ordering.

This is a tested host-domain controller, **not yet a complete walkabout host**. An opt-in `WpfFirstPersonInputAdapter.cs` wires native WPF keyboard and pointer acquisition into this controller. Launch AnyApp with `--first-person-input-proof` to exercise WASD/arrow movement and right-button mouse-look in a native pose display. This proves device acquisition and host pose updates only; the controller snapshot is not yet atomically driving Renderer reevaluation and Visualize frame publication.

The controller now also has a generic, host-owned observer-transition seam in `FirstPersonObserverTransition.cs`. A caller must first resolve and authorize a destination, then submit its pose with the exact expected observer revision, coordinate frame, spatial unit, and non-regressing timestamp. The controller atomically applies the pose, invalidates every input lease, and blocks new movement until the host explicitly completes the transition or recovers it. Recovery is revision-checked, restores the previous observer pose, advances rather than rewinds the revision, and is available only while that exact transition remains pending. Focused tests cover stale revisions, incompatible coordinate metadata, lease invalidation, explicit completion, recoverable rollback, and time regression.

This is a real host-side observer-state transition primitive, **not** a destination resolver, scene loader, camera animation, or game-specific teleport command. It does not prove that the requested destination exists, that QuantumRealm has supplied a valid transition, or that any world state is moved. Those checks and orchestration remain with the Experience/host integration.

## Remaining vertical-slice gates

1. **Native WPF acquisition adapter:** an opt-in adapter and `--first-person-input-proof` mode own key-down/key-up and right-pointer capture/release, translate device events into the existing semantic envelope, and stop input on focus loss, deactivation, and shutdown. Automated adapter/lifecycle coverage is present; connect accepted snapshots to the observer publication path.
2. **Authoritative observer envelope:** carry stable observer identity, source/session revision, pose, coordinate frame/units, lifecycle validity, and the exact observer revision used for Renderer evaluation. Add view/projection data only at the owning host/render boundary; do not duplicate Renderer policy.
3. **Renderer/Visualize handoff:** accepted host updates trigger Renderer reevaluation and bucket refresh. Prepare the corresponding Visualize frame and publish it only after all required refresh tickets complete. Stale observer/source revisions must not replace current presentation.
4. **Interaction gate:** keep inspect/activate separate from locomotion. Host reachability/collision and authorization must approve interaction requests; semantic intent alone is not authority.
5. **Native walkabout proof:** provide a small host-owned environment with inspectable targets. Label it as a host proof, not a completed Holodeck, Garden, Experience catalogue, or proof that every Experience is enterable.
6. **Sibling manifestation proof:** show a second adapter reusing the same host-neutral semantics without changing Experience code. Keep browser/VR APIs out of shared domain contracts.

Do not add a new FSM_UserIO package type, change Experience manifest v1, or create a parallel renderer/runtime unless a concrete consumer demonstrates a missing owning abstraction.

## Consumer handoffs

- [FSM_UserIO #15](https://github.com/TrentBest/FSM_UserIO/issues/15) defines the semantic consumer/lifecycle seam.
- [Experiences #79](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/79) assigns camera, locomotion, collision/reachability, input dispatch, and session lifecycle to concrete hosts.
- [SURPS #24](https://github.com/TrentBest/TheSingularityWorkshop.SingularityUniversalRoleplayingSystem/issues/24) is an early Renderer/Visualize consumer. Its current Pages proof uses a build-time entry-observer capture; it does not yet claim live Renderer policy reevaluation as the visitor moves.
- [Singularity Ship Builder #9](https://github.com/TrentBest/SingularityShipBuilder/issues/9) is another concrete consumer: station transit, dock access, ship interiors, bridge interaction, and ship departure should share this host path rather than add another controller.

ServerApp and ConsoleApp should consume shared composition/session contracts with their own lifecycle and no mandatory graphical device. They do not need to acquire a first-person camera merely because WebApp/MyVR can render one.

## Verification and governance

Tie every implementation claim to an exact `development` commit and its own .NET/test/CiAi/Pages evidence. Pages is a visible preview of the exact verified development revision, not evidence of native runtime behavior.

Keep `master` unchanged and NuGet frozen. Do not merge, release, tag, publish packages, or delete branches as part of this work.

## Exact-revision verification record

The native input/pose proof was verified at development commit `d4df647c1c7335053eae3a462ab9b1fc589bc61d`:

- [.NET run #1064](https://github.com/TrentBest/AnyApp/actions/runs/50712470514): **success**.
- [AnyApp Pages run #309](https://github.com/TrentBest/AnyApp/actions/runs/50712470942): **success**. This verifies the Pages workflow for that exact revision; it does not establish that the native WPF proof runs in a browser.
- [CiAi evidence run #540](https://github.com/TrentBest/AnyApp/actions/runs/50712470517): **success**.
- [Sith Policy run #607](https://github.com/TrentBest/AnyApp/actions/runs/50712470466): **failure / NON-COMPLIANT**, because the repository still has the third branch `work/anyapp-live-branch-audit` in addition to `development` and `master`. This is a branch-policy failure, not a code-build failure.

The WPF adapter is opt-in and disposes its event handlers/timer on window close; it suspends input and invalidates leases on deactivation/focus loss. Automated adapter lifecycle coverage and host-to-Renderer/Visualize observer publication remain open gates. No claim of collision, reachability, authorized interaction, or a complete walkabout is made here.

## Latest exact-head verification — atomic observer-frame publication

At development commit `fdd0b2d72bac9fcc05cb18e9a143afc23276a8f5`, the host's `ObserverPanelFrameRouter` now:

- validates the complete panel fan-out before mutating any target;
- rejects regressing observer revisions and source revisions for the same observer;
- requires a strictly newer frame sequence when observer/source revisions are equal;
- allows an explicit new observer identity to rebind a panel to a new session;
- reports a rejected stale batch rather than silently replacing current presentation.

Regression tests cover observer-revision regression, source-revision regression, all-or-nothing multi-panel fan-out, and session rebinding.

Exact-head workflow evidence:

- [.NET](https://github.com/TrentBest/AnyApp/actions/runs/50730148777): **success**.
- [AnyApp Pages](https://github.com/TrentBest/AnyApp/actions/runs/50730149063): **success**, including deployment.
- [CiAi AnyApp Evidence](https://github.com/TrentBest/AnyApp/actions/runs/50730148710): **success**.
- [Sith Policy](https://github.com/TrentBest/AnyApp/actions/runs/50730148726): **failure / NON-COMPLIANT**, because `work/anyapp-live-branch-audit` remains as an extra branch. No branch was deleted or rewritten.

This closes an atomic presentation-publication gate. It does **not** yet prove that live player pose updates drive Renderer observer evaluation, that Renderer refresh tickets gate Visualize output, or that collision/reachability and authorized interaction are implemented. SURPS #24 is the current concrete consumer; its book focus/take/held/basket state must remain host/session-authoritative.

NuGet remains frozen. No merge, release, tag, `master` write, or branch deletion is part of this verification record.


## Live host-to-Renderer publication status

The first-person input path and the CPU-side Renderer → Visualize submission seam now have exact-source test coverage. An Experience-owned Grand Hall placement schedule and a fail-closed host-to-Renderer projection adapter also exist; they are not yet connected to the live observer publication pipeline. The lifecycle policy test also verifies refresh, reuse, and no-candidate outcomes. **The production publisher is still incomplete:** `FirstPersonRendererVisualizeProofView` continues to construct a fixed synthetic diagnostic command field and bypasses a manifest-loaded Experience scene source. The diagram below is therefore a design/ownership map, not a claim that the diagnostic view is already an Experience-backed walkabout. The next implementation is a host-owned scene publisher that connects the existing observer snapshot to the exact Experience source revision and Renderer policy lifecycle.

```mermaid
flowchart TD
    A["WPF keyboard / pointer events"] --> B["WpfFirstPersonInputAdapter"]
    B --> C["FSM_UserIO SemanticInteraction"]
    C --> D["FirstPersonHostController"]
    D --> E["Immutable FirstPersonObserverSnapshot"]
    E -. "not yet connected" .-> F["RepresentationEvaluationAuthority + RepresentationObservation"]
    G["Exact RenderSceneSnapshot"] -. "not yet connected" .-> F
    F -.-> H["Renderer ObserverRepresentationPipeline.Evaluate"]
    H -. "refresh required" .-> I["BucketRefreshTicket"]
    H -. "no selection / no feasible candidate" .-> J["No publication"]
    I -.-> K["Prepare provenance-matching RenderFrame"]
    K -.-> L["Visualize RendererFrameAdapter + resource provider + exporter/backend"]
    L -. "only after preparation succeeds" .-> M["EventHorizonBucket.TryCompleteRefresh"]
    M -. "ticket accepted" .-> N["ObserverPanelFrameRouter.TryRoute"]
```

### Required integration contract

Use the complete ObserverRepresentationPipeline.Evaluate path, not a direct call to ObserverRepresentationCoordinator.Evaluate. The pipeline requires all of the following to be tied to one exact evaluation:

- RepresentationEvaluationAuthority: stable observer identity/kind, observer revision, source identity, and source revision.
- RepresentationObservation: the same observer/source identity and revision tuple, plus candidate-policy signals.
- Candidate profile, resource budget, offered candidates, explicit RepresentationCandidateTargetMap, and a domain-owned correctness floor.
- Observer-to-subject distance, deterministic time, optional prior candidate decision, and optional horizon hysteresis.

The pipeline performs authority validation, candidate-map coverage, feasible candidate selection, target mapping, correctness-floor promotion, and bucket cadence admission before it mutates the coordinator. A no-feasible-candidate result does not invoke the coordinator. This is an important fail-closed boundary: AnyApp must not bypass it with a direct coordinator call.

For a refresh result, the host prepares the frame and resolves/exports or submits all referenced Visualize resources against the exact RenderSceneSnapshot and observer revision. Only after preparation succeeds may the host call EventHorizonBucket.TryCompleteRefresh(ticket, completedAt). If the ticket is rejected because the source or invalidation generation changed, discard the prepared output. Only an accepted completion may reach ObserverPanelFrameRouter.TryRoute or a presentation consumer. A missing refresh ticket is not permission to invent a new frame: reuse only a previously accepted frame with matching source and observer provenance.

The host owns the authoritative pose and adapter lifecycle. The Experience/host supplies authoritative observation signals, correctness floors, and source snapshots. Renderer owns candidate/horizon/bucket policy. Visualize owns resource realization and backend submission. The source snapshot remains source-owned. Do not add a parallel camera, reducer, candidate policy, scheduler, resource system, or graphics backend.

### Documentation/evidence checkpoint

At code revision c2315e59529f60e2694353bb7baaeb96830080b7, the exact-head .NET #1109, AnyApp Pages #354, and CiAi evidence #585 workflows succeeded. Sith Policy #653 failed only because the additional work/anyapp-live-branch-audit branch remains. These runs verify that code revision; subsequent documentation commits trigger their own exact-head workflows and must be checked separately.

The README and documentation index now link this host guide and the documentation coverage audit. The audit explicitly records that repository-wide type/UML inventory and generated documentation enforcement are not complete. See [Documentation coverage and standards audit](DOCUMENTATION-COVERAGE.md).


## Exact integration checkpoint — 2026-12-25

Development commit [b6558982329f8c4945626f78d0742f0f41567533](https://github.com/TrentBest/AnyApp/commit/b6558982329f8c4945626f78d0742f0f41567533) adds the independent policy-lifecycle regression test for three outcomes: exact refresh-ticket completion, reuse of a matching accepted cache, and no-feasible-candidate rejection without coordinator/bucket mutation.

- [.NET build and tests](https://github.com/TrentBest/AnyApp/actions/runs/51715130861): **success**.
- [CiAi exact-commit evidence](https://github.com/TrentBest/AnyApp/actions/runs/51715131001): **success**.
- [AnyApp Pages](https://github.com/TrentBest/AnyApp/actions/runs/51715131273): **cancelled**; no deployment is claimed for this revision.
- [Sith Policy](https://github.com/TrentBest/AnyApp/actions/runs/51715130921): **cancelled**; branch inventory remains owner-controlled.

No NuGet package was published, `master` was not changed, and no branch was deleted.


## Grand Hall authored-source projection checkpoint — 2026-12-26

The History Museum now supplies `GrandHallSpatialLayout` from its canonical `GrandHallDefinition`. The layout owns stable object/content keys, dimensions, local-metre transforms, scene identity, revision, and the canonical right-handed Y-up coordinate frame. It remains an authored placement schedule—not a renderer scene graph, geometry package, material library, or GPU resource set.

AnyApp consumes that source in two narrow ways:

- `HistoryMuseumHostLayout.CreateRoomConstraint(definition, spatialLayout, visitorHalfExtent)` derives podium collision footprints from the Experience-owned placements. It no longer maintains a second set of podium anchors. A regression test moves an authored podium and verifies the host collision boundary follows it; an incomplete podium schedule is rejected.
- `HistoryMuseumRenderSceneAdapter.Create(...)` projects every authored placement into a Renderer `RenderSceneSnapshot`. It requires exact coverage of all authored `ContentKey` and `ObjectKey` values, valid host-resolved geometry/material IDs, unique stable entity identities, and resource revisions no newer than the scene revision. It preserves the authored coordinate frame and placement transforms. Missing, extra, duplicate, or invalid bindings fail closed.

The adapter deliberately does **not** translate a `ContentKey` into a made-up resource ID. The binding dictionaries are explicit host inputs. Current tests use controlled fixture bindings to verify projection and rejection behavior; they do not establish that production mesh/material assets have been authored, published, retrieved, or resolved. Likewise, the Visualize `RendererFrameAdapter` maps Renderer IDs into Visualize IDs but does not create resource content. A real Visualize resource provider/catalog must still be populated from verified source assets before a backend can render the Grand Hall.

This advances the boundary from “authored placements are only collision metadata” to “the same authored placements can produce a validated Renderer snapshot.” It does **not** yet connect that snapshot to the live `FirstPersonObserverSnapshot` → `ObserverRepresentationPipeline` → refresh-ticket → Visualize preparation/publication path. The native proof view still uses its fixed synthetic diagnostic field, and no playable Grand Hall is claimed.

Next vertical slice: establish the real, immutable source identity for the published Experience; resolve each authored content key to verified geometry/material content (or reject the scene); produce the source-provenanced Renderer snapshot; then connect it to the existing observer policy and refresh lifecycle. Keep the Experience manifest v1 unchanged and do not add a parallel asset registry.
