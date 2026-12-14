# AnyApp Experience Navigation

## Purpose

AnyApp is the persistent native host. Changing Experiences is a host navigation operation; an Experience or MicroBundle must not be responsible for providing the only way out of itself.

## Current interaction

The native window now owns a persistent navigation strip above the active presentation:

- **EXPERIENCES** opens the published Experience catalog.
- Selecting an Experience door retrieves its immutable artifact, composes its manifest through FSM_COS, and presents it in the existing AnyApp window.
- **RESUME** re-enters the last successfully used non-Forge Experience from the local crash-safe cache.
- **WORKSHOP HOME** returns to the Forge entry Experience.

The navigation strip is part of the host window, not the active Experience's semantic GUI tree. It therefore remains available while the user is inside any Experience that AnyApp currently renders.

## External Experience handoff

The per-user `anyapp` protocol registration points Windows at the current process executable. A publisher/launcher can hand AnyApp an Experience request using this URI shape:

```text
anyapp://experience/{experienceId}/{version}/{contentHash}?token={launchToken}
```

The host detects an explicit `anyapp:` launch argument before local-manifest or default startup. A malformed explicit URI is shown as a rejected request; it does not silently fall through into an unrelated Experience. The host parses the URI before configuring the web bridge or starting composition. The parser requires the `anyapp` scheme, the `experience` authority, a nonzero numeric Experience ID, exactly two nonempty path identity fields, and exactly one nonempty `token` query field. It rejects user-info, explicit ports, fragments, extra/empty path segments, path separators hidden by percent encoding, control characters, unknown query fields, and duplicate token fields. A version containing an encoded plus sign remains valid.

The launch token is passed to the native web bridge as its per-launch credential. It is not publisher authentication, a signature, or permission to execute a manifest. The requested Experience is retrieved through the configured catalog client; the returned manifest's Experience ID and version are checked against the request before the normal manifest-intent validation and FSM_COS composition path begins. The immutable content hash remains part of the catalog publication reference.

**Security boundary:** URI parsing establishes only a well-formed request shape. It does not prove publisher identity, artifact provenance, capability consent, or authorization. The manifest remains declarative input; trust and capability policy must be enforced by the owning host/repository contracts. A browser must not treat a custom protocol URI as privileged authority.

## Lifecycle and persistence

Selecting a published Experience follows the existing ExperienceCatalogClient and LaunchManifestAsync path. The last successfully entered non-Forge Experience remains the startup candidate through LastManifestStore. Forge remains the stable Workshop entry point and is not persisted as the last-run destination.

RESUME uses the same validated local manifest cache and its optional immutable publication identity. It does not fetch a newer version or silently change the selected Experience; it re-enters the cached last-successful destination. If no valid cached destination exists, AnyApp reports that there is nothing to resume.

## Current boundary

This is a first native navigation slice, not yet a complete Experience shell. The current catalog cards are identified by Experience ID and version; richer publisher-provided names, descriptions, icons, categories, search, and favorites remain future catalog-contract/UI work. RESUME restores the last successful non-Forge Experience, not an arbitrary history of previously visited Experiences.

## Acceptance checks

1. Start AnyApp in its normal startup path.
2. Enter any available Experience.
3. Use **EXPERIENCES** without closing or restarting AnyApp.
4. Enter a different catalog Experience.
5. Use **RESUME** and confirm the last successfully used non-Forge Experience opens again.
6. Use **WORKSHOP HOME** and confirm the Forge entry Experience opens.
7. Repeat from the Forge and from a non-Forge Experience.
8. Confirm that the last successfully entered non-Forge Experience remains the next normal startup candidate.
9. Parse valid Experience handoff URIs and reject malformed, ambiguous, or authority-confused variants before bridge startup.
10. Confirm the launch token is used only as the per-launch bridge credential and does not substitute for publisher trust or capability authorization.

No automatic deployment or release is part of this change.
