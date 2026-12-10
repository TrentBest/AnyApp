#if WORKSHOP_STORYBUILDER
using System.IO;
using StoryBuilder.Core.Services;
using StoryBuilder.MicroBundle;
using StoryBuilder.Persistence;
using StoryBuilder.StoryForge;
using TheSingularityWorkshop.FSM_Serialization;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Persists the native StoryBuilder workspace and independent Story Forge archive through
/// StoryBuilder's authoritative SBA1 aggregate repository. Legacy workspace-only saves are
/// upgraded only after the aggregate write succeeds; a corrupt preferred aggregate fails closed.
/// </summary>
internal sealed class StoryBuilderDesktopPersistenceStore
{
    private const string LegacyFileName = "StoryBuilder.workspace.bin";
    private readonly string _rootDirectory;
    private readonly string _legacyWorkspacePath;
    private readonly LocalStoryWorkspaceRepository _repository;
    private StoryBuilderSourceIdentityMap? _sourceIdentityMap;

    public StoryBuilderDesktopPersistenceStore(string? rootDirectory = null)
    {
        _rootDirectory = Path.GetFullPath(rootDirectory ?? GetStorageDirectory());
        _legacyWorkspacePath = Path.Combine(_rootDirectory, LegacyFileName);
        _repository = new LocalStoryWorkspaceRepository(_rootDirectory);
    }

    public static string GetStorageDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheSingularityWorkshop",
            "AnyApp");

    public string GetAuthoringPath() =>
        Path.Combine(_rootDirectory, $"bundle-{StoryBuilderAuthoringBundle.BundleId:X16}.sbwa");

    /// <summary>Loads the preferred SBA1 snapshot, or explicitly upgrades a legacy workspace-only save.</summary>
    public bool LoadIfPresent(StoryBuilderSession session, out StoryForgeArchive storyForge)
    {
        ArgumentNullException.ThrowIfNull(session);

        // LoadAuthoringAsync deliberately fails closed if the preferred SBA1 file exists but is corrupt.
        var snapshot = _repository.LoadAuthoringAsync(StoryBuilderAuthoringBundle.BundleId)
            .GetAwaiter().GetResult();
        if (snapshot is not null)
        {
            session.RestoreFrom(snapshot.Session.Workspace, snapshot.Session.Vocabulary.ExportConcepts());
            storyForge = snapshot.StoryForge;
            _sourceIdentityMap = snapshot.SourceIdentityMap;

            if (snapshot.IsLegacyWorkspaceOnly)
                Save(session, storyForge);

            return true;
        }

        // Compatibility for AnyApp's original workspace.bin path. Reuse StoryBuilder's
        // existing SBW1 reader; never duplicate or reinterpret its binary format.
        if (!File.Exists(_legacyWorkspacePath))
        {
            storyForge = new StoryForgeArchive();
            return false;
        }

        var bytes = File.ReadAllBytes(_legacyWorkspacePath);
        var document = new StoryWorkspaceBinaryDocument();
        document.Unpack(new MemoryBinaryStream(bytes));
        document.RestoreInto(session);
        storyForge = new StoryForgeArchive();

        // The old file is retained as a backup until the SBA1 aggregate is durable.
        Save(session, storyForge);
        File.Move(_legacyWorkspacePath, _legacyWorkspacePath + ".migrated", overwrite: true);
        return true;
    }

    /// <summary>Atomically saves the workspace and temporal archive as one SBA1 snapshot.</summary>
    public void Save(StoryBuilderSession session, StoryForgeArchive storyForge)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(storyForge);
        _repository.SaveAuthoringAsync(
                StoryBuilderAuthoringBundle.BundleId,
                session,
                storyForge,
                _sourceIdentityMap)
            .GetAwaiter().GetResult();
    }
}
#endif
