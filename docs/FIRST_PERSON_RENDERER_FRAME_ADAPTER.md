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
