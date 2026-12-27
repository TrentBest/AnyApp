<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# AnyApp

[![.NET](https://github.com/TrentBest/AnyApp/actions/workflows/dotnet.yml/badge.svg?branch=development)](https://github.com/TrentBest/AnyApp/actions/workflows/dotnet.yml)
[![Last commit](https://img.shields.io/github/last-commit/TrentBest/AnyApp/development?style=flat-square)](https://github.com/TrentBest/AnyApp/commits/development)
[![Sith Policy](assets/sith-policy.svg)](https://github.com/TrentBest/AnyApp/actions/workflows/sith-policy.yml)

## 00 — Identity

AnyApp is the native Windows desktop host for manifest-composed Workshop Experiences: the desktop home of the Workshop, not a second composition engine.

**Development staging preview (not a published Pages deployment):** the root Pages destination is being rebuilt as the **Native Host Bay**, a first-person mission with a four-beat cinematic arrival, WASD/arrow movement, optional mouse look, and three interactive host relays. The accessible [Host Deck](index.html) remains the information/evidence companion, not the primary experience; its separate conceptual threshold introduction has five beats. The FPS is an explicitly local teaching model—not a live native runtime or telemetry surface. Its **GET ANYAPP** header action is offered only to detected Windows desktop browsers; mobile/tablet and non-Windows visitors do not see an AnyApp download prompt. The action verifies static `download.json` and `build.json` metadata before enabling the direct Windows x64 `AnyApp.exe` download; the companion Host Deck retains the same verified action. The executable is packaged only from a successful build of the exact Pages source revision, with actual byte count, MiB size, and SHA-256 read from the packaged artifact. It is not a signed installer or GitHub Release. Pages deployment now follows validated pushes to `development`: the exact-source .NET/browser workflow, CiAi repository/progress contracts, and static artifact validation must pass. The separate Sith Policy workflow continues to report branch governance; extra refs do not suppress an explicitly authorized development preview. Pull requests remain artifact-only. NuGet publication, releases, and `master` changes remain frozen.

It is the Windows desktop counterpart to the browser-facing WebPage/WebForge host: the desktop of the Workshop, not another application-specific framework.

## 01 — What: the native Workshop host

AnyApp is the native Windows host for Workshop Experiences. It selects an Experience manifest, resolves the required MicroBundles, delegates composition to FSM_COS, and provides the platform-facing application and presentation surface.

## 02 — Why: portable composition, native experience

Composition should not need to know about WPF windows, Windows process lifetime, or a particular GPU API. AnyApp owns those native concerns while FSM_COS owns composition and reusable Experience behavior remains in MicroBundles. This boundary lets different hosts consume the same composition without turning the composition engine into a desktop framework.

## 03 — How: select, resolve, compose, present

```text
Experience manifest
        |
        v
AnyApp host policy and catalog
        |
        v
FSM_COS composition
        |
        v
RuntimeAssembly
        |
        v
AnyApp native presentation
```

AnyApp is a host, not a second composition engine, repository authority, or Experience-specific scheduler. The host boundary is tracked in [issue #27](https://github.com/TrentBest/AnyApp/issues/27); the distinct `RuntimeAssembly` → FSM_Execution execution handoff is tracked in [AnyApp issue #46](https://github.com/TrentBest/AnyApp/issues/46) and [FSM_Execution issue #23](https://github.com/TrentBest/TheSingularityWorkshop.FSM_Execution/issues/23). Neither integration is complete until its typed contract and lifecycle tests are in place.

## 04 — See it in a minute

On Windows with the repository's development dependencies available:

```powershell
dotnet run --project AnyApp.csproj -- --experience-file=experiences/moniker/development/manifest.json
```

This launches the local development Moniker Experience path described below. It is a development proof, not a claim that the public executable distribution or every Experience is production-ready.

## Native recording session

The source-mode native recording bay is launched explicitly with `--recording-session`. It requires separate affirmative consent for microphone input and system playback, binds the capture to an illustrative SFX recording manifest, and keeps the independent native-format streams in process memory only. After Stop, the user selects one channel and an explicit sample-rate policy for mono conversion; the host keeps microphone and system-audio sources separate. Per-source **RENDER + SAVE** actions now create request-bound Physics propagation evidence against clearly labelled illustrative room geometry, render through SFX, and persist a versioned `.take` package with a verified SHA-256 envelope and atomic publication. Recovery promotes only complete, digest-valid pending packages. Saved takes can be reopened for integrity verification and metadata inspection, reconstructed into independent SFX source/receiver signals, and played one receiver channel at a time through the Windows default playback device. This is a local recording/render/recovery/playback proof—not measured venue calibration, multichannel hardware routing, or CreatorNetwork publishing; CreatorNetwork handoff remains future work. See [Local recording session](docs/LOCAL-RECORDING-SESSION.md) and [AnyApp issue #74](https://github.com/TrentBest/AnyApp/issues/74).

## 05 — Choose your next step

- [Documentation index](docs/DOCUMENTATION_INDEX.md) — focused subsystem guides, contracts, and verification.
- [AnyApp Host Experience and Pages playground architecture](docs/PAGES-PLAYGROUND.md) — current public showcase, evidence boundaries, and the incremental browser-playground plan.
- [Theory and learning path](docs/theory/README.md) — learn the native-host domain from first principles.
- [Agent onboarding](docs/AGENT_ONBOARDING.md) — repository architecture, verification standards, and the two-branch Sith workflow.
- [CI dependency modes](docs/CI-DEPENDENCY-MODES.md) — distinguish source integration from public-package compatibility.
- [Historical publish-size experiment](docs/PUBLISH-SIZE-EXPERIMENT.md) — archived publish-size/startup measurements and the bundle-manifest inspection tool.
- [CiAi evidence integration](docs/CIAI_EVIDENCE_INTEGRATION.md) — exact-run observation, provenance/TRX production, and the remaining trusted-ingestion boundary.

## First-run identity and installation

When AnyApp starts without an explicit Experience manifest or deep link, the intended destination is the Workshop Garden, introduced by the Workshop Moniker. Guests may enter and explore without identifying themselves; authoring and durable creation require a trusted host identity and authorization. Hermit's identify/register/remain-mysterious welcome, isolated temporary guest staging, and consented first-run executable relocation are architecture direction, not yet implemented behavior. See [First-run guest, identity, and installation](docs/FIRST-RUN-GUEST-AND-INSTALLATION.md) and [Workshop Garden #34](https://github.com/TrentBest/AnyApp/issues/34).

## The Workshop Moniker and first-run destination

The Workshop Moniker is the shared identity/presentation Experience and is used during Experience handoff. **The complete no-manifest first-run sequence is not yet implemented.** Source inspection shows that `StartDefaultExperienceAsync` currently reconciles the last manifest; when none is available, `ExperienceStartupCoordinator` returns the Experience Browser decision. A stale or mismatched saved publication also returns to the Browser. Forge remains a separate destination reachable through the explicit `WORKSHOP HOME` navigation action; it is never an automatic startup or recovery fallback. The Workshop Garden is the intended diegetic default destination tracked by [issue #34](https://github.com/TrentBest/AnyApp/issues/34), but must not be described as the current no-manifest startup behavior until the host path and tests prove it. The planned arrival is Moniker threshold → spatial Workshop reveal → Hermit's guest/identity choice → Garden.

The native manifestation follows this boundary:

~~~text
Experience manifest
      |
      v
FSM_COS
      |
      v
Moniker MicroBundle
      |
      v
semantic GuiNode
      |
      v
GUI.WPF
      |
      v
Workshop shell + native presentation
~~~

The shell is host presentation infrastructure. The Moniker content and wave motion are independent MicroBundles composed through FSM_COS. The default development launch uses `experiences/moniker/development/manifest.json`, so both source projects are composed locally without publishing artifacts. The immutable repository-backed manifest remains at `experiences/moniker/1.0.0/manifest.json`; until its motion artifact is published and added to that manifest, it remains the separate compatibility path.

The intended final path is:

~~~text
TheSingularityWorkshop.Experiences.Moniker
             |
             v
immutable Experience / MicroBundle artifacts
             |
             v
Azure Blob-backed MicroBundle Repository
             |
             v
AnyApp + WebPage
             |
             v
same Experience identity
~~~

For local development, an explicit manifest can still be supplied:

~~~powershell
dotnet run --project AnyApp.csproj -- --experience-file=experiences/moniker/development/manifest.json
~~~

The repository endpoint used by the Workshop Experience exploration portal can be overridden:

~~~powershell
dotnet run --project AnyApp.csproj -- --repository-endpoint=http://localhost:5000/
~~~

## StoryBuilder native authoring proof

When the StoryBuilder repository is checked out at `_dependencies/StoryBuilder` alongside the other source-mode dependencies, AnyApp can launch its native authoring surface directly:

~~~powershell
dotnet run --project AnyApp.csproj -p:WorkshopUseRepositorySources=true -- --storybuilder
~~~

This opt-in source path references StoryBuilder's MicroBundle and Persistence projects and explicitly points the MicroBundle at AnyApp's GUI.Core project, preserving one semantic GUI assembly identity. The native window restores a host-local, versioned binary workspace when one exists, renders the session's semantic tree through GUI.WPF, and dispatches bounded semantic commands for creating timelines, characters, scenes, manuscripts, timeline events, manuscript sections, publication outlets, and event-to-section links. It also supports selecting a manuscript and passage, editing passage-title and body drafts without rebuilding the WPF tree on every keystroke, and explicitly saving the passage. The native host persists the canonical StoryBuilder workspace and independent Story Forge temporal archive together as an `SBA1` aggregate through StoryBuilder.Persistence. Existing `SBW1` workspace-only saves are upgraded only after the aggregate is durable; a corrupt preferred aggregate fails closed, and the original legacy file is retained as a migration backup. AnyApp delegates binary formats, temporal semantics, and source-identity validation to StoryBuilder rather than implementing a parallel serializer. See [native persistence contract](docs/STORYBUILDER-NATIVE-PERSISTENCE.md).

The source-mode integration has historical automated evidence for the cited revision, but this is not a release or public-package compatibility claim. At historical source revision [`f3671eaa`](https://github.com/TrentBest/AnyApp/commit/f3671eaae2a899022e8a22eeea804dd01c345d63), [.NET workflow 47955928416](https://github.com/TrentBest/AnyApp/actions/runs/47955928416) built the Renderer and AnyApp source graphs, passed **115/115 tests**, and completed the Windows x64 self-contained single-file publish. This is evidence for that exact revision, not a claim that the current branch is covered by that older run; later changes are assessed by their own exact-head workflows. The StoryBuilder tests include a two-process native-app probe that creates, edits, links, saves, exits, and verifies the passage title/body and event-to-manuscript link in a fresh process. The same exact-head run passed the source-mode package-adapter tests for valid restoration, malformed/tampered payload rejection, missing bundle/capability rejection, exact bundle-version checks, and repeated consumption producing byte-identical Markdown while preserving `ArbitrationRecordId`. The measured executable was **166.96 MB** (175,068,865 bytes); the publish directory was **168.42 MB** (176,605,052 bytes). This proved the CI source-mode path at that revision, not a signed/public release, manual interactive desktop acceptance, or package dispatch through the ordinary Experience/FSM_COS launch path. The optional private Workshop 2111 source checkout was skipped because its credential was not configured. Normal/package builds do not gain a StoryBuilder package dependency.

A separate source-only `AnyAppStoryBuilderCompositionPackageAdapter` accepts StoryBuilder's three-payload `CompositionPackageArtifact`, invokes StoryBuilder's existing `CompositionPackageReader`, checks required MicroBundle IDs and exact host-registered versions against AnyApp's catalog, and exposes a native authoring surface only after validation succeeds. Its default available-capability set is deliberately empty; callers cannot treat package-declared provider IDs as proof that the host actually supplies GPU/audio/other capabilities. Exact-head CI now validates valid restoration, malformed/tampered payload rejection, missing bundle/capability rejection, exact version checks, and deterministic repeated book rendering with preserved `ArbitrationRecordId`. This remains a bounded source-mode adapter proof—not a general host capability registry or ordinary Experience/FSM_COS package-launch path. The real launch/transport contract and consuming-Experience handoff remain outstanding under [issue #57](https://github.com/TrentBest/AnyApp/issues/57) and [issue #32](https://github.com/TrentBest/AnyApp/issues/32).

## Composition boundary

Once a manifest has been selected, the runtime path remains:

~~~text
RuntimeManifest
      |
      v
   FSM_COS
      |
      v
RuntimeAssembly
      |
      v
MonikerMicroBundle (3101) + Wave Motion (3102) + Renderer
      |
      v
FSM_COS composition
      |
      v
Renderer FSM selects representation
      |
      v
static semantic GuiNode + allowed motion
      |
      v
GUI.WPF visualizer
      |
      v
native WPF
~~~

The Moniker content MicroBundle remains static and previewable. `TheSingularityWorkshop.Experiences.Moniker.Motion.Wave` independently contributes wave behavior. The development manifest composes content, motion, and the Renderer MicroBundle through FSM_COS. AnyApp advances the Renderer representation FSM and only enables the wave when the Moniker is in the near/interactive representation; GUI.WPF remains the visible presentation adapter. This is the first end-to-end composition slice: Renderer representation now gates visible motion, while the Renderer `RenderFrame` command stream and GPU backend remain a separate next milestone.

## Portable MicroBundle composition

Repository-source mode now exposes `AnyAppRuntime.ComposePortableAsync` for digest-pinned portable roots. It resolves the complete repository closure, maps portable ontology identities to Domain-owned numeric IDs only after materialization, and passes the verified binding set to FSM_COS for its pre-activation closure check. The historical source revision `9d8dc477` passed **115/115 tests** and the Windows x64 self-contained publish in its exact-head run. Current AnyApp tests cover root preflight rejection; a positive live-repository closure/activation fixture and the FSM_Execution handoff remain outstanding. See [the portable composition guide](docs/PORTABLE-MICROBUNDLE-COMPOSITION.md).

## Opt-in Windows audio loopback diagnostic

Repository-source mode also includes an explicit `--audio-loopback-diagnostic` launch. It captures Windows system playback only after the user presses Start, retains callback counters and format metadata rather than audio payloads, and requires confirmed stop/disposal before the diagnostic window closes. This is a manual hardware-verification surface, not evidence that a physical endpoint has yet been exercised. See [the diagnostic procedure](docs/WINDOWS_AUDIO_LOOPBACK_DIAGNOSTIC.md).

## Repository-backed composition

Published Experiences can carry immutable artifact identities for their MicroBundles. The host-side composition path keeps repository delivery separate from runtime interpretation:

~~~text
Experience manifest
       |
       | bundle ID + version + SHA-256
       v
AnyApp RepositoryMicroBundleCatalog
       |
       v
MicroBundleRepository.Rest
       |
       v
verified opaque assembly bytes
       |
       v
AnyApp artifact materializer
       |
       v
IMicroBundle
       |
       v
FSM_COS
       |
       v
RuntimeAssembly
~~~

This dependency direction is intentional:

~~~text
AnyApp
 ├── FSM_COS
 ├── MicroBundleRepository.Rest ──> FSM_Rest
 └── artifact representation/materialization
          |
          └── interprets repository bytes

MicroBundleRepository.Core
 └── artifact identity + opaque bytes + repository contracts
~~~

The repository does not know how an artifact becomes an `IMicroBundle`. The current AnyApp vertical slice uses a compiled .NET assembly envelope, but that representation is host-owned. If WebForge or another host later needs the same representation, it can become a separate shared artifact-format package based on that demonstrated second consumer.

## Architectural intent

AnyApp should remain the host.

It should not absorb:

- FSM_COS composition semantics;
- GUI.Core semantic definitions;
- GUI.WPF renderer internals;
- MicroBundle repository semantics;
- Workshop Experience logic.

The repository is responsible for discovering and delivering published Experience artifacts. AnyApp is responsible for selecting one and handing its manifest to FSM_COS.

## Semantic intent exchange

AnyApp demonstrates the three-layer semantic exchange without coupling the foundation packages together:

~~~text
ProtocolAi
   WHAT
    |
    v
GrammarAi
    HOW
    |
    v
FSM_UserIO
SemanticIntent
    |
    v
AnyApp / Experience host
~~~

The host owns its Experience vocabulary in `WorkshopSemanticExchange`. ProtocolAi supplies deterministic protocol/symbol identity, GrammarAi describes which identities are structurally admitted, and FSM_UserIO carries the application intent.

The Forge manifest declares:

~~~json
"intent": {
  "name": "open.forge",
  "protocolId": 4200
}
~~~

AnyApp validates that intent against its host grammar before composition. This is a host integration; it does not create an upward dependency chain between the foundation packages.

## HO model railway Physics host adapter

The native source-mode host now has a fixed-step adapter over Physics' HO electric train solver. It samples track grade and electrical supply at the train's Physics-integrated route distance, then returns the authoritative state and force/power/slip evidence. Controller commands remain intent; no spline or render transform drives motion. See [HO model railway native Physics adapter](docs/HO_MODEL_RAILWAY_NATIVE_PHYSICS.md).

**Boundary:** this adapter is not yet connected to the browser Model Railway playback loop. The current Pages train controller remains kinematic until a real host request/observation bridge invokes the C# solver. No duplicate JavaScript physics engine or NuGet package was added.

## Physical baseline

AnyApp remains a proving ground rather than a finished product. Its current physical measurements are therefore baselines, not promises of final distribution size:

| Publish form | Directory | EXE |
|---|---:|---:|
| Framework-dependent | 0.33 MB | 0.15 MB |
| Self-contained | 160.10 MB | 0.15 MB |
| Single-file self-contained | 154.33 MB | 146.48 MB |
| Blank WPF Release milestone | — | ~149 KB |

The deployment-mode distinction matters: self-contained and single-file deployments carry the .NET runtime, while the small application executable is a different measurement.

The reproducible CI measurement path lives in `.github/workflows/baseline.yml`. The deeper runtime/performance discussion belongs with FSM_COS rather than the native host.

## Native host boundary

AnyApp is the first native host for RuntimeAssemblies produced by FSM_COS.

It is not an Experience, not a scheduler, and not a replacement for FSM_COS. Its job is to provide the native runtime and presentation substrate in which a composed RuntimeAssembly becomes observable.

> **FSM_COS constructs the composition. The host makes the composition real.**

The Workshop therefore keeps the boundary explicit:

~~~text
Ontology + MicroBundle selection
            |
            v
     Runtime Manifest
            |
            v
         FSM_COS
            |
            v
     RuntimeAssembly
        /       \
       v         v
    AnyApp    WebForge
 native host  web/server host
~~~

AnyApp owns native concerns such as process lifetime, windowing, input, timing, resource management, rendering, and future presentation facilities. Experience-specific behavior remains reusable MicroBundle capability.

The native rendering path is deliberately incremental:

~~~text
RuntimeAssembly
    -> native host
    -> presentation surface
    -> primitive rendering
    -> spatial composition
    -> GUI
    -> complete Experiences
~~~

A future server host can consume the same RuntimeAssembly model without becoming part of AnyApp or FSM_COS. Provider-specific deployment remains outside the composition boundary.

## What does not belong in AnyApp

AnyApp should not become:

- a second scheduler;
- an Experience-specific state-machine system;
- a duplicate MicroBundle composition system;
- an ontology interpreter;
- a publication/catalog authority;
- a cloud-provider-specific runtime;
- a WebForge implementation;
- a collection of one-off visual effects that should be reusable capabilities.

AnyApp consumes the architecture rather than silently replacing it.

## Trusted Windows distribution

AnyApp's public distribution and code-signing strategy is documented in [docs/TRUSTED-DISTRIBUTION.md](docs/TRUSTED-DISTRIBUTION.md). The host must not require users to disable Windows security controls or install an untrusted root certificate.

## Experience startup and offline recovery

The startup reconciliation rules, offline recovery, explicit Forge navigation, and crash-safe cache-generation model are documented in [Experience Startup and Offline Recovery](docs/EXPERIENCE-STARTUP-AND-OFFLINE-RECOVERY.md). The guide distinguishes catalog unavailability from a publication change; neither condition silently redirects the visitor to Forge.

## Development

The two CI dependency modes are documented in [CI Dependency Modes](docs/CI-DEPENDENCY-MODES.md): development integration uses checked-out dependency sources, while public-package compatibility restores from NuGet without a local development feed.

AnyApp is currently a direct `.csproj` host; the repository does not require a solution file.

~~~powershell
dotnet restore AnyApp.csproj
dotnet build AnyApp.csproj --configuration Release
dotnet test tests/TheSingularityWorkshop.AnyApp.Tests/TheSingularityWorkshop.AnyApp.Tests.csproj --configuration Release
~~~

The CI workflow uses a Windows runner because WPF is Windows-specific.

## Renderer desktop proof

The host boundary and acceptance gates for the next native GPU milestone are recorded in [GPU Host Integration](docs/GPU_HOST_INTEGRATION.md). This plan preserves the manifest → FSM_COS → RuntimeAssembly path and keeps WPF surface ownership in AnyApp; it does not claim that the current diagnostic projection is GPU-rendered.

Launch the native desktop diagnostic surface with:

```powershell
dotnet run --project AnyApp.csproj -- --renderer-proof
```

This mode consumes the shared deterministic diagnostic command workload from the Renderer development source. Each of 1,000 stable diagnostic entities supplies five representation candidates; the toolbar selects a maximum detail, and the actual Renderer command reducer selects one permitted variant per entity. The reduced commands are assembled into a platform-neutral Renderer frame and passed through Visualize's real Renderer-to-Visualizer frame adapter. The live counters expose candidate, selected, omitted, and represented-entity counts.

The visible marks are a small WPF diagnostic projection of the adapted VisualizerFrame. This verifies that AnyApp can host the shared Renderer decision path and the Renderer-to-Visualize frame contract; it is **not** the production Visualize backend, a geometry-quality benchmark, or proof of GPU rendering. The normal Moniker startup remains unchanged when the flag is absent.


## Browser-only Deep Dive handoff

AnyApp does not embed the Workshop's educational Deep Dive implementation.

When an Experience exposes a Deep Dive capability, AnyApp presents a browser handoff that opens:

~~~text
WebPage /deep-dive/{ExperienceId}
~~~

The WebPage URL is supplied through --webpage-url=... or the SINGULARITY_WORKSHOP_WEBPAGE_URL environment variable. The native host launches the user's default browser with shell execution.

This is deliberate:

- Experience and MicroBundle ontology remain native/runtime concerns.
- Deep Dive presentation remains a WebPage concern.
- AnyApp does not take a dependency on Blazor or the WebPage UI.
- Browser-tab reuse is not assumed to be universally automatable; a native host may open the URL while the browser decides how it handles an already-open page.

The result is a useful asymmetry: the ontology is portable; the Workshop's education surface is ours.


## ProtocolAI in a real application

AnyApp is a concrete consumer of [ProtocolAI](https://github.com/TrentBest/TheSingularityWorkshop.ProtocolAi), not merely an AI demonstration.

The host-owned WorkshopSemanticExchange defines the Workshop's Experience-intent vocabulary with ProtocolAI, carries those identities through FSM_UserIO.SemanticIntent, and uses GrammarAI to determine which protocol symbols are structurally admitted.

The important point is that this works **without an AI model**. An intent such as `open.forge` is deterministic application semantics. An AI model can be one source of that intent, but so can a human, GUI, deep link, another application, or ordinary code.

The ownership is:

```text
ProtocolAI  -> WHAT identity means
GrammarAI   -> HOW identities may be structured
FSM_UserIO  -> carries semantic intent
AnyApp      -> decides what the intent does
FSM_COS     -> composes the runtime
```

The ProtocolAI documentation maintains the API contract; this file and WorkshopSemanticExchange provide the concrete host example. If either side changes its semantic contract, both should be reviewed together.


## Singularity Studios desktop proving ground

Singularity Studios is the proposed reusable data-driven filming studio shared with the browser host. AnyApp's role is to consume the same versioned stage/take fixture and production semantics, not to implement a second studio model. The desktop integration direction, first repeatable take, deterministic replay, physical/audio boundaries, and acceptance gates are documented in the [Singularity Studios AnyApp handoff](docs/integrations/SINGULARITY_STUDIOS_ANYAPP_HANDOFF.md). The browser workbench plan is in the [WebPageLLM integration handoff](https://github.com/TrentBest/WebPage/blob/development/docs/integrations/SINGULARITY_STUDIOS_WEBPAGELLM_HANDOFF.md).

This is a design handoff only; no studio simulator or physics/audio integration is claimed to be implemented.


## Visualize adapter coordination

AnyApp's current source-mode build failure has a focused handoff for VisualizeLLM: [Visualize Renderer-adapter build request](docs/VISUALIZE_LLM_HANDOFF.md). It records the observed unresolved Renderer frame/representation types, the MSBuild evidence to inspect, the source/package-mode acceptance gates, and the division of responsibility between Visualize and AnyApp. This is a coordination request, not a claim that the adapter has already been repaired.



---

<!-- THE SINGULARITY WORKSHOP FOOTER -->
<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>

## Environment Builder native proof

The first bounded environment-authoring surface is available with:

```powershell
dotnet run --project AnyApp.csproj -- --environment-builder
```

This proof adds a small declarative object palette, a 2D WPF workspace, stable object IDs, selection and drag placement, a property inspector, removal, JSON save/load, structural validation, and a read-only Environment mode with a deterministic local Hermit inspection placeholder.

The WPF canvas and pointer handling are deliberately host-local proof code. They are not presented as the reusable GUI spatial-interaction contract or as Visualize scene rendering. Those upstream requirements are tracked in [GUI #75](https://github.com/TrentBest/TheSingularityWorkshop.GUI/issues/75) and [Visualize #43](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/43). No model provider, registered capability execution, physical simulation, or Hermit runtime is connected yet. The document and validator are the authoritative artifact for this first slice; preview mode reads that same in-memory composition.



## Native Windows playback diagnostics

Repository-source builds can launch the opt-in FSM_UserIO system-audio loopback diagnostic with `--audio-loopback-diagnostic`. It counts and discards callback buffers; it does not record or store audio. See [the Windows loopback verification procedure](docs/WINDOWS_AUDIO_LOOPBACK_DIAGNOSTIC.md) for setup and the manual hardware checklist.
