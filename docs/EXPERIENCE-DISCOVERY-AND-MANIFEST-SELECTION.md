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

## Sudoku as the first practical host test

Christmas Sudoku in the Experiences Observatory is currently a browser manifestation. The Experiences repository documents that the primary static browser board is not yet bound to the C# `SudokuGame` session; the companion WebPage C# Domain Lab exercises the LogicPuzzles C# domain separately. AnyApp has no verified Sudoku manifest-to-native launch path yet.

Do not port the board into AnyApp as a one-off application. The correct vertical slice is:

1. Experiences publishes a canonical Sudoku Experience identity and one or more immutable manifests with exact LogicPuzzles MicroBundle roots/configuration.
2. The Workshop catalogue exposes those manifest publications as discoverable options, including compatible manifestations.
3. AnyApp selects and validates one publication, resolves its immutable closure through Repository/FSM_COS, and invokes the supported execution/presentation path.
4. A native Sudoku manifestation consumes the same Experience/domain contracts; it does not duplicate puzzle rules or silently claim to share the browser board's current player session.
5. Tests prove exact manifest identity, closure integrity, composition, session ownership, and a playable native interaction loop.

The first proof may use a development/local manifest while publication contracts mature, but the host must exercise the same selection and composition seams rather than bypassing them.

## Non-goals and safety

- No app-per-Experience process model or app-specific host conditionals.
- No second manifest schema, resolver, serializer, dependency graph, or execution engine.
- No execution merely because a manifest is discoverable or its bytes are hash-valid.
- No assumption that publication means proven, safe, compatible, or executable.
- No hard-coded Garden, Forge, or Sudoku runtime behavior in AnyApp's host shell.
- No private-content discovery without host authorization.
