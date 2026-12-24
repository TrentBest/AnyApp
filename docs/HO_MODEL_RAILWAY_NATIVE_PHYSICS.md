# HO model railway: native Physics host adapter

## What is implemented

AnyApp source-mode builds now include `HoElectricTrainPhysicsSession`, a host-owned adapter over the Physics repository's `HoElectricTrainStepper`.

The adapter:

- accepts only a validated locomotive definition, immutable consist, track-environment provider, fixed timestep, and bounded controller commands;
- samples local grade, track voltage, and current limit at the train's current Physics-integrated route distance;
- advances exactly one fixed step through the Physics-owned solver;
- exposes the authoritative train state and full force/power/adhesion/slip observation;
- never accepts a spline, render transform, target position, or externally assigned speed.

The track environment owns topology and local condition lookup. A separate presentation path may sample track geometry using the Physics-calculated distance. The geometry must not drive or correct the train's physical state.

## Ownership

- **Experiences** owns the authored table, track-piece identities/connectivity, locomotive and car selection, controller UI, and the route-coordinate-to-world-pose presentation mapping.
- **Physics** owns longitudinal motion, motor/traction/power calculations, grade and rolling resistance, adhesion, wheel slip, and the calculated state.
- **AnyApp** owns this native host adapter and the fixed-step invocation boundary.
- **Renderer / Visualize** present calculated state only.
- **FSM_COS** composes capabilities; it is not a substitute for the physics integrator.

## Current integration boundary

This is a native AnyApp source-mode integration seam with deterministic adapter tests. It does **not** mean the current browser/GitHub Pages Model Railway controller invokes the C# solver. That browser controller remains kinematic until its runtime is connected to a host that actually calls this adapter and returns authoritative step observations.

Do not add a second JavaScript implementation of the HO equations to make the browser preview appear physics-driven. The next cross-host task is a typed, versioned request/observation bridge between the Experiences playback loop and a host that can invoke the C# Physics assembly. Browser-only Pages must clearly label any kinematic fallback until that bridge exists.

## Fixed-step use

A host loop should accumulate elapsed wall-clock time and call `AdvanceOneStep()` once per configured fixed interval. It must not pass variable frame delta into the solver, and must not skip or duplicate logical step indices. The adapter deliberately exposes one step rather than owning a second scheduler.

## Model maturity and deferred mechanics

The Physics v1 locomotive profile remains illustrative, not fitted to a manufacturer's HO locomotive. The current solver is longitudinal with one equivalent driven-wheel set and aggregated passive-car resistance. Per-car rigid bodies, wheelsets/bogies, couplers, lateral wheel-rail contact, derailment, collisions, impact response, and permanent deformation remain tracked in [Physics issue #89](https://github.com/TrentBest/TheSingularityWorkshop.Physics/issues/89).

## Verification

The AnyApp test project includes adapter tests for:

- fixed-step advancement and track sampling at integrated distance;
- controller intent not mutating physical state;
- zero track power removing propulsion;
- uphill grade contributing resistance;
- invalid track conditions failing before state advancement.

The tests are source-mode only because the Physics project is intentionally consumed from the Workshop development source graph rather than a newly published NuGet package.
