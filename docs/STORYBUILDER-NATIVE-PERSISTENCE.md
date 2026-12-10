# StoryBuilder native persistence

AnyApp owns the native storage location and host lifecycle; StoryBuilder owns the persisted authoring formats and temporal semantics. The native host delegates aggregate encoding, validation, migration, and restoration to StoryBuilder.Persistence.

## Aggregate format

The native authoring session is stored through `LocalStoryWorkspaceRepository.SaveAuthoringAsync` and `LoadAuthoringAsync` as one atomic `SBA1` `.sbwa` file. The aggregate contains the canonical `SBW1` workspace and the independent `SFG1` Story Forge temporal archive. AnyApp does not duplicate those serializers or merge the two models into one source of truth.

The native store preserves a verified `StoryBuilderSourceIdentityMap` when one is present. StoryBuilder binds that map to the exact workspace bytes inside the aggregate. Workspace events and Story Forge events remain distinct records; a derived temporal projection is not persisted as a second archive.

## Compatibility and failure behavior

- The preferred `SBA1` aggregate is loaded first. If it exists but is corrupt or unsupported, loading fails closed; AnyApp does not fall back to an older copy.
- StoryBuilder.Persistence can read its legacy `.sbws` workspace and verified `.sbmap` identity sidecar. AnyApp upgrades that snapshot by writing `SBA1` before treating the migration as complete.
- AnyApp's original `StoryBuilder.workspace.bin` SBW1 file is still readable through StoryBuilder's existing `StoryWorkspaceBinaryDocument` reader. AnyApp writes the aggregate first and only then renames the old file to `.migrated`.
- A failed read or aggregate write leaves the original legacy file untouched.
- New writes persist workspace and Story Forge archive together through StoryBuilder's repository API.

## Verification

The native process-restart probe writes a workspace event/manuscript link plus a Story Forge timeline, event, and time-bounded entity-state fact. A separate AnyApp process restores the aggregate, queries the same timeline coordinate and entity, and checks stable record IDs, certainty, and provenance. This is CI evidence for the source-mode native host path; it does not claim that the WebDemo UI, native authoring UI, or published package-mode path has adopted every Story Forge authoring capability.

See [StoryBuilder's SBA1 contract](https://github.com/TrentBest/StoryBuilder/blob/development/src/StoryBuilder.Persistence/StoryBuilderAuthoringBinaryDocument.md) and [AnyApp issue #69](https://github.com/TrentBest/AnyApp/issues/69).
