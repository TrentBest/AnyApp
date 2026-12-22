# Portable Experience startup and resume

`PortableExperienceStartupCoordinator` is the portable publication path's startup decision policy. It is additive: the older `ExperienceStartupCoordinator` and `LastManifestStore` continue to serve the legacy host-specific `ExperienceManifest` model.

## Reconciliation

1. Load one `PortableExperienceStartupSnapshot` from `IPortableExperienceStartupStore`. The snapshot pairs the exact Repository `ExperienceArtifactAddress` with the exact manifest bytes.
2. Validate the address, SHA-256, portable schema, Experience ID, and version before trusting cached bytes.
3. Ask Repository for the current publication address.
4. If it matches the validated cached address, return the cached manifest as current.
5. If it differs, read bytes by that exact immutable address, validate the returned bytes against its content hash and identity, then save a new snapshot.
6. If current publication lookup is unavailable, return a valid cache as stale/unverified. Never label it fresh. If no valid cache exists, return Browse.

The `readExactAsync` callback returns raw bytes rather than a parsed model so the coordinator verifies the exact content-addressed payload, not a reserialization.

## Atomic storage boundary

`IPortableExperienceStartupStore.SaveAsync` is explicitly a whole-generation operation. A concrete store must commit the address and bytes atomically (for example, write a complete generation to a temporary location and atomically replace one generation pointer). A torn generation must never be returned from `LoadAsync`. `FilePortableExperienceStartupStore` now provides the concrete file-backed implementation: it writes one envelope containing address plus Base64 exact bytes to a temporary file in the same directory, flushes, then atomically replaces the generation file. Tests cover round-trip and mismatched/torn envelope rejection. The coordinator still revalidates the digest and identity after load.

## Composition and offline boundary

The caller must pass `decision.Manifest` directly to `AnyAppRuntime.ComposePortableAsync` when it elects to launch. It must not perform a second current-publication lookup between decision and composition, because that would discard the selected immutable identity.

A cached manifest is not an offline runtime. This coordinator does not prove that the referenced MicroBundle closure is locally materialized, reusable, or digest-verified. Offline composition remains blocked until Repository/FSM_COS expose and verify that closure-availability contract.

## Ownership

- Repository owns immutable artifact storage, publication pointers, and artifact byte verification.
- AnyApp owns its portable manifest codec, startup decision, host cache boundary, and selected-manifest handoff.
- FSM_COS owns platform slot materialization and composition.
- The cache implementation owns atomic persistence; this interface does not pretend to implement it.

No NuGet publication, `master` change, branch cleanup, or host-runtime activation is part of this contract.