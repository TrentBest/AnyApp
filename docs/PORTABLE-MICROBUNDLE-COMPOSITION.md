# Portable MicroBundle composition in AnyApp

AnyApp's repository-source runtime has an explicit entry point for composing portable, digest-pinned MicroBundle roots:

`AnyAppRuntime.ComposePortableAsync(...)`

This is a host adapter over the existing MicroBundle Repository and FSM_COS contracts. It does not define a second repository protocol, slot allocator, or composition engine.

## Identity and resolution

Each root is a `PortableMicroBundleReference` containing:

- a canonical ontology identity;
- an exact version;
- an exact SHA-256 content pin.

Before repository access, AnyApp rejects an empty root set, digestless roots, and duplicate ontology roots. It then asks `RestPortableMicroBundleCatalog` to preload the complete dependency closure through the Repository REST adapter and assembly artifact materializer.

The portable identity deliberately does not contain a Domain-owned numeric bundle ID. After materialization, AnyApp obtains the explicit platform-to-Domain binding from the catalog and verifies that each requested root's version and verified digest match. Only then does it construct the FSM_COS `RuntimeManifest` from the resolved Domain IDs.

The platform slot index is backed by a caller-supplied filesystem root. That location is platform-local state and must remain stable for the lifetime of the platform installation.

## Persistent slot allocation

The current Repository portable catalog validates and stages the complete portable closure before calling FSM_COS `PlatformMicroBundleSlotIndex.ResolveOrAssignMany` once with the staged ontology set.

The slot index reserves the batch in one durable compare-and-swap snapshot, with deterministic ordinal ontology ordering. This avoids persisting a prefix of new slots when validation or cancellation occurs before reservation. If cancellation arrives after the batch reservation but before the in-memory catalog binding set is published, the complete stable batch may remain reserved; it is not a partially persisted prefix.

This is an upstream Repository/FSM_COS responsibility, not an AnyApp-owned allocator. See [MicroBundleRepository #24](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/issues/24). The batch reservation does **not** establish a cross-repository transaction spanning preload, host activation, and arbitrary MicroBundle load callbacks.

## Activation boundary

The resulting runtime manifest and complete binding set are passed to FSM_COS. FSM_COS performs its closure projection check before invoking MicroBundle load callbacks. AnyApp returns the resulting `RuntimeAssembly`; it does not reinterpret the closure or execute a second scheduler.

The assembly materializer verifies the exact portable version and SHA-256 pin, the artifact bytes, and the materialized bundle's ontology/version and runtime descriptor identity. A digest proves byte integrity, not code safety: assembly materialization loads code into the host process. This path must therefore be restricted to trusted publishers and must not be described as a sandbox or isolation boundary.

Portable dependency configuration is a separate payload from artifact identity. The Domain contract exposes it as `ReadOnlyMemory<byte>`, which is a read-only view and does not guarantee immutable backing storage. A host that needs a stable snapshot must copy the bytes at its trust boundary. Published resolved configuration should include deterministic defaults and arbitration decisions while excluding host-specific settings and secrets.

## Experience manifest boundary

The portable entry point above is currently a separate host API. It is **not yet the serialized portable Experience publication path**.

The existing `ExperienceManifest` and `AnyAppRuntime.ComposeAsync(ExperienceManifest, ...)` remain numeric-ID based:

- composition roots use `ExperienceBundleRequest.BundleId`;
- artifact and resolved-configuration catalogues use `ulong BundleId`;
- the resolved load order and dependency edges use numeric Domain bundle IDs;
- `ExperiencePublisher` publishes that numeric-ID format;
- the ordinary repository-backed Experience path continues through `RepositoryMicroBundleCatalog`.

The portable path instead accepts canonical ontology + exact version + SHA-256 roots, resolves the full portable dependency closure, and obtains numeric Domain IDs only after materialization and explicit platform binding. Do not describe the two paths as one integrated manifest flow until a portable Experience representation is serialized, validated, published, and routed through this entry point.

The additive integration is tracked by [AnyApp #65](https://github.com/TrentBest/AnyApp/issues/65). The intended shape is a portable publication model alongside the existing numeric compatibility model—not a second repository catalog, slot allocator, or FSM_COS scheduler. Repository storage handles and FSM_COS platform-local slots must never become serialized portable identities.

## Current evidence

The exact source commit [`bfc99658fdde63269126b7f89a8a1e422915d09c`](https://github.com/TrentBest/AnyApp/commit/bfc99658fdde63269126b7f89a8a1e422915d09c) passed the .NET build and test workflow, including the Windows x64 self-contained publish. The matching Pages workflow built and packaged the exact-revision artifact with provenance and checksum; its deployment gate was skipped. The CiAi evidence observer passed. The Sith Policy workflow failed because the repository still has the additional `work/anyapp-live-branch-audit` branch associated with draft PR #71. That branch and PR remain untouched for owner-controlled cleanup.

The portable-composition tests do not yet establish a positive repository-backed portable closure and activation proof. A green overall .NET suite must not be presented as that specific acceptance evidence.

## Remaining acceptance work

- Add a serialized portable Experience representation with strict schema/version validation, canonical ontology roots, exact version and digest pins, and explicit portable configuration snapshots. Preserve the existing numeric manifest format for compatibility.
- Add a portable publication adapter that delegates artifact storage and closure semantics to Repository-owned contracts; do not serialize Repository addresses or platform slot numbers.
- Add a deterministic repository-backed fixture proving successful materialization, binding projection, and FSM_COS activation.
- Add failure fixtures for missing artifacts, digest mismatch, dependency-closure mismatch, and invalid materialized bundles; assert that no load callback runs before closure validation succeeds.
- Exercise the returned `RuntimeAssembly` through the separately owned FSM_Execution handoff (tracked by [AnyApp #46](https://github.com/TrentBest/AnyApp/issues/46)).
- Prove a real Renderer frame reaches the Visualize CPU/SVG backend. Keep this evidence separate from any GPU-compute claim.
- Keep StoryBuilder composition-package dispatch separate from `ExperienceManifest`; the package adapter and portable MicroBundle path are related host boundaries, not interchangeable payload formats.

No release, package publication, signing, or deployment is implied by this source-mode implementation.
