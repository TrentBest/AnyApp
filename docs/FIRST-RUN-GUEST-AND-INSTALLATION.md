# AnyApp first-run, guest admission, and installation location

**Status:** architecture direction and source audit on `development`; the full first-run guest/creator and relocation flow is not implemented.  
**Owner:** AnyApp host.  
**Related:** [Workshop Garden #34](https://github.com/TrentBest/AnyApp/issues/34), [Forge Experience #6](https://github.com/TrentBest/AnyApp/issues/6), [Profiles host boundary #33](https://github.com/TrentBest/AnyApp/issues/33), [trusted distribution #17](https://github.com/TrentBest/AnyApp/issues/17), [manifest-first host direction #70](https://github.com/TrentBest/AnyApp/issues/70).

## 1. Product model

AnyApp is a native desktop application host. It is analogous to a web-app host or server-app host in that it hosts Experiences, but it owns Windows process lifecycle, local installation, host policy, local persistence boundaries, manifest discovery, native presentation, and consent. It does not own each Experience's domain behavior or the Forge's authoring semantics.

A supplied Experience manifest/deep link remains an explicit launch request. When no launch request is supplied, the intended destination is the Workshop Garden, but the current source does not yet implement that no-manifest journey: it returns the Experience Browser decision when no cached manifest exists, and can launch the Forge Experience when the catalogue is empty. The Workshop Moniker is the shared identity/presentation Experience used in the development composition path and handoff. The Forge is an ordinary authoring/navigation Experience entered from the Workshop, not a host-specific startup mode.

## 2. First-run arrival

The intended arrival sequence is:

1. **Moniker threshold.** Present the Workshop moniker as a deliberate full-display identity moment for approximately three seconds. Make the duration interruptible/accessibility-aware; reduced-motion and skip behavior must remain available.
2. **Reveal the visitor's perspective.** Preserve the visitor's position and avatar/perspective. The Workshop environment rises into view from below; the Workshop moniker lifts above it and remains as a persistent flag/standard.
3. **Hermit's welcome.** Hermit is a companion presence in the Workshop. On an unrecognized local session, Hermit can say: "Hello, welcome to the Workshop. I'm Hermit... forgive me, but I don't recognize you. Would you care to identify yourself, register your identity, or remain mysterious?"
4. **Choice, not coercion.** Offer three clear paths: identify/sign in to an existing identity; register a new Workshop identity; or remain a guest/unknown.
5. **Enter the Garden.** All three paths can enter the guest-appropriate Workshop Garden. Creation and persistence capabilities depend on the selected identity/authorization state.

This sequence applies to no-manifest startup. A manifest/deep-link launch must preserve its requested Experience identity and pass through host trust, capability, and guest/creator policy. Do not silently redirect an explicit Experience launch to an unrelated default.

## 3. Identity, participation, and creation

Keep these dimensions separate: authentication, Workshop identity mapping, persona selection, authorization, public profile visibility, attribution, and consent to share data.

### Guest / remain mysterious

- No Workshop identity disclosure is required to enter or operate guest-permitted Experiences.
- The guest can explore, inspect, navigate, and participate within host and Experience capability policy.
- Guest status does not grant access to private Workshop resources or creator-owned data.
- A guest cannot commit durable authored content, publish, create creator-owned resources, or claim persistent ownership.
- The Forge may be discoverable and explorable as permitted, but authoring/persistence operations must be gated by host authorization. Hiding a button is not enforcement.

### Known creator, private by default

- Signing in or registering establishes a trusted host principal and maps it to a Profiles identity/persona through the existing Profiles integration boundary.
- A Workshop-known identity is not automatically a public profile.
- Creation does not imply public attribution, public discovery, or consent to share personal data.
- Persona selection and observer-specific disclosure must use Profiles contracts. A ProfileId is not an authentication credential.
- AnyApp owns authentication integration, trusted principal resolution, authorization, consent, and serving-boundary enforcement. Profiles owns profile/entity/persona/relationship semantics and observer-specific disclosure projections.

### Public recognition

Publication, attribution, public profile visibility, and personal-data sharing are separate explicit choices. A creator can publish an artifact privately, publish it with attribution, or grant other specific visibility without making unrelated personal data public. Public recognition must never be the price of creating.

## 4. Temporary guest workspace and first durable write

The phrase "save" must be split into two distinct operations:

- **Session staging:** bounded, local, quarantined temporary storage used to preserve work while the user decides how to proceed. It is not a creator-owned save, not a Workshop publication, and not stored inside protected Workshop or another user's data.
- **Durable creation:** an explicit commit into the identified creator's authorized storage scope, or an explicitly selected public/shared destination under its own consent and authorization checks.

A guest may reach a save/commit boundary and be offered the choice to identify/register, continue without saving, export through an explicitly permitted safe path if one is designed, or discard. The host must not silently convert a guest's work into a durable Workshop object.

If temporary staging is implemented, it must:
- live in a dedicated per-user, per-session quarantine root under a host-controlled local data location, separate from installed Experience manifests, creator workspaces, StoryBuilder canonical persistence, repository caches, and Workshop-owned content;
- use random session identifiers, restrictive current-user ACLs, bounded byte/count quotas, safe filenames, atomic writes, and explicit file-type/serialization validation;
- never execute staged content or treat it as a trusted manifest/package merely because it was written locally;
- have a documented retention/expiry policy and clear UI showing that staged work is temporary;
- be migrated only after successful identity establishment, authorization, destination selection, and explicit user confirmation; migration must validate content and use a recoverable atomic transfer;
- be securely discarded on user choice or expiry, with no cross-user/session visibility.

If the visitor chooses to remain mysterious, the host must block durable creation before any protected write. The user can continue guest-permitted exploration, but cannot keep authored state across sessions unless a separately designed guest export/portable artifact path is explicitly authorized. Do not use the protected Workshop store as a temporary buffer.

StoryBuilder owns workspace and temporal semantics, serialization, and provenance. AnyApp chooses the approved persistence scope and enforces identity/authorization before invoking durable StoryBuilder persistence. StoryBuilder must not implement a second identity system or infer that a local file path grants permission.

## 5. No-manifest startup versus supplied manifest

The existing source path already gives explicit launch requests and manifest files precedence over default startup. Preserve this ordering.

For a no-manifest launch:
- initialize host-safe local state;
- perform the Moniker/Workshop arrival;
- establish guest context by default if no authenticated principal is available;
- offer Hermit's identify/register/remain-mysterious choices;
- enter the Workshop Garden under the resulting host policy;
- offer the Forge as a destination, with authoring gated at the operation boundary.

For a supplied manifest/deep link:
- retain the requested Experience identity through host initialization and any install continuation;
- validate the manifest, immutable artifact references, publisher/provenance, host compatibility, and declared capability requests;
- apply guest/creator and per-Experience capability policy before activation;
- do not treat a manifest, deep link, ProfileId, persona, or UI selection as authentication or authorization.

A missing AnyApp installation is an acquisition/installation state, not a reason to alter the Experience's identity. After installation, the original request can be resumed only with explicit user confirmation.

## 6. First-run executable location and adjacent manifest discovery

The current Pages artifact can offer a self-contained Windows x64 `AnyApp.exe` from a matching successful build, but it is not a signed installer or a formal release. A self-contained executable can run from a user-selected directory; that does not mean AnyApp should silently relocate itself or assume every directory is writable.

Proposed first-run flow when the process is launched from Downloads or another transient location:

1. Explain that AnyApp is running from the current location and ask permission to place it in a more suitable location. Never infer consent from the fact that the executable is in Downloads.
2. Offer a recommended per-user install root (for example, under the user's LocalAppData Programs directory) and a user-selected alternative. The chosen root must be writable by that user without requiring elevation unless a separately approved installer explicitly requests it.
3. Explain that AnyApp can also be run in place; the user can move the self-contained executable themselves. Do not force relocation.
4. Do not move or replace the currently running executable in-place. Stage a verified copy, preserve the original, validate byte identity/signature where available, launch the staged copy, and complete a health/first-start check before offering to remove the original. If any step fails, leave the original runnable and report the failure.
5. Use a per-user, writable sibling content directory such as `Experiences/` or `Manifests/` beside the installed executable. This directory contains user-selected/imported manifest entry points, not trusted executable code. Validate each manifest and referenced artifact independently.
6. Keep mutable caches, logs, temporary guest staging, and creator workspaces in distinct host-controlled data roots; do not conflate them with the adjacent manifest-discovery folder.
7. If the user chooses a protected/non-writable location (for example, a machine-wide Program Files path), do not attempt to write manifests beside the executable. Offer a writable per-user sibling data location or a different installation root.

A production installer (such as a signed MSIX/MSI or another deliberately selected deployment format) may eventually own install path, protocol registration, updates, and uninstallation. The current direct-EXE development artifact must not pretend those installer guarantees exist.

## 7. Existing source facts and gaps

Verified on AnyApp `development` during this audit:

- `MainWindow.OnLoaded` checks published deep-link requests and local manifest-file arguments before the default Experience path.
- `StartDefaultExperienceAsync` uses `ExperienceStartupCoordinator.ReconcileAsync`, loading the last manifest/publication and checking repository availability; it can browse Experiences, launch the Forge fallback, or launch the selected manifest.
- The README documents a direct development CLI launch of the Moniker manifest. That is not the same as the no-manifest startup path: the current coordinator returns Browse Experiences when no cached manifest exists, and the host can fall back to the Forge Experience when no publications are listed.
- The Workshop Garden is already tracked as the intended manifest-driven, diegetic default landing environment in issue #34.
- The Forge is already specified as an Experience, not a host-specific application mode, in issue #6.
- `LastManifestStore` currently writes host recovery generations under `%LOCALAPPDATA%/TheSingularityWorkshop/AnyApp`.
- `StoryBuilderDesktopPersistenceStore` is currently a separate native authoring persistence path; it must not become the guest staging root.
- `AnyAppProtocolRegistration.Register()` is called during native window construction. It currently writes the per-user `HKCU\\Software\\Classes\\anyapp` protocol command using `Environment.ProcessPath` on each launch. This is not proof of a production installer, a signed package, a manifest file association, or a managed update/uninstall lifecycle. A relocation flow must re-register the protocol against the verified destination executable and account for the stale original command.
- The existing Profiles integration issue #33 already assigns authentication integration, principal resolution, authorization, persistence adapters, and trusted observer context to AnyApp, while Profiles owns profile/persona semantics and disclosure projections.
- The current README/Pages docs describe a direct self-contained EXE candidate as unsigned and not a trusted installer/release.

Not yet proven/implemented by this audit:
- the full Moniker-to-Garden spatial reveal described above;
- Hermit's recognition/identity conversation and guest choice;
- host-enforced guest-vs-creator write authorization;
- quarantined temporary guest staging and its expiry/migration rules;
- the adjacent manifest-discovery folder and its import/revalidation lifecycle;
- consented first-run executable relocation, staged copy/relaunch, rollback, update, or uninstall;
- a complete signed installer and registered manifest/protocol handoff on a clean Windows machine.

## 8. Acceptance tests

- No-manifest first run reaches the Workshop arrival and then the Garden without requiring identity.
- Existing authenticated principal is resolved through the trusted host boundary; unknown visitor defaults to guest.
- Hermit offers identify, register, and remain mysterious without blocking guest exploration.
- Guest can enter guest-permitted Experiences but cannot commit durable creator content through UI, API, bridge, or direct host calls.
- Temporary staging is isolated from LastManifestStore, StoryBuilder persistence, repository cache, and creator data; quota, expiry, cleanup, and cross-session isolation are tested.
- Guest staging migrates only after identity resolution, explicit confirmation, destination authorization, and successful validation; failures preserve the temporary source and do not create partial durable records.
- Private creator work never appears in public profile/observer projections without explicit consent.
- Forge remains a separately composed Experience; guest can inspect/enter only its guest surface, while authoring operations require creator authorization.
- Explicit manifest/deep-link launch continues to win over no-manifest startup and retains the requested Experience identity across host install continuation.
- Executable relocation requires consent, never overwrites the running image, verifies the staged copy, relaunches safely, and rolls back without deleting the original on failure.
- A non-writable install root never causes a manifest folder to be created in a protected location; per-user data paths remain separate.
- Imported/adjacent manifests are untrusted input and are validated before discovery or composition.
- Tests distinguish source/build validation from real Windows installer, protocol registration, and physical filesystem ACL evidence.

## 9. Ownership

- **AnyApp:** native host lifecycle, default startup orchestration, guest context, trusted principal integration, authorization, consent, temporary staging boundary, install location, manifest discovery, and protocol registration.
- **Profiles:** identity/persona/profile semantics, relationships, claims, and observer-specific disclosure projections. It does not authenticate or authorize AnyApp operations.
- **Forge Experience:** browsing, authoring, composing, and forging tools and navigation; it does not own host authentication or installation.
- **StoryBuilder:** workspace/temporal semantics, serialization, provenance, and restoration; it does not own AnyApp identity or decide which host storage scope is authorized.
- **Experiences / MicroBundleRepository / FSM_COS:** authored Experience declarations, immutable artifacts, retrieval, and composition under their existing contracts.
- **StoryBuilder narrative coordination:** cinematic and Hermit story beats may be authored with StoryBuilder, but the native host retains control of identity/permission state transitions.

## Guardrails

Work on `development`; preserve `master`. Do not merge, publish packages, sign, release, deploy Pages, delete branches, or close PRs without explicit authorization. Do not collect personal data or expose public identity by default. Do not silently relocate an executable, silently publish a guest artifact, or create durable data in protected Workshop storage for an unknown visitor.


## 10. Bundled host entry manifests

The Forge and Workshop Moniker entry manifests are embedded resources in the native assembly. They are host-owned bootstrap inputs, not loose files required beside `AnyApp.exe`; this keeps the single-file Windows download runnable when the visitor saves only the executable. User-imported manifests and their sidecar configuration files remain a separate, explicitly discovered input path and must not be assumed to be bundled.

## 11. Workshop Garden owner dependency

The runnable Workshop Garden is owned by the Experiences repository, not by this host. The active cross-repository implementation request is [Experiences #81 — Author the Workshop Garden Experience for AnyApp first-run arrival](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/81). That issue requires the canonical Experience identity/version, runnable manifest and entry composition, immutable MicroBundle dependencies, capability requests, guest-permitted interaction surface, and a resolving/composition test fixture. StoryBuilder continuity is coordinated separately through [StoryBuilder #21](https://github.com/TrentBest/StoryBuilder/issues/21).

The Experiences repository README identifies the existing Moniker (Experience 3101) and Forge (Experience 3201) seeds, but neither identity is a substitute for a Garden identity. AnyApp must wait for the Garden owner to publish its exact contract rather than aliasing Moniker or Forge, hard-coding a scene, or inventing a route.

Until that contract is available, no-manifest startup remains on the current honest safe path; explicit manifest and deep-link requests retain precedence. Once the Garden manifest is published, AnyApp can add the host-side default selection and policy/consent path against the exact immutable identity, with tests proving that the requested Garden is resolved and composed. This section records a cross-repository dependency, not a claim that the Garden or the complete first-run flow is implemented.
