# Canonical Experiences → AnyApp portable launch path

This note records the implemented integration seam on `development`. It is deliberately narrower than a claim that every AnyApp host already launches canonical Experiences end to end.

## Current path

1. Parse the Experiences-owned schema-v1 document with `CanonicalExperiencePublicationAdapter.Parse`.
2. Call `ResolvePortableProjection(runtimeId, providers, catalog)`. This delegates required semantic capability selection and dependency-closure validation to `Experiences.Contracts.ExperienceManifestResolver`.
3. The returned `CanonicalExperiencePortableProjection` contains:
   - an AnyApp `PortableExperienceManifest` with the canonical Experience ID/version, host-local runtime ID, and content-pinned portable roots;
   - the selected capability-provider records;
   - the resolver's dependency-first immutable artifact identities as in-memory evidence.
4. Store the portable document with `PortableExperienceRepositoryClient.StoreAsync(projection.PortableManifest)`. This uploads immutable bytes and returns an `ExperienceArtifactAddress`; it does not move the publication pointer.
5. Publish that address explicitly with `PortableExperienceRepositoryClient.PublishAsync(address)`.
6. A host can read the current portable publication with `ReadPublishedAsync(experienceId)`, or ask `ComposePublishedAsync` to read it and pass the portable roots through `AnyAppRuntime.ComposePortableAsync`.
7. AnyApp's portable runtime path materializes the digest-pinned Repository closure, obtains the platform-to-Domain binding set from that same preload, and composes through FSM_COS. Platform-local slots and runtime IDs remain host-local.

The store and publish calls are intentionally separate. A host should publish only after its own policy has authorized that publication transition.

## Ownership

- **Experiences Contracts** owns canonical manifest validation, semantic capability selection, and resolver closure validation.
- **AnyApp** owns the portable launch document and host runtime identity.
- **MicroBundleRepository** owns immutable artifact transport and retrieval.
- **FSM_COS** owns platform-local binding and composition.
- **Renderer / Visualize / domain Experiences** own presentation and execution evidence.

StoryBuilder's authored projection is not an Experiences canonical publication manifest. Its GUID experience/revision identity must first be resolved through the explicit mapping contract in Experiences issue [#94](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/94); no GUID-to-numeric-ID conversion or latest-revision fallback is implied here.

## Explicitly not yet proven

- The resolver's capability-selection and ordered-closure evidence is retained in the returned projection object, but the current portable schema serializes roots, not a separate signed resolver report or a persisted full closure plan. Repository/FSM_COS still perform their own artifact retrieval and closure materialization at launch.
- `ExperienceStartupCoordinator` and `LastManifestStore` currently operate on AnyApp's older `ExperienceManifest` model. They have not yet been adapted to reconcile `PortableExperienceManifest` publications. The portable repository client exposes a separate read/compose path.
- This adapter path does not prove a browser/WebApp/MyVR host, a deployed live runtime, or a successful real Repository service session. Those require host-level integration tests.
- Pages is a static host preview and does not, by itself, prove portable runtime activation.

## Validation boundary

The resolver-backed projection and its tests passed the exact-head AnyApp .NET workflow at commit `e40695875f409b97d4027c2dbb46b8347a54f07b`. CiAi AnyApp Evidence also passed for that exact commit. The Pages workflow for that commit was cancelled before jobs were created; no deployment is claimed. Sith Policy identified an extra `work/anyapp-live-branch-audit` branch; it was left untouched.

NuGet remains frozen, and `master` remains untouched.
