# First-person host → Renderer frame adapter

**Branch:** `development`  
**Status:** source adapter and deterministic contract tests added; exact-head CI and Pages evidence must be checked before calling this integrated or deployed.

## Boundary

`FirstPersonHostController` remains the authority for native player position, yaw, pitch, input leases, focus, and observer revision. `FirstPersonObserverRenderFrameAdapter` converts one immutable `FirstPersonObserverSnapshot` into the observer-relative `RenderView` and attaches the exact source and observer provenance to a `RenderFrame`.

The adapter does not select or synthesize scene commands. The caller must pass the command list already selected by Renderer for the intended source/observer evaluation. It also does not invent a projection matrix: the manifestation host supplies the projection because clip-space conventions belong to the presentation backend.

## Coordinate convention

The host controller's movement convention is retained:

- yaw 0° faces world -Z;
- positive yaw rotates toward +X;
- positive pitch follows the WPF pointer's positive-Y look delta and therefore looks downward;
- pitch remains clamped to [-80°, +80°].

The adapter maps the host's double-precision position into Renderer `Vector3` only when each coordinate is finite and representable as a finite `float`. It builds a right-handed `Matrix4x4.CreateLookAt` view using world +Y as up.

## Provenance

Each produced frame carries:

- caller-supplied stable observer ID and the exact host snapshot revision;
- caller-supplied authoritative source ID, monotonic source revision, and optional opaque source revision token;
- the host snapshot's coordinate-frame name and spatial unit;
- the exact supplied selected-command sequence, snapshotted by `RenderFrame`.

The caller must obtain the source revision and selected commands from one coherent Renderer evaluation. This adapter does not manufacture a cross-domain generation token or prove that independently sampled source and observer data were coherent.

## Verification

`FirstPersonObserverRenderFrameAdapterTests` checks the host pose, yaw convention, source/observer provenance, coordinate metadata, rejection of non-finite host coordinates, and rejection of a missing backend projection.

This is a tested frame-construction boundary, not yet a complete live walkabout scene, collision/reachability system, Visualize backend execution, or GPU proof. The existing WPF diagnostic projection remains separately labelled.

## Native input → Renderer → Visualize proof view

The opt-in `--first-person-input-proof` entry point now opens `FirstPersonRendererVisualizeProofView` instead of the pose-only text panel.

For each accepted WPF input snapshot, the view:

1. receives the immutable host-owned observer snapshot from `WpfFirstPersonInputAdapter`;
2. runs the Renderer command reducer over the deterministic Renderer diagnostic field;
3. creates a perspective projection for the current native panel size and calls `FirstPersonObserverRenderFrameAdapter` with the exact observer revision and diagnostic source revision;
4. adapts that immutable Renderer frame through `RendererFrameAdapter.AdaptWithProvenance`;
5. routes the same observer/source/frame envelope to the native panel router; and
6. draws the adapted command positions in a CPU/WPF diagnostic projection.

The diagnostic field is a deterministic grid of Renderer entities, not a production world or a mesh-rich walkabout environment. The WPF drawing is not an `IVisualizerBackend` execution and does not establish GPU rendering, collision, interaction authorization, or resource-backed geometry/material submission. The separate CPU-side `FirstPersonRendererVisualizeSubmissionTests` continues to cover resource resolution, submission export, refresh acceptance, and stale-frame rejection.

### Native proof controls and lease behavior

- WASD / arrow keys move through the host controller.
- Hold the right mouse button and drag to look.
- Releasing the right mouse button ends pointer-look acquisition immediately; it is not necessary to press Escape.
- Focus loss, window deactivation, source cancellation/release, and shutdown invalidate outstanding input leases. A stale lease cannot continue applying navigation.
- This proof remains opt-in through `--first-person-input-proof`; it does not take over ordinary Experience input.

## Host movement constraints and first room collision proof

`FirstPersonHostController` accepts an optional `IFirstPersonMovementConstraint`.
The constraint receives the current horizontal position and the proposed position after
the shared movement-speed and diagonal-normalization policy. It returns the resolved
position before the authoritative observer revision is published. A non-finite result
is rejected. With no constraint supplied, existing unconstrained diagnostic behavior
is preserved.

`FirstPersonRoomConstraint` is the initial host-owned implementation for rectangular
walkable spaces. It:
- keeps the visitor footprint inside the room envelope;
- uses a conservative square horizontal footprint;
- resolves X then Z against rectangular obstacles, allowing wall sliding;
- rejects non-finite/empty room and obstacle bounds.

The tests exercise the 40 m × 28 m Grand Hall perimeter, podium-sized obstacles,
full-step tunnelling, and diagonal sweeps. Obstacle movement is resolved as an axis-aligned
sweep with wall sliding. This is deliberately a small deterministic collision boundary,
not a general Physics solver, floor/ceiling collision system, navmesh, or proof of
full room reachability. Door/transition behavior and vertical collision remain future work.
## Host spatial targeting of world-space GUI surfaces

`FirstPersonSpatialTargeting` casts the current host observer ray against explicit
`FirstPersonWorldTarget` axis-aligned volumes. Every target carries the exact coordinate-frame
and spatial-unit identity, surface ID, and semantic target ID. A mismatched frame or unit is
rejected rather than silently transformed. The nearest intersected target wins, subject to
the caller's maximum reach.

The ray follows the controller convention (yaw 0° faces -Z; positive yaw turns toward +X;
positive pitch looks downward). Tests cover nearest-target selection, yaw, maximum reach,
off-axis rejection, invalid bounds, and coordinate-frame mismatch.

A hit is not an authorization grant and does not itself dispatch GUI intent. The consuming
host still must validate the current GUI tree/surface revision, focus/capture lifecycle,
actual reachability, and capability authorization before issuing an action. The current
target volumes are host-supplied; the Experience adapter still needs to map podium placement
and live GUI panel geometry into these volumes.
