# StoryBuilder composition package host adapter

**Status:** source-mode validation adapter implemented and exact-head CI verified; not wired into the ordinary Experience launch path  
**Owner:** AnyApp host boundary; StoryBuilder remains authoritative for package format and restoration

## Contract

AnyApp accepts StoryBuilder's existing `CompositionPackageArtifact` containing the exact manifest, configuration, and content payloads. It does not copy or reinterpret StoryBuilder's binary format.

`AnyAppStoryBuilderCompositionPackageAdapter.Load` delegates to `CompositionPackageReader.ValidateAndRestore` with:
- the IDs actually registered in `AnyAppMicroBundleCatalog`;
- the host's explicitly supplied available-capability set (empty by default).

StoryBuilder's reader checks schema and artifact format versions, package/workspace identity agreement, content revision/output profile, the captured arbitration record identity, SHA-256 hashes, selected bundle/configuration consistency, dependency declarations, required bundle availability, required capabilities, and the restored workspace identity. It restores a session only after all validation succeeds.

AnyApp then checks each required bundle against the exact version registered in its catalog. A missing or mismatched required host bundle returns failure and no surface. Optional platform capabilities remain unavailable unless the host explicitly registers them; the default set is empty. This is intentional: AnyApp must not advertise GPU, audio, filesystem, or other capabilities based on package claims alone.

On success, the adapter exposes the restored StoryBuilder session through `StoryBuilderAuthoringSurface`. On failure, its result has no surface and therefore exposes no restored session to the caller. Validation metadata may be retained for diagnostics; no partial authoring surface is created.

## Evidence

The exact-head [.NET workflow 47937606739](https://github.com/TrentBest/AnyApp/actions/runs/47937606739) for source commit [`9bc244c43507df27b8aa71196110dd57e6531442`](https://github.com/TrentBest/AnyApp/commit/9bc244c43507df27b8aa71196110dd57e6531442) passed **115/115 tests** and completed the Windows x64 self-contained publish. The adapter tests cover:
- a valid package restores the workspace and exposes its native semantic surface;
- repeated consumption of the same captured package preserves its arbitration record identity and produces byte-identical Markdown through StoryBuilder's `BookProductRenderer`;
- an unregistered required bundle is rejected;
- a required unavailable capability is rejected;
- an exact bundle-version mismatch is rejected;
- tampered content bytes are rejected;
- tampered configuration bytes are rejected;
- malformed manifest bytes are rejected.

All listed adapter tests, including malformed manifest, tampered configuration/content, and deterministic repeated consumption, were present in and passed by the exact-head run 47937606739. The optional private Workshop 2111 source checkout was skipped because its credential was not configured; this does not affect the reported AnyApp test count but leaves that separate integration proof unavailable.

## Explicitly not claimed

This adapter is a validated host-side package boundary, not yet an ordinary Experience launch integration. It does not:
- replace or merge with `ExperienceManifest`;
- create a second Experience runtime or duplicate FSM_COS orchestration;
- dispatch a package into the normal `AnyAppRuntime.Compose/ComposeAsync` path;
- consume the captured arbitration result as a real launch request through FSM_COS;
- route the deterministic book artifact through a consuming Experience's ordinary launch path;
- prove a complete Windows interactive launch from a package handoff.

## Integration gates before a real launch path

The remaining gap is contractual, not merely a missing button or URI parser:

1. **Captured execution plan:** `CompositionPackageManifest` preserves `ArbitrationRecordId`, but does not carry FSM_COS's complete resolved execution plan (including load plan, schedule, and published arbitration-round metadata). AnyApp must not synthesize those values or rerun arbitration while claiming to consume the captured decision.
2. **Configuration translation:** StoryBuilder's `MicroBundleRuntimeConfiguration` contains provider-defined typed settings, while FSM_COS consumes `IMicroBundleConfigurationSource` configuration bytes. There is no shared deterministic codec/provider translation contract yet.
3. **Supported bundle closure:** the current `StoryBuilderExperienceHost` composes a fixed authoring + StoryBuilder Experience pair. The package can declare other bundle requirements, so AnyApp must validate the exact supported closure and versions before asking FSM_COS to compose it; it cannot treat a generic valid package as a valid host launch.
4. **One FSM_COS assembly identity:** AnyApp's repository-source build references FSM_COS from the shared source checkout. StoryBuilder.FSM_COS currently references the published FSM_COS package. Adding that project directly without reconciling its dependency mode risks loading competing FSM_COS assembly identities.
5. **Three-payload transport:** StoryBuilder emits separate manifest, configuration, and content byte arrays. A launch request needs a deterministic, integrity-preserving artifact-set contract; a package file/archive format must not be invented inside AnyApp.

The next cross-repository change should establish these StoryBuilder-owned package/host contracts first. Only then should AnyApp add an explicit package launch request and a Windows integration test that exercises the resulting FSM_COS `RuntimeAssembly` path. Until then, the existing `--storybuilder` local-workspace authoring path remains distinct and unchanged.

Those steps remain tracked by [AnyApp #32](https://github.com/TrentBest/AnyApp/issues/32) and the bounded adapter milestone by [AnyApp #57](https://github.com/TrentBest/AnyApp/issues/57). StoryBuilder owns story/package semantics; AnyApp owns host availability and presentation; FSM_COS owns composition.
