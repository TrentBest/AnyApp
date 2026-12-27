<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# AnyApp startup, offline recovery, and cached Experiences

AnyApp starts by reconciling the last locally usable Experience with the current publication catalog. This is a recovery policy for the desktop host; it does not change FSM_COS composition rules or authorize the host to choose an arbitrary Experience.

## What happens at startup

1. AnyApp first handles explicit published deep-link requests and local manifest-file arguments; these take precedence over default startup.
2. On the no-explicit-request path, AnyApp loads the last cached manifest and its optional publication record.
3. If there is no usable cached manifest, the coordinator returns the Experience Browser decision. The host lists published Experiences; if the list is empty, the Browser remains open with an empty-catalogue message. Forge is available only through the explicit Workshop Home navigation action.
4. If the catalog is reachable, AnyApp compares the cached publication identity and version with the catalog.
5. If the publication is unchanged, AnyApp can resume the cached manifest without fetching the immutable manifest again.
6. If the publication changed, AnyApp fetches the current manifest and verifies that its Experience identity and version match the catalog entry before using it.
7. If the catalog cannot be reached, AnyApp may resume the last valid cached manifest. It does not rewrite the cached publication identity based on an offline observation.
8. If a previously published Experience is no longer present in the catalog, or a refreshed manifest does not match the catalog identity, the host returns to the Experience Browser rather than silently launching a different Experience.

**The Experience Browser and Forge are distinct.** The Browser is a host presentation surface for published Experience selection. The Forge is itself an Experience, composed through the normal host path; it is not merely another name for the host's browse UI. The `WORKSHOP HOME` navigation action explicitly opens Forge as a destination. Startup reconciliation never selects Forge as an implicit recovery or default fallback.

## Offline behavior

An unavailable catalog is not evidence that a publication has changed or been withdrawn. When a valid local manifest is available, a network failure or catalog-request timeout allows the host to continue from that cached manifest while leaving publication identity unchanged.

This is a best-effort offline path, not a guarantee that every Experience can run offline. The manifest and its required artifacts must already be available and usable locally; any later repository access required by composition can still fail independently.

Explicit cancellation initiated by the caller remains cancellation. It is not converted into an offline-success result.

## How the cache stays recoverable

The cache uses generation-scoped storage:

- `generations/{generation-id}/manifest.json` stores the manifest bytes.
- `generations/{generation-id}/configuration/{BundleId}.bin` stores configuration sidecars for that generation.
- `generations/{generation-id}/publication.json`, when present, stores the publication identity and a SHA-256 digest of the manifest bytes.
- `active-generation.txt` identifies the active generation.

A save writes the candidate generation before promoting the active-generation pointer. The pointer is the commit point: a failed write before promotion leaves the previously active generation selected. Older generations are retained rather than being overwritten as part of the save. The publication record is checked against both the manifest digest and the manifest's Experience identity/version before it is trusted.

Legacy flat cache files remain supported for compatibility. New writes use generation-based storage.

## First-run direction versus current recovery behavior

The intended no-manifest first-run destination is the Workshop Garden, introduced by the Moniker and Hermit's guest/identity choice. That sequence is tracked by [Workshop Garden #34](https://github.com/TrentBest/AnyApp/issues/34) and specified in [First-run guest, identity, and installation](FIRST-RUN-GUEST-AND-INSTALLATION.md). It is **not yet the current no-manifest implementation**. The existing coordinator still returns Browse Experiences when there is no cached manifest, and an empty catalogue remains in the Browser. Forge is reachable only through explicit Workshop Home navigation. Do not describe the Garden, Hermit recognition, guest gating, or temporary guest staging as implemented until source and tests prove them.

## What users should do

- **First launch or no valid cache:** the current implementation opens the Experience Browser; an empty catalogue stays there. Use the explicit `WORKSHOP HOME` navigation action to enter Forge. The intended Garden-first guest flow remains planned.
- **Catalog temporarily unavailable:** restart or retry when the service is reachable. If a valid cached manifest exists, AnyApp can resume it without changing the recorded publication identity.
- **A publication is missing or has changed:** AnyApp returns to the Experience Browser so the visitor can choose an available destination. It does not redirect automatically to Forge or assume the cached version is still current.
- **Cache files appear damaged:** preserve the cache for diagnosis. Do not manually edit the manifest, publication record, generation folders, or active pointer; the digest and identity checks are intended to detect inconsistent data.

## Trust and composition boundaries

The catalog supplies publication state; the cached manifest supplies the last locally known composition request; the repository supplies immutable MicroBundle artifacts; FSM_COS composes a validated runtime; AnyApp owns desktop startup and presentation. These roles are deliberately separate.

Offline recovery does not bypass repository-source identity validation, change the meaning of manifest roots, or treat transitive artifact dependencies as additional composition roots.

## Verification

The automated AnyApp test suite covers cache-generation promotion failure, catalog timeout recovery without a live catalog, and returning to the Experience Browser when a saved publication disappears or its refreshed manifest identity does not match. The CI workflow builds the Renderer source graph, restores and builds AnyApp in repository-source mode, and runs the AnyApp tests on a Windows runner.

For current verification, consult the [AnyApp CI workflow](https://github.com/TrentBest/AnyApp/actions/workflows/dotnet.yml) and the tracked [startup/cache recovery work](https://github.com/TrentBest/AnyApp/issues/30). This document describes intended observable behavior; it is not a claim that offline execution can succeed when required artifacts are absent.


---

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>
