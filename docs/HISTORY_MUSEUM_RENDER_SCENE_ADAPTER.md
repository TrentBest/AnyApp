# History Museum → Renderer Scene Projection

HistoryMuseumRenderSceneAdapter is the first host-side projection seam between the Experience-authored Grand Hall placement schedule and Renderer-owned scene input.

## Ownership

- **Experiences** owns the Grand Hall scene identity, revision, coordinate frame, spatial unit, object keys, logical content keys, semantic element kinds, and authored placements.
- **AnyApp** owns the host-side binding of each authored object key to a stable RenderEntityId, and each logical content key to already-resolved geometry/material resource identities and draw ranges.
- **Renderer** owns RenderSceneSnapshot, its resource catalog validation, observer-relative representation policy, and frame creation.
- **Visualize** remains responsible for accepted-frame resource manifestation and presentation. This adapter does not create GPU resources or Visualize identifiers.

## Contract

HistoryMuseumRenderSceneAdapter.Create requires two exact maps:

1. ObjectKey → HistoryMuseumRenderEntityIdentity
2. ContentKey → HistoryMuseumRenderResourceBinding

Both maps must cover the authored schedule exactly. Missing or extra keys fail closed. Object identities must be valid and unique. Content bindings must contain valid geometry/material IDs, explicit draw ranges, representation, and resource source revisions. A resource ID cannot be reused with a conflicting kind or source revision.

The adapter preserves the Experience scene identity, revision, coordinate frame, and unit. Each authored placement becomes one Renderer scene entity. Its transform is composed as scale × Y-axis yaw rotation × translation using System.Numerics row-vector conventions. Geometry and material IDs are never inferred from ContentKey.

## Deliberate limits

This is a contract bridge, not yet a playable museum scene. The current Grand Hall content keys are logical references; the adapter does not claim that corresponding mesh/material assets have been authored, packaged, or published. The host must supply real resource bindings before a snapshot can be produced. The current diagnostic proof view is not silently switched to synthetic or placeholder geometry.

The next vertical slice is to resolve actual Grand Hall assets through the Workshop resource pipeline, publish the resulting immutable snapshot through the existing Renderer observer/refresh gates, and then let Visualize manifest accepted resources. GUI world-surface placement and action authorization remain separate host responsibilities.
