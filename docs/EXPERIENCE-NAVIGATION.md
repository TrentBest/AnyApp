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

No automatic deployment or release is part of this change.
