# AnyApp Experience discovery, manifests, and the Workshop Forge

**Status:** target architecture; the catalogue and parts of manifest launch/composition exist, but the complete discovery-to-run journey is not yet implemented.

## Core model

An Experience is not an application, and a manifest is not an application-shaped container. AnyApp is a reusable host for many Experiences. One Experience may publish many manifests and launch profiles; one host installation can discover and run many Experiences.

Keep these identities separate:

- **Experience identity** names the authored destination and its domain semantics.
- **Manifest identity** names one immutable assembly recipe for that Experience: version, artifact roots, configuration snapshots, compatibility requirements, and declared capability requests.
- **Publication identity** names the immutable published manifest/artifact revision and its provenance.
- **Manifestation** names the host-specific presentation/interaction of the same Experience (desktop AnyApp, browser WebApp, VR/MyVR, server, or console where supported).
- **Runtime identity** names one active host composition/session; it is not copied into the authored manifest.

An Experience can therefore have multiple manifests for distinct versions, configurations, device classes, feature sets, locales, or deployment profiles. A manifest may be eligible for multiple compatible host manifestations. Selection must be explicit and evidence-backed; do not assume one Experience equals one executable or one manifest.

## AnyApp's three primary jobs

1. **Find:** discover Experience definitions and their available manifests/publications from the Workshop catalogue/repository. Search and browse Experiences independently from searching authored documents. Show maturity, compatibility, publisher/provenance, immutable identity, and verification status.
2. **Assemble and run:** select a manifest; validate its schema, identity, trust/provenance, host compatibility, declared capabilities, immutable artifact identities, configuration snapshots, and dependency closure; resolve/materialize through the Repository and FSM_COS; then hand the resulting runtime to the owning execution/presentation contracts. A manifest is declarative intent, never execution authority.
3. **Create:** enter the Workshop Forge Experience to author or adapt Experiences, assemble manifests, validate them, and publish through the owning Workshop/CreatorNetwork/Repository workflows. Forge is itself an Experience, not a special AnyApp authoring mode. AnyApp provides the host and trusted capability boundary; it does not absorb Forge's domain behavior.

## Landing and navigation

With no explicit launch request, AnyApp should resolve the Workshop's default Garden Experience through the same catalogue/manifest pipeline used for every other destination. The Garden is the home environment, not a hard-coded host screen. It should expose semantic portals for discovery, settings, social, domains, education, entertainment, governance, and the Workshop Gate/Forge as those destinations become available.

An explicit manifest/deep link takes precedence and must preserve the requested Experience identity. Returning home resolves the Garden as another Experience. Launch failures retain the current environment and present a recoverable unavailable state; never silently substitute an unrelated Experience.

## Discovery-to-run pipeline

```text
AnyApp host
   |
   +-- Find --> Experience catalogue --> Experience identity
   |                                  --> available manifest publications
   |
   +-- Create --> Workshop Forge Experience --> validated manifest publication
   |
   +-- Run --> selected immutable manifest
                  |
                  v
          host trust / compatibility / capability policy
                  |
                  v
          Repository immutable artifact resolution
                  |
                  v
          FSM_COS dependency closure + composition
                  |
                  v
          FSM_Execution lifecycle (when typed handoff is integrated)
                  |
                  v
          AnyApp manifestation: GUI / Renderer / Visualize / input
```

The host owns discovery presentation, selection, trust policy, permissions, lifecycle, and diagnostics. Experiences owns Experience definitions and manifests. Repository owns immutable artifact delivery and byte verification. FSM_COS owns closure resolution and composition. FSM_Execution owns execution lifecycle under its typed contract. Renderer, Visualize, GUI, and FSM_UserIO own their respective presentation and interaction contracts. Forge owns authoring semantics.

### Host-owned runtime capabilities

A composed Experience may depend on a host-owned capability whose implementation and lifetime must remain with the host (for example, a scene provider backed by an already-created local Experience session). AnyApp injects these trusted capability bundles into the same composition catalog used for Repository-backed artifacts. A host-owned bundle may satisfy a dependency only when the resolved closure explicitly references its bundle identity; it is not promoted to an authored manifest root or published artifact. If a host-owned ID collides with an immutable Repository artifact identity, composition fails closed rather than allowing host code to shadow pinned content. The host retains creation and disposal responsibility because FSM_COS RuntimeAssembly does not own the injected session lifecycle. This seam does not add a resolver, manifest schema, or implicit host capability grant.

## Sudoku as the first practical host test

The Experiences repository now has a C#-domain-backed browser player handoff: `docs/site/sudoku/index.html` redirects to the WebPage Sudoku player, and `src/LogicPuzzles` owns the renderer-independent `SudokuGame`, puzzle validation, variants, candidates, pencil marks, and deduction-session contracts. WebPage's `SudokuPlayer.razor` adapts that domain for browser interaction. The companion Domain Lab is a separate view over `SudokuDeductionSession`; it is not the same player session. The optional `LogicPuzzles.FsmApi` adapter exists, but the current browser routes do not consume it.

This is stronger than the older standalone-board milestone: the primary player now consumes the C# domain. It still does **not** prove an AnyApp-native launch or a published, Repository-resolvable MicroBundle closure. The Experiences static-site path is a redirect/handoff, not an AnyApp manifestation.

The AnyApp vertical slice should be:

1. Experiences defines the canonical Sudoku Experience identity and a host-neutral presentation contract around the existing `LogicPuzzles` domain. Keep the puzzle/session rules in `src/LogicPuzzles`; do not copy them into AnyApp.
2. Experiences supplies an AnyApp-compatible GUI manifestation as a Workshop-owned semantic GUI/MicroBundle surface. The surface adapts the domain session and exposes user actions/results; it does not own a second solver or timer.
3. Experiences publishes a manifest and immutable MicroBundle artifact roots only after the required contracts and build artifacts exist. Do not invent a bundle ID, hash, or publication pointer.
4. AnyApp discovers the Experience and its manifest publication, checks trust/compatibility/capabilities, resolves the immutable closure through Repository/FSM_COS, and uses its existing `MicroBundleGuiSurface` + `WpfGuiRenderer` path to present it.
5. Tests prove manifest identity, closure integrity, composition, session actions (entry/erase/reset/validation), and a playable AnyApp interaction loop.

The first milestone is a real local/development composition through the same typed selection and composition seams—not an AnyApp-specific Sudoku implementation or a browser iframe. Until that exact path is tested, describe Sudoku as domain-backed in WebPage and not yet playable through AnyApp.

## SingularityBot Studio as an authoring Experience

SingularityBot already owns a native WPF Studio with a working Bot Definition authoring surface, guided production-plan and goal editors, validation through the bot's own `BotDefinition` parser/validator, import/export, and local-match launch. Its standalone WPF shell is a useful developer tool, but it is not yet an AnyApp Experience.

The AnyApp target is to make the editor's **bot-owned authoring surface** composable, not to launch a second application process or move bot semantics into the host:

1. SingularityBot extracts/reuses a host-neutral Studio authoring session and typed adapters over existing bot-owned models/validators.
2. The bot-owned presentation adapter exposes a Workshop semantic GUI root as an Experience MicroBundle (or the existing agreed equivalent), with explicit command/control IDs and validation results.
3. AnyApp discovers the Bot Editor Experience through the same catalogue/manifest path as Sudoku and renders its GUI root through the existing `MicroBundleGuiSurface` / `WpfGuiRenderer` path.
4. File open/save, local-match launch, and other host-sensitive actions are explicit capability requests. AnyApp mediates permissions and paths; no arbitrary process launch, credential persistence, or live-match mutation is implied by opening the editor.
5. The standalone Studio may remain as a development harness over the same bot-owned authoring surface; it must not fork a second implementation.

The editor's first AnyApp slice should support opening a safe BotDefinition artifact, editing the already-supported typed fields, validating with the bot's existing validator, and exporting/saving through an explicit host-approved file capability. Launching a local match can follow as a separately permissioned capability. No arbitrary C# execution, dynamic assembly loading, or runtime hot-reload is allowed.

## Non-goals and safety

- No app-per-Experience process model or app-specific host conditionals.
- No second manifest schema, resolver, serializer, dependency graph, or execution engine.
- No execution merely because a manifest is discoverable or its bytes are hash-valid.
- No assumption that publication means proven, safe, compatible, or executable.
- No hard-coded Garden, Forge, or Sudoku runtime behavior in AnyApp's host shell.
- No private-content discovery without host authorization.
