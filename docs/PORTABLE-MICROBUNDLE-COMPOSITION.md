# Portable MicroBundle composition in AnyApp

AnyApp's source-mode runtime now has an explicit entry point for composing portable, digest-pinned MicroBundle roots:

`AnyAppRuntime.ComposePortableAsync(...)`

This is a host adapter over the existing MicroBundle Repository and FSM_COS contracts. It does not define a second repository protocol or a second composition engine.

## Identity and resolution

Each root is a `PortableMicroBundleReference` containing:

- a canonical ontology identity;
- an exact version;
- an exact SHA-256 content pin.

Before repository access, AnyApp rejects an empty root set, digestless roots, and duplicate ontology roots. It then asks `RestPortableMicroBundleCatalog` to preload the complete dependency closure through the Repository REST adapter and assembly artifact materializer.

The portable identity deliberately does not contain a Domain-owned numeric bundle ID. After materialization, AnyApp obtains the explicit platform-to-Domain binding from the catalog and verifies that the binding's version and verified digest match the requested root. Only then does it construct the FSM_COS `RuntimeManifest` from the resolved Domain IDs.

The platform slot index is backed by a caller-supplied filesystem root. That location is platform-local state and must remain stable for the lifetime of the platform installation.

## Activation boundary

The resulting manifest and complete binding set are passed to FSM_COS. FSM_COS performs its closure projection check before invoking MicroBundle load callbacks. AnyApp returns the resulting `RuntimeAssembly`; it does not reinterpret the closure or execute a second scheduler.

## Experience manifest boundary

The portable entry point above is currently a separate host API. It is **not yet the serialized portable Experience publication path**.

The existing `ExperienceManifest` and `AnyAppRuntime.ComposeAsync(ExperienceManifest, ...)` remain numeric-ID based:

- composition roots use `ExperienceBundleRequest.BundleId`;
- artifact and resolved-configuration catalogues use `ulong BundleId`;
- the resolved load order and dependency edges use numeric Domain bundle IDs;
- the ordinary repository-backed Experience path continues through `RepositoryMicroBundleCatalog`.

The portable path instead accepts canonical ontology + exact version + SHA-256 roots, resolves the full portable dependency closure, and obtains the numeric Domain IDs only after materialization and explicit platform binding. Do not describe the two paths as one integrated manifest flow until a portable Experience representation is serialized, validated, and routed through this entry point.

The additive integration is tracked by [AnyApp #65](https://github.com/TrentBest/AnyApp/issues/65). The intended shape is a portable publication model alongside the existing numeric legacy model—not a second repository catalog, slot allocator, or FSM_COS scheduler.

## Current evidence

On 2026-12-07, the exact source commit [`9bc244c43507df27b8aa71196110dd57e6531442`](https://github.com/TrentBest/AnyApp/commit/9bc244c43507df27b8aa71196110dd57e6531442) passed [Windows .NET workflow 47937606739](https://github.com/TrentBest/AnyApp/actions/runs/47937606739):

- source dependency graph restored and built;
- AnyApp built in repository-source mode;
- **115/115 tests passed**;
- Windows x64 self-contained single-file publish completed;
- measured `AnyApp.exe`: **175,060,673 bytes (166.95 MiB)**; publish directory: **176,587,343 bytes (168.41 MiB)**.

The executable measurement is evidence, not a release-size acceptance decision. It is larger than the 134.70 MB measurement from the preceding documented run; investigate this delta under [AnyApp #42](https://github.com/TrentBest/AnyApp/issues/42).

The portable-composition tests still prove only that digestless roots and duplicate roots are rejected before repository access; the 115/115 total includes the rest of the AnyApp suite and is not a positive portable-closure count. The CI job did not check out the optional private `The` repository, so its separate 2111 integration test was skipped. This run is not yet a positive live-repository portable closure test.

## Remaining acceptance work

- Add a deterministic repository-backed integration fixture that returns a valid pinned closure and proves successful materialization, binding projection, and FSM_COS activation.
- Add failure fixtures for missing artifacts, digest mismatch, dependency-closure mismatch, and invalid materialized bundles; assert that no load callback runs before closure validation succeeds.
- Exercise the returned `RuntimeAssembly` through the separately owned FSM_Execution handoff (tracked by [AnyApp #46](https://github.com/TrentBest/AnyApp/issues/46)).
- Keep StoryBuilder composition-package dispatch separate from `ExperienceManifest`; the package adapter and the portable MicroBundle path are related host boundaries, not interchangeable payload formats.

No release, package publication, signing, or deployment is implied by this source-mode implementation.


## Persistent slot-allocation limitation

The current FSM_COS slot-index API provides `ResolveOrAssignMany`, which reserves a complete ontology set through one durable compare-and-swap snapshot write. The current Repository portable catalog still calls `ResolveOrAssign` once per ontology after closure validation. The catalog does not publish its in-memory binding set until all entries are staged, but a cancellation or storage failure between those individual writes can leave a prefix of new platform-local slots persisted.

This is an upstream catalog-consumer correction, not an AnyApp-owned allocator. It is tracked in [MicroBundleRepository #24](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/issues/24), with the source finding recorded by the AnyApp consumer audit. The intended correction is one `ResolveOrAssignMany` call after complete closure/dependency validation, followed by construction of the final binding set from that single returned snapshot. AnyApp will consume the corrected owner implementation rather than fork slot persistence.

Until that correction and the positive repository-backed fixture are verified, describe portable composition as a source-mode capability with a validated implementation path and an outstanding end-to-end proof—not as a fully proven Renderer → Visualize Experience publication flow.
