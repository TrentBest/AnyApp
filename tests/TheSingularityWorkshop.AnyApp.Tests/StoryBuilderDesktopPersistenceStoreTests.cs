#if WORKSHOP_STORYBUILDER
using System.Diagnostics;
using StoryBuilder.MicroBundle;
using StoryBuilder.Core.Services;
using StoryBuilder.Persistence;
using TheSingularityWorkshop.FSM_Serialization;
using StoryBuilder.StoryForge;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class StoryBuilderDesktopPersistenceStoreTests
{
    [Fact]
    public void SaveAndLoad_RestoresWorkspaceAndStoryForgeAggregateWithStableIdentity()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var original = new StoryBuilderAuthoringBundle().CreateSession("Persistence test");
            var surface = new StoryBuilderAuthoringSurface(original);
            Assert.True(surface.Execute(StoryBuilderAuthoringCommands.CreateEvent, "Opening incident").Succeeded);
            Assert.True(surface.Execute(StoryBuilderAuthoringCommands.CreateManuscriptSection, "Chapter one").Succeeded);
            Assert.True(surface.Execute(StoryBuilderAuthoringCommands.LinkLatestEventToLatestSection).Succeeded);

            var expectedEventIds = original.Workspace.Events.Select(item => item.Id).ToArray();
            var expectedManuscriptIds = original.Workspace.Manuscripts.Select(item => item.Id).ToArray();
            var timeline = new StoryTimeline("main", "Main timeline", "years", 1m);
            var archive = new StoryForgeArchive(
                timelines: [timeline],
                events: [new StoryBuilder.StoryForge.StoryEvent(
                    "event-1", "Opening incident", timeline.At(12m), ["entity-1"],
                    StoryCertainty.Inferred, [new StoryProvenance("source-1", "Test source", "chapter-1")])],
                stateFacts: [new EntityStateFact(
                    "fact-1", "entity-1", "status", "active",
                    new StoryTimeRange(timeline.At(10m), timeline.At(20m)),
                    StoryCertainty.Contested,
                    [new StoryProvenance("source-2", "Fact source", "note-2")])]);

            var store = new StoryBuilderDesktopPersistenceStore(directory);
            store.Save(original, archive);
            var aggregateBytes = File.ReadAllBytes(store.GetAuthoringPath());

            var restored = new StoryBuilderAuthoringBundle().CreateSession("Fresh session");
            Assert.True(store.LoadIfPresent(restored, out var restoredArchive));
            Assert.Equal("Persistence test", restored.Workspace.Name);
            Assert.Equal(expectedEventIds, restored.Workspace.Events.Select(item => item.Id).ToArray());
            Assert.Equal(expectedManuscriptIds, restored.Workspace.Manuscripts.Select(item => item.Id).ToArray());

            var query = new TemporalQueryEngine(restoredArchive.Events, restoredArchive.StateFacts)
                .QueryAt(new TemporalQuery(new StoryTime("main", 12m), "entity-1"));
            var restoredEvent = Assert.Single(query.Events);
            var restoredFact = Assert.Single(query.StateFacts);
            Assert.Equal("event-1", restoredEvent.Id);
            Assert.Equal(StoryCertainty.Inferred, restoredEvent.Certainty);
            Assert.Equal("source-1", Assert.Single(restoredEvent.Provenance).SourceId);
            Assert.Equal("fact-1", restoredFact.Id);
            Assert.Equal(StoryCertainty.Contested, restoredFact.Certainty);
            Assert.Equal("source-2", Assert.Single(restoredFact.Provenance).SourceId);

            store.Save(restored, restoredArchive);
            Assert.Equal(aggregateBytes, File.ReadAllBytes(store.GetAuthoringPath()));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadIfPresent_UpgradesLegacyWorkspaceOnlySaveAfterAggregateWrite()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var original = new StoryBuilderAuthoringBundle().CreateSession("Legacy workspace");
            var surface = new StoryBuilderAuthoringSurface(original);
            Assert.True(surface.Execute(StoryBuilderAuthoringCommands.CreateEvent, "Legacy event").Succeeded);
            using var memory = new MemoryBinaryStream();
            StoryWorkspaceBinaryDocument.FromSession(original).Pack(memory);
            var legacyPath = Path.Combine(directory, "StoryBuilder.workspace.bin");
            File.WriteAllBytes(legacyPath, memory.ToArray());

            var store = new StoryBuilderDesktopPersistenceStore(directory);
            var restored = new StoryBuilderAuthoringBundle().CreateSession("Fresh session");
            Assert.True(store.LoadIfPresent(restored, out var archive));

            Assert.Contains(restored.Workspace.Events, item => item.Title == "Legacy event");
            Assert.Empty(archive.Events);
            Assert.True(File.Exists(store.GetAuthoringPath()));
            Assert.True(File.Exists(legacyPath + ".migrated"));
            Assert.False(File.Exists(legacyPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void NativeApplication_RestoresWorkspaceAndTemporalArchiveAcrossProcessRestart()
    {
        var assemblyPath = typeof(MainWindow).Assembly.Location;
        var applicationPath = Path.ChangeExtension(assemblyPath, ".exe");
        Assert.True(File.Exists(applicationPath), $"Native AnyApp apphost was not found at '{applicationPath}'.");

        var directory = CreateTemporaryDirectory();
        try
        {
            RunPersistenceProbe(applicationPath, "write", directory);
            Assert.True(File.Exists(Path.Combine(directory, $"bundle-{StoryBuilderAuthoringBundle.BundleId:X16}.sbwa")),
                "The first application process did not write an SBA1 aggregate.");
            RunPersistenceProbe(applicationPath, "verify", directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadIfPresent_WhenPreferredAggregateIsUnreadable_FailsClosedAndPreservesIt()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var store = new StoryBuilderDesktopPersistenceStore(directory);
            var path = store.GetAuthoringPath();
            var invalidBytes = new byte[] { 0x53, 0x42, 0x41, 0x31, 0xFF, 0x19 };
            File.WriteAllBytes(path, invalidBytes);

            var session = new StoryBuilderAuthoringBundle().CreateSession("Must remain empty");
            Assert.ThrowsAny<Exception>(() => store.LoadIfPresent(session, out _));

            Assert.Equal(invalidBytes, File.ReadAllBytes(path));
            Assert.Empty(session.Workspace.Events);
            Assert.Empty(session.Workspace.Manuscripts);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void RunPersistenceProbe(string applicationPath, string mode, string path)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = applicationPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList =
            {
                $"--storybuilder-persistence-probe={mode}",
                $"--storybuilder-probe-path={path}"
            }
        }) ?? throw new InvalidOperationException("Could not start the native AnyApp process.");

        if (!process.WaitForExit(30_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"The native AnyApp '{mode}' persistence probe did not exit within 30 seconds.");
        }

        Assert.True(process.ExitCode == 0, $"The native AnyApp '{mode}' persistence probe exited with code {process.ExitCode}.");
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "AnyApp-StoryBuilder-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
#endif
