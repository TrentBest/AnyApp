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

The portable identity deliberately does not contain a Domain-owned numeric bundle ID. After materialization, AnyApp obtains the explicit platform-to-Domain binding from the catalog and verifies that each requested root's version and verified digest match. AnyApp passes the original portable roots and complete binding set to FSM_COS through `PortableRuntimeManifest` and `IPortableFsmCos.ExecutePortable`. FSM_COS performs the ontology-to-Domain-ID projection internally; AnyApp does not manufacture numeric composition roots.

The platform slot index is backed by a caller-supplied filesystem root. That location is platform-local state and must remain stable for the lifetime of the platform installation.

## Persistent slot allocation

The current Repository portable catalog validates and stages the complete portable closure before calling FSM_COS `PlatformMicroBundleSlotIndex.ResolveOrAssignMany` once with the staged ontology set.

The slot index reserves the batch in one durable compare-and-swap snapshot, with deterministic ordinal ontology ordering. This avoids persisting a prefix of new slots when validation or cancellation occurs before reservation. If cancellation arrives after the batch reservation but before the in-memory catalog binding set is published, the complete stable batch may remain reserved; it is not a partially persisted prefix.

This is an upstream Repository/FSM_COS responsibility, not an AnyApp-owned allocator. See [MicroBundleRepository #24](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/issues/24). The batch reservation does **not** establish a cross-repository transaction spanning preload, host activation, and arbitrary MicroBundle load callbacks.

## Activation boundary

The `PortableRuntimeManifest` and complete binding set are passed to `IPortableFsmCos.ExecutePortable`. FSM_COS maps the portable roots through the explicit bindings, projects them into its existing numeric compatibility kernel internally, and validates the complete portable dependency projection before invoking MicroBundle load callbacks. AnyApp returns the resulting `RuntimeAssembly`; it does not manufacture numeric roots, reinterpret the closure, or execute a second scheduler.

The assembly materializer verifies the exact portable version and SHA-256 pin, the artifact bytes, and the materialized bundle's ontology/version and runtime descriptor identity. A digest proves byte integrity, not code safety: assembly materialization loads code into the host process. This path must therefore be restricted to trusted publishers and must not be described as a sandbox or isolation boundary.

Portable dependency configuration is a separate payload from artifact identity. The Domain contract exposes it as `ReadOnlyMemory<byte>`, which is a read-only view and does not guarantee immutable backing storage. The portable Experience snapshot factory copies those bytes at the authoring boundary and pins them with SHA-256. During composition, `PortableExperienceConfigurationSource` validates each snapshot again, resolves its ontology through the exact `PlatformMicroBundleDomainBindingSet` returned by the same closure preload, requires exact bundle-version parity and closure membership, then keys a private byte copy by the binding's Domain ID and version. The source is scoped to the manifest runtime ID. An explicit host-local fallback is consulted only for identities without a portable snapshot; a mismatched runtime never falls through. Published resolved configuration should include deterministic defaults and arbitration decisions while excluding host-specific settings and secrets.

## Experience manifest boundary

The portable entry point is now connected to a serialized, Repository-backed portable Experience publication path through `PortableExperienceRepositoryClient`. It remains deliberately separate from the legacy numeric-ID `ExperienceManifest` compatibility path.

The existing `ExperienceManifest` and `AnyAppRuntime.ComposeAsync(ExperienceManifest, ...)` remain numeric-ID based:

- composition roots use `ExperienceBundleRequest.BundleId`;
- artifact and resolved-configuration catalogues use `ulong BundleId`;
- the resolved load order and dependency edges use numeric Domain bundle IDs;
- `ExperiencePublisher` publishes that numeric-ID format;
- the ordinary repository-backed Experience path continues through `RepositoryMicroBundleCatalog`.

The portable path accepts canonical ontology + exact version + SHA-256 roots, resolves the full portable dependency closure, and obtains numeric Domain IDs only after materialization and explicit platform binding. The two manifest formats are now separate supported flows; the portable document does not reinterpret or silently convert the numeric compatibility manifest.

### Portable Experience document — schema v1

AnyApp now has an additive, host-owned `PortableExperienceManifest` document for the portable publication path. Its schema-v1 payload contains only:

- Experience identifier, exact Experience version, and runtime identifier;
- ordered composition roots, each expressed as canonical ontology + exact MicroBundle version + lowercase SHA-256.

The document codec validates non-zero Experience/runtime identities, a safe exact Experience version, at least one root, canonical portable identities, mandatory content pins, and unique root ontologies. Parsing rejects unsupported schema versions and unknown JSON properties. Serialization validates before producing compact UTF-8 JSON, and parse/serialize round-tripping preserves the authored root order and bytes.

The document converts to `PortableMicroBundleReference` values only after validation. Optional resolved configuration snapshots carry canonical ontology, exact bundle version, canonical Base64 configuration bytes, and lowercase SHA-256. The snapshot factory copies source memory before encoding; validation decodes, enforces the 64 MiB limit, checks canonical Base64, recomputes SHA-256, and rejects duplicate configuration ontologies. `AnyAppRuntime.ComposePortableAsync(PortableExperienceManifest, ...)` now routes these snapshots through the binding-backed, runtime-scoped configuration source after Repository closure materialization. These are resolved deterministic bytes, not host-specific configuration paths, credentials, secrets, or arbitration recipes. The document deliberately does not serialize Repository artifact addresses, Repository-local handles, platform slots, or Domain numeric bundle IDs. The portable manifest-to-runtime configuration adapter and `PortableExperienceRepositoryClient` publisher/reader adapter are implemented. The latter serializes and validates the host-owned document, uploads immutable bytes through `RestExperiencePublisher`, verifies Repository readback, and exposes publication-pointer movement as a separate explicit operation. Reads verify the artifact hash through Repository, parse the portable document, and require its Experience ID/version to match the artifact address. `ComposePublishedAsync` then routes the validated document into `AnyAppRuntime.ComposePortableAsync`.

### Verified Repository publication seam

The Repository already owns a separate immutable Experience-artifact contract:

- Core `IExperienceRepository` stores and retrieves opaque `ExperienceArtifact` bytes by `ExperienceArtifactAddress`.
- Core `IExperienceCatalog` owns the mutable current-publication pointer.
- REST `RestExperiencePublisher` uploads opaque bytes, reads the artifact back, and verifies exact-byte equality. Its explicit `PublishAsync` operation moves the pointer and verifies pointer readback.
- REST `RestExperienceClient` retrieves the published address and immutable bytes; `ExperienceArtifact` construction recomputes SHA-256.

The Repository does not parse or validate an AnyApp manifest. AnyApp owns the portable manifest schema, deterministic serialization, strict validation, and the adapter that turns validated portable roots into `ComposePortableAsync` input. `PortableExperienceRepositoryClient` is that host adapter. The Repository REST publisher is the transport/storage seam for those serialized bytes—not a manifest serializer, dependency resolver, or composition engine. See the Repository [Core artifact contract](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/blob/development/src/Core/TheSingularityWorkshop.MicroBundleRepository.Core/IExperienceRepository.cs), [publication catalog](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/blob/development/src/Core/TheSingularityWorkshop.MicroBundleRepository.Core/IExperienceCatalog.cs), [REST publisher](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/blob/development/src/REST/TheSingularityWorkshop.MicroBundleRepository.Rest/RestExperiencePublisher.cs), and [REST reader](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleRepository/blob/development/src/REST/TheSingularityWorkshop.MicroBundleRepository.Rest/RestExperienceClient.cs).

The Experience artifact address uses an Experience identifier, exact version, and SHA-256. That Experience identifier is distinct from every MicroBundle ontology identity, Repository-local MicroBundle storage handle, and FSM_COS platform slot. Portable MicroBundle roots inside the manifest must remain ontology/version/digest tuples.

Repository publication is deliberately two operations: upload the immutable artifact, then explicitly move the mutable publication pointer. The current publication catalog is last-write-wins for concurrent authorized publishers and does not expose compare-and-swap conflict detection. Readback verification proves the observed bytes/pointer; it is not a cross-service transaction or a concurrency lock. Failed publication may leave harmless immutable bytes without a live pointer. The publisher credential is host configuration/secret material and must never be serialized into the Experience.

This gives the additive implementation a grounded division of labor:

1. AnyApp defines and validates the portable Experience document.
2. Repository stores and verifies its immutable serialized bytes.
3. AnyApp reads the document, validates it again, and passes its portable roots to `ComposePortableAsync`.
4. Repository/FSM_COS resolve and materialize the portable MicroBundle closure; FSM_COS validates the complete binding projection before activation.

The additive integration is tracked by [AnyApp #65](https://github.com/TrentBest/AnyApp/issues/65). The intended shape is a portable publication model alongside the existing numeric compatibility model—not a second repository catalog, slot allocator, or FSM_COS scheduler. Repository storage handles and FSM_COS platform-local slots must never become serialized portable identities.

### Portable Experience Repository adapter

`PortableExperienceRepositoryClient` is the AnyApp-owned bridge between the portable document and Repository's existing Experience artifact contracts:

1. `StoreAsync(document)` validates and serializes the portable schema, computes the lowercase SHA-256, uploads an immutable `ExperienceArtifact`, and relies on `RestExperiencePublisher.PutAsync` to read back and compare the exact bytes. It does not change the publication pointer.
2. `PublishAsync(address)` first retrieves and validates the stored document, checks that its Experience ID/version match the address, then explicitly moves the pointer through `RestExperiencePublisher.PublishAsync` and verifies pointer readback.
3. `ReadAsync(address)` and `ReadPublishedAsync(id)` retrieve immutable bytes, verify the content hash in the Repository client, parse/validate the portable schema, and check the document/address identity.
4. `ComposePublishedAsync` reads the current publication and hands the validated document to `AnyAppRuntime.ComposePortableAsync`. Repository publisher credentials are constructor-only host configuration and are never part of the portable document.

The split is deliberate: storing bytes does not publish them, and publishing a pointer does not mutate the immutable artifact. Repository publication remains last-write-wins; readback is verification, not a compare-and-swap or cross-service transaction.

## Current evidence

The prior exact-head source checkpoint passed .NET build/tests, Windows x64 self-contained publish, CiAi evidence validation, and Pages artifact assembly/contract validation; the Pages deployment gate was skipped. The matching Sith Policy job failed because the repository still has the additional `work/anyapp-live-branch-audit` branch associated with draft PR #71. Subsequent portable configuration and Repository-adapter commits must be evaluated on their own exact-head workflow evidence; do not transfer earlier results to a later revision.

The portable-composition tests do not yet establish a positive repository-backed portable closure and activation proof. A green overall .NET suite must not be presented as that specific acceptance evidence.

## Remaining acceptance work

- Add an end-to-end fixture proving portable Experience publication/readback, Repository closure materialization, binding projection, resolved configuration delivery, and FSM_COS activation in one deterministic run. Adapter lifecycle tests now cover immutable storage, explicit pointer movement, readback, and document/address identity rejection; keep the numeric manifest format intact for compatibility.
- Add a deterministic repository-backed fixture proving successful portable manifest storage/readback, closure materialization, binding projection, and FSM_COS activation.
- Add failure fixtures for missing artifacts, digest mismatch, dependency-closure mismatch, and invalid materialized bundles; assert that no load callback runs before closure validation succeeds.
- Exercise the returned `RuntimeAssembly` through the separately owned FSM_Execution handoff (tracked by [AnyApp #46](https://github.com/TrentBest/AnyApp/issues/46)).
- Prove a real Renderer frame reaches the Visualize CPU/SVG backend. Keep this evidence separate from any GPU-compute claim.
- Keep StoryBuilder composition-package dispatch separate from `ExperienceManifest`; the package adapter and portable MicroBundle path are related host boundaries, not interchangeable payload formats.

No release, package publication, signing, or deployment is implied by this source-mode implementation.


## Canonical Experiences manifest adapter

The source-mode host now accepts `TheSingularityWorkshop.Experiences.Contracts.ExperienceManifest` directly through `AnyAppRuntime.ComposePortableAsync(experience, runtimeId, ...)`. Experiences owns the portable manifest schema and semantic requirements; AnyApp supplies a host runtime/session ID separately, projects the canonical ontology + exact version + SHA-256 artifact roots in the same stable ordering as `ToCanonicalJson()`, then reuses the existing Repository closure/materialization and FSM_COS binding path. The host does not translate numeric IDs, repository handles, or platform slots into the authored manifest. The host-owned `PortableExperienceManifest` remains a separate compatibility/request envelope; it is not the canonical cross-host Experience manifest.


### Semantic requirement negotiation — not yet complete

The canonical adapter currently projects and composes the manifest's immutable `Artifacts` roots. It validates the manifest's `Requirements` schema through `ExperienceManifest.Validate()`, but it does **not yet** resolve those semantic requirements against the selected artifact/provider catalogue and each host's declared capability set. A successful root composition therefore does not prove every semantic requirement was selected or satisfied. The next integration slice must reuse Experiences.Contracts' provider/requirement resolver and the host's explicit capability declaration, preserve required versus optional semantics, and fail closed when a required capability has no unique compatible provider. This is coordinated with [Experiences #27](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/27) and [AnyApp #65](https://github.com/TrentBest/AnyApp/issues/65); do not invent a second provider registry or silently ignore required requirements.
