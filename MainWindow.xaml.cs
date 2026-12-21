using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TheSingularityWorkshop.FSM_COS;
#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;
using TheSingularityWorkshop.AnyApp.Recording;
#endif
using TheSingularityWorkshop.Experiences.Moniker;
using TheSingularityWorkshop.Experiences.Moniker.Motion.Wave;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.GUI.WPF;
using TheSingularityWorkshop.Workshop.Gui;
#if WORKSHOP_STORYBUILDER
using StoryBuilder.MicroBundle;
using StoryBuilder.Persistence;
using StoryBuilder.StoryForge;
#endif

namespace TheSingularityWorkshop.AnyApp;

public partial class MainWindow : Window
{
    private static readonly Uri DefaultRepositoryEndpoint = new("http://localhost:5000/");
    private readonly WrapPanel _experienceDoors = new();
    private readonly TextBlock _status = new();
    private readonly AnyAppWebBridge _webBridge = new();
    private AnyAppLivingDemo? _livingDemo;
    private GuiNode? _currentMonikerRoot;
    private IMonikerMotion? _currentMonikerMotion;
    private bool _monikerMotionEnabled;
    private FirstPersonHostController? _firstPersonController;
    private WpfFirstPersonInputAdapter? _firstPersonInput;
#if WORKSHOP_STORYBUILDER
    private StoryBuilderAuthoringSurface? _storyBuilderSurface;
    private readonly StoryBuilderDesktopPersistenceStore _storyBuilderPersistenceStore = new();
    private StoryForgeArchive _storyForgeArchive = new();
    private bool _storyBuilderPersistenceAvailable = true;
#endif

    public MainWindow()
    {
        InitializeComponent();
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANYAPP_STARTUP_RENDER_MARKER")))
            ContentRendered += OnStartupContentRendered;
        AnyAppProtocolRegistration.Register();
        Loaded += OnLoaded;
        Closed += (_, _) => { _livingDemo?.Dispose(); _webBridge.Dispose(); };
        _webBridge.CommandReceived += HandleBridgeCommand;
    }

    private void OnStartupContentRendered(object? sender, EventArgs e)
    {
        ContentRendered -= OnStartupContentRendered;
        var markerPath = Environment.GetEnvironmentVariable("ANYAPP_STARTUP_RENDER_MARKER");
        if (string.IsNullOrWhiteSpace(markerPath))
            return;

        try
        {
            var fullPath = System.IO.Path.GetFullPath(markerPath);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, DateTimeOffset.UtcNow.ToString("O"));
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError($"Could not write startup render marker: {exception}");
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

#if WORKSHOP_STORYBUILDER
        if (TryRunStoryBuilderPersistenceProbe())
            return;
#endif

        var launchRequestArgument = GetLaunchRequestArgument();
        if (launchRequestArgument is not null)
        {
            var launchRequest = AnyAppLaunchRequest.TryParse(launchRequestArgument);
            if (launchRequest is null)
            {
                ShowMessage(
                    "The requested Experience link is invalid.",
                    "AnyApp rejected the explicit launch URI before starting the bridge or composing an Experience.");
                return;
            }

            _webBridge.SetLaunchToken(launchRequest.LaunchToken);
            if (AnyAppCreativeModelHostFactory.TryCreateFromEnvironment(
                    out var creativeModelHost,
                    out var creativeHostStatus))
            {
                _webBridge.ConfigureCreativeModelHost(creativeModelHost);
            }
            else
            {
                System.Diagnostics.Trace.TraceInformation(creativeHostStatus);
            }

            await LaunchPublishedExperienceAsync(launchRequest);
            return;
        }

        var launchFile = GetLaunchFile();
        if (launchFile is not null)
        {
            await LaunchManifestFileAsync(launchFile);
            return;
        }

#if WORKSHOP_STORYBUILDER
        if (Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "--storybuilder", StringComparison.OrdinalIgnoreCase)))
        {
            StartStoryBuilder();
            return;
        }
#endif

        if (Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "--environment-builder", StringComparison.OrdinalIgnoreCase)))
        {
            Title = "AnyApp — Environment Builder (native proof)";
            RootHost.Children.Clear();
            RootHost.Children.Add(new TheSingularityWorkshop.AnyApp.Environments.EnvironmentAuthoringSurface());
            return;
        }

#if WORKSHOP_USE_REPOSITORY_SOURCES
        if (Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "--audio-loopback-diagnostic", StringComparison.OrdinalIgnoreCase)))
        {
            Title = "AnyApp — Windows system-audio loopback diagnostic";
            var diagnostic = new WindowsAudioLoopbackDiagnosticWindow { Owner = this };
            diagnostic.ShowDialog();
            Close();
            return;
        }

        if (Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "--recording-session", StringComparison.OrdinalIgnoreCase)))
        {
            Title = "AnyApp — Local Recording Session";
            var recording = new RecordingSessionWindow { Owner = this };
            recording.ShowDialog();
            Close();
            return;
        }
#endif

        if (Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "--first-person-input-proof", StringComparison.OrdinalIgnoreCase)))
        {
            StartFirstPersonInputProof();
            return;
        }

        if (Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "--renderer-proof", StringComparison.OrdinalIgnoreCase)))
        {
            RootHost.Children.Clear();
            RootHost.Children.Add(new RendererDesktopProofView());
            return;
        }

        await StartDefaultExperienceAsync();
    }

#if WORKSHOP_STORYBUILDER
    /// <summary>
    /// Headless process-level smoke probe used by CI to prove a workspace survives
    /// application shutdown and a second application process.
    /// </summary>
    private static bool TryRunStoryBuilderPersistenceProbe()
    {
        var arguments = Environment.GetCommandLineArgs();
        var modeArgument = arguments.FirstOrDefault(argument =>
            argument.StartsWith("--storybuilder-persistence-probe=", StringComparison.OrdinalIgnoreCase));
        if (modeArgument is null)
            return false;

        var pathArgument = arguments.FirstOrDefault(argument =>
            argument.StartsWith("--storybuilder-probe-path=", StringComparison.OrdinalIgnoreCase));
        var path = pathArgument?["--storybuilder-probe-path=".Length..];
        var mode = modeArgument["--storybuilder-persistence-probe=".Length..];

        try
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A --storybuilder-probe-path is required.");

            if (string.Equals(mode, "write", StringComparison.OrdinalIgnoreCase))
            {
                var session = new StoryBuilderAuthoringBundle().CreateSession("Process restart proof");
                var surface = new StoryBuilderAuthoringSurface(session);
                if (!surface.Execute(StoryBuilderAuthoringCommands.CreateEvent, "Restart-surviving event").Succeeded ||
                    !surface.Execute(StoryBuilderAuthoringCommands.CreateManuscriptSection, "Restart-surviving chapter").Succeeded ||
                    !surface.Execute(StoryBuilderAuthoringCommands.LinkLatestEventToLatestSection).Succeeded ||
                    !surface.Execute(StoryBuilderAuthoringCommands.SetPassageTitleDraft, "Restart-surviving passage title").Succeeded ||
                    !surface.Execute(StoryBuilderAuthoringCommands.SetPassageBodyDraft, "This authored passage survived a complete AnyApp process restart.").Succeeded ||
                    !surface.Execute(StoryBuilderAuthoringCommands.SavePassage).Succeeded)
                    throw new InvalidOperationException("Could not create, edit, and link the persistence probe records.");

                var timeline = new StoryTimeline("probe-timeline", "Process restart timeline", "years", 1m);
                var archive = new StoryForgeArchive(
                    timelines: [timeline],
                    events:
                    [
                        new StoryBuilder.StoryForge.StoryEvent(
                            "probe-event",
                            "Restart-surviving temporal event",
                            timeline.At(42m),
                            ["probe-entity"],
                            StoryCertainty.Inferred,
                            [new StoryProvenance("probe-source", "AnyApp process restart acceptance evidence", "issue-69")])
                    ],
                    stateFacts:
                    [
                        new EntityStateFact(
                            "probe-fact",
                            "probe-entity",
                            "status",
                            "active",
                            new StoryTimeRange(timeline.At(40m), timeline.At(50m)),
                            StoryCertainty.Contested,
                            [new StoryProvenance("probe-fact-source", "Temporal fact provenance survives restart", "issue-69")])
                    ]);
                new StoryBuilderDesktopPersistenceStore(path).Save(session, archive);
            }
            else if (string.Equals(mode, "verify", StringComparison.OrdinalIgnoreCase))
            {
                var session = new StoryBuilderAuthoringBundle().CreateSession("Fresh process");
                var store = new StoryBuilderDesktopPersistenceStore(path);
                if (!store.LoadIfPresent(session, out var archive))
                    throw new InvalidDataException("The previous process did not create a workspace save.");

                var storyEvent = session.Workspace.Events.SingleOrDefault(item => item.Title == "Restart-surviving event")
                    ?? throw new InvalidDataException("The saved event was not restored.");
                var section = session.Workspace.Manuscripts
                    .SelectMany(manuscript => manuscript.Sections)
                    .SingleOrDefault(item => item.Title == "Restart-surviving passage title")
                    ?? throw new InvalidDataException("The saved manuscript section was not restored.");
                if (!section.EventIds.Contains(storyEvent.Id))
                    throw new InvalidDataException("The event-to-manuscript link did not survive process restart.");
                if (!string.Equals(section.Body, "This authored passage survived a complete AnyApp process restart.", StringComparison.Ordinal))
                    throw new InvalidDataException("The edited passage body did not survive process restart.");

                var temporal = new TemporalQueryEngine(archive.Events, archive.StateFacts)
                    .QueryAt(new TemporalQuery(new StoryTime("probe-timeline", 42m), "probe-entity"));
                var restoredEvent = temporal.Events.SingleOrDefault(item => item.Id == "probe-event")
                    ?? throw new InvalidDataException("The Story Forge event was not restored at its timeline coordinate.");
                var restoredFact = temporal.StateFacts.SingleOrDefault(item => item.Id == "probe-fact")
                    ?? throw new InvalidDataException("The time-bounded Story Forge fact was not restored.");
                if (restoredEvent.Certainty != StoryCertainty.Inferred ||
                    restoredEvent.Provenance.Single().SourceId != "probe-source" ||
                    restoredFact.Certainty != StoryCertainty.Contested ||
                    restoredFact.Provenance.Single().SourceId != "probe-fact-source")
                    throw new InvalidDataException("Story Forge certainty or provenance did not survive process restart.");
            }
            else
            {
                throw new ArgumentException($"Unsupported persistence probe mode '{mode}'.");
            }

            Application.Current.Shutdown(0);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"StoryBuilder persistence probe failed: {exception}");
            Application.Current.Shutdown(1);
        }

        return true;
    }
#endif

#if WORKSHOP_STORYBUILDER
    /// <summary>Starts a native StoryBuilder session and restores its host-local binary workspace.</summary>
    private void StartStoryBuilder()
    {
        var session = new StoryBuilderAuthoringBundle().CreateSession("AnyApp StoryBuilder");
        _storyBuilderPersistenceAvailable = true;

        try
        {
            _storyBuilderPersistenceStore.LoadIfPresent(session, out _storyForgeArchive);
        }
        catch (Exception exception) when (
            exception is IOException
                or InvalidDataException
                or ArgumentException
                or FormatException
                or InvalidOperationException)
        {
            // Keep the original unreadable save intact; never silently replace it with an empty session.
            _storyBuilderPersistenceAvailable = false;
            Title = $"AnyApp — StoryBuilder — Save not loaded: {exception.Message}";
        }

        _storyBuilderSurface = new StoryBuilderAuthoringSurface(session);
        if (_storyBuilderPersistenceAvailable)
            Title = "AnyApp — StoryBuilder";

        RootHost.Children.Clear();
        RootHost.Children.Add(WpfGuiRenderer.Render(
            _storyBuilderSurface.Root,
            HandleStoryBuilderCommand,
            HandleStoryBuilderControlValue));
    }

    /// <summary>Dispatches explicit StoryBuilder commands, persists successful edits, and refreshes the view.</summary>
    private void HandleStoryBuilderCommand(string commandId)
    {
        if (_storyBuilderSurface is null)
            return;

        if (commandId is not (
            StoryBuilderAuthoringCommands.CreateTimeline or
            StoryBuilderAuthoringCommands.CreateCharacter or
            StoryBuilderAuthoringCommands.CreateScene or
            StoryBuilderAuthoringCommands.CreateManuscript or
            StoryBuilderAuthoringCommands.CreateEvent or
            StoryBuilderAuthoringCommands.CreateManuscriptSection or
            StoryBuilderAuthoringCommands.LinkLatestEventToLatestSection or
            StoryBuilderAuthoringCommands.CreatePublicationOutlet or
            StoryBuilderAuthoringCommands.SavePassage or
            StoryBuilderAuthoringCommands.ComposeSceneNarration or
            StoryBuilderAuthoringCommands.AcceptSceneNarration))
        {
            Title = $"AnyApp — StoryBuilder — Rejected command: {commandId}";
            return;
        }

        try
        {
            var result = _storyBuilderSurface.Execute(commandId);
            if (!result.Succeeded)
            {
                Title = $"AnyApp — StoryBuilder — {result.Message}";
                return;
            }

            if (_storyBuilderPersistenceAvailable)
            {
                try
                {
                    _storyBuilderPersistenceStore.Save(_storyBuilderSurface.Session, _storyForgeArchive);
                    Title = $"AnyApp — StoryBuilder — {result.Message} Saved.";
                }
                catch (Exception exception) when (
                    exception is IOException
                        or UnauthorizedAccessException
                        or InvalidDataException
                        or ArgumentException
                        or InvalidOperationException)
                {
                    Title = $"AnyApp — StoryBuilder — Edit created but not saved: {exception.Message}";
                }
            }
            else
            {
                Title = $"AnyApp — StoryBuilder — Edit is session-only; unreadable save preserved.";
            }

            RootHost.Children.Clear();
            RootHost.Children.Add(WpfGuiRenderer.Render(
            _storyBuilderSurface.Root,
            HandleStoryBuilderCommand,
            HandleStoryBuilderControlValue));
        }
        catch (Exception exception)
        {
            Title = $"AnyApp — StoryBuilder — {exception.Message}";
        }
    }

    /// <summary>Dispatches only known StoryBuilder semantic control IDs to bounded commands.</summary>
    private void HandleStoryBuilderControlValue(string changeCommandId, string? value)
    {
        if (_storyBuilderSurface is null)
            return;

        var commandId = changeCommandId switch
        {
            StoryBuilderAuthoringCommands.SetDraftName => StoryBuilderAuthoringCommands.SetDraftName,
            StoryBuilderAuthoringCommands.SelectManuscript => StoryBuilderAuthoringCommands.SelectManuscript,
            StoryBuilderAuthoringCommands.SelectPassage => StoryBuilderAuthoringCommands.SelectPassage,
            StoryBuilderAuthoringCommands.SelectScene => StoryBuilderAuthoringCommands.SelectScene,
            StoryBuilderAuthoringCommands.SetNarrationAuthorDraft => StoryBuilderAuthoringCommands.SetNarrationAuthorDraft,
            StoryBuilderAuthoringCommands.SetPassageTitleDraft => StoryBuilderAuthoringCommands.SetPassageTitleDraft,
            StoryBuilderAuthoringCommands.SetPassageBodyDraft => StoryBuilderAuthoringCommands.SetPassageBodyDraft,
            _ => null
        };
        if (commandId is null)
        {
            Title = $"AnyApp — StoryBuilder — Rejected control command: {changeCommandId}";
            return;
        }

        try
        {
            var result = _storyBuilderSurface.Execute(commandId, value);
            if (!result.Succeeded)
            {
                Title = $"AnyApp — StoryBuilder — {result.Message}";
                return;
            }

            if (commandId is StoryBuilderAuthoringCommands.SelectManuscript or StoryBuilderAuthoringCommands.SelectPassage or StoryBuilderAuthoringCommands.SelectScene)
            {
                RootHost.Children.Clear();
                RootHost.Children.Add(WpfGuiRenderer.Render(
                    _storyBuilderSurface.Root,
                    HandleStoryBuilderCommand,
                    HandleStoryBuilderControlValue));
                Title = $"AnyApp — StoryBuilder — {result.Message}";
                return;
            }

            // Preserve native text-box focus while the author types. SavePassage is the
            // explicit commit point that refreshes the projection and persists the workspace. Narration author drafts stay local until acceptance.
            Title = commandId == StoryBuilderAuthoringCommands.SetDraftName
                ? "AnyApp — StoryBuilder — Name draft updated."
                : "AnyApp — StoryBuilder — Passage draft updated.";
        }
        catch (Exception exception)
        {
            Title = $"AnyApp — StoryBuilder — {exception.Message}";
        }
    }
#endif

    /// <summary>Starts an explicit native input proof without taking over ordinary Experience input.</summary>
    private void StartFirstPersonInputProof()
    {
        Title = "AnyApp — First-person input acquisition proof";
        _firstPersonController = new FirstPersonHostController("workshop.world", "metre");
        _firstPersonInput = new WpfFirstPersonInputAdapter(this, _firstPersonController);

        var pose = new TextBlock
        {
            Text = "Position: 0.000, 0.000, 0.000\nYaw: 0.0°   Pitch: 0.0°",
            FontSize = 20,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 18, 0, 18)
        };
        _firstPersonInput.SnapshotChanged += snapshot =>
        {
            pose.Text = $"Position: {snapshot.X:0.000}, {snapshot.Y:0.000}, {snapshot.Z:0.000}\n" +
                        $"Yaw: {snapshot.YawDegrees:0.0}°   Pitch: {snapshot.PitchDegrees:0.0}°\n" +
                        $"Observer revision: {snapshot.Revision}";
        };

        var panel = new StackPanel
        {
            Background = new SolidColorBrush(Color.FromRgb(18, 25, 36)),
            Margin = new Thickness(32),
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = true
        };
        panel.Children.Add(new TextBlock
        {
            Text = "NATIVE FIRST-PERSON INPUT",
            FontSize = 28,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        });
        panel.Children.Add(new TextBlock
        {
            Text = "WASD / arrow keys: move     Right mouse button + drag: look",
            FontSize = 15,
            Foreground = Brushes.LightSkyBlue,
            Margin = new Thickness(0, 12, 0, 0)
        });
        panel.Children.Add(pose);
        panel.Children.Add(new TextBlock
        {
            Text = "This proof exercises host pose and native input acquisition only. Collision, interaction authorization, and live Renderer/Visualize reevaluation remain separate gates.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Foreground = Brushes.LightGray,
            MaxWidth = 760
        });
        RootHost.Children.Clear();
        RootHost.Children.Add(panel);
        panel.Focus();
        Keyboard.Focus(panel);
    }

    private async Task StartDefaultExperienceAsync()
    {
        var decision = await ExperienceStartupCoordinator.ReconcileAsync(
            cancellationToken => LastManifestStore.TryLoadAsync(cancellationToken),
            cancellationToken => LastManifestStore.TryLoadPublicationAsync(cancellationToken),
            async cancellationToken =>
            {
                using var client = new ExperienceCatalogClient(GetRepositoryEndpoint());
                return await client.ListAsync(cancellationToken);
            },
            async (publication, cancellationToken) =>
            {
                using var client = new ExperienceCatalogClient(GetRepositoryEndpoint());
                return await client.GetManifestAsync(publication, cancellationToken);
            });

        if (decision.ShouldBrowseExperiences)
        {
            await BrowseExperiencesAsync(GetRepositoryEndpoint());
            return;
        }

        if (decision.ShouldLaunchForge)
        {
            await LaunchForgeAsync();
            return;
        }

        await LaunchManifestAsync(
            decision.Manifest!,
            persistLastManifest: decision.PersistLastManifest,
            publishedExperience: decision.Publication);
    }

    private async Task LaunchPublishedExperienceAsync(AnyAppLaunchRequest request)
    {
        try
        {
            using var client = new ExperienceCatalogClient(GetRepositoryEndpoint());
            var manifest = await client.GetManifestAsync(
                new PublishedExperience(
                    request.ExperienceId,
                    request.Version,
                    request.ContentHash));

            if (manifest.ExperienceId != request.ExperienceId ||
                !string.Equals(manifest.Version, request.Version, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The published Experience manifest identity does not match the requested deep link.");
            }

            await LaunchManifestAsync(
                manifest,
                persistLastManifest: manifest.ExperienceId != ForgeMicroBundle.ExperienceId,
                publishedExperience: new PublishedExperience(request.ExperienceId, request.Version, request.ContentHash));
        }
        catch (Exception ex)
        {
            ShowMessage(
                "The requested Experience could not be opened.",
                ex.Message);
        }
    }

    private async Task BrowseExperiencesAsync(Uri endpoint)
    {
        ShowBrowser();

        try
        {
            using var client = new ExperienceCatalogClient(endpoint);
            var experiences = await client.ListAsync();

            if (experiences.Count == 0)
            {
                _experienceDoors.Children.Clear();
                _status.Text =
                    "No published Experiences are currently available. The Workshop Forge remains available as a separate destination.";
                return;
            }

            BuildExperienceDoors(experiences);

            _status.Text =
                $"{experiences.Count} published Experience door(s) are listed. Legacy entries remain not proof-verified.";
        }
        catch (HttpRequestException ex)
        {
            _experienceDoors.Children.Clear();
            _status.Text =
                $"The Experience Repository is unavailable. No fallback Experience was launched. {ex.Message}";
        }
        catch (Exception ex)
        {
            _experienceDoors.Children.Clear();
            _status.Text = $"The Experience Browser could not open: {ex.Message}";
        }
    }

    private void BuildExperienceDoors(IReadOnlyList<PublishedExperience> experiences)
    {
        _experienceDoors.Children.Clear();

        foreach (var experience in experiences)
            _experienceDoors.Children.Add(CreateExperienceDoor(experience));
    }

    private Border CreateExperienceDoor(PublishedExperience experience)
    {
        var accent = new SolidColorBrush(Color.FromRgb(0, 168, 255));
        var border = new Border
        {
            Width = 280,
            Height = 190,
            Margin = new Thickness(12),
            CornerRadius = new CornerRadius(6),
            BorderBrush = new SolidColorBrush(Color.FromRgb(38, 68, 92)),
            BorderThickness = new Thickness(1),
            Background = new LinearGradientBrush(
                Color.FromRgb(5, 14, 25),
                Color.FromRgb(2, 7, 17),
                90),
            Cursor = Cursors.Hand,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(1, 1),
            ToolTip = "Enter through the legacy numeric compatibility path. This publication is not yet proof-verified."
        };

        var content = new StackPanel
        {
            Margin = new Thickness(22),
            VerticalAlignment = VerticalAlignment.Center
        };

        content.Children.Add(new TextBlock
        {
            Text = "EXPERIENCE",
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Foreground = accent,
            Margin = new Thickness(0, 0, 0, 12)
        });

        content.Children.Add(new TextBlock
        {
            Text = $"#{experience.ExperienceId}",
            FontSize = 30,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        });

        content.Children.Add(new TextBlock
        {
            Text = $"Version {experience.Version}",
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(166, 188, 207)),
            Margin = new Thickness(0, 6, 0, 8)
        });

        // The current first-run catalogue is still the legacy numeric-ID compatibility
        // path. A mutable publication pointer is not composition or execution evidence.
        content.Children.Add(new TextBlock
        {
            Text = "PUBLISHED  •  NOT PROOF-VERIFIED",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(224, 171, 92)),
            Margin = new Thickness(0, 0, 0, 10),
            ToolTip = "Legacy numeric catalogue entry. Publication alone does not verify the canonical manifest, immutable portable closure, FSM_COS composition, or native execution."
        });

        content.Children.Add(new TextBlock
        {
            Text = "ENTER  →",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        });

        var deepDive = new Button
        {
            Content = "DEEP DIVE  ↗",
            Margin = new Thickness(0, 14, 0, 0),
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Color.FromRgb(2, 12, 22)),
            Foreground = accent,
            BorderBrush = new SolidColorBrush(Color.FromRgb(38, 68, 92)),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = "Open this Experience's browser-only Workshop Deep Dive"
        };
        deepDive.Click += (_, _) =>
        {
            if (!DeepDiveBrowserLauncher.TryOpen(experience.ExperienceId, out var error))
                _status.Text = error ?? "The Workshop Deep Dive could not be opened.";
        };
        content.Children.Add(deepDive);

        border.Child = content;
        border.MouseEnter += (_, _) => AnimateDoor(border, 1.035, true);
        border.MouseLeave += (_, _) => AnimateDoor(border, 1, false);
        border.MouseLeftButtonUp += (_, args) =>
        {
            // The Deep Dive button is nested inside the clickable door. Do not let its
            // pointer-up event also activate the parent Experience selection.
            if (IsInsideButton(args.OriginalSource as DependencyObject))
                return;
            _ = EnterExperienceAsync(experience);
        };

        return border;
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        for (var current = source; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is Button)
                return true;
        }

        return false;
    }

    private static void AnimateDoor(Border door, double scale, bool active)
    {
        if (door.RenderTransform is not ScaleTransform transform)
            return;

        var animation = new DoubleAnimation
        {
            To = scale,
            Duration = TimeSpan.FromMilliseconds(140),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);

        door.BorderThickness = new Thickness(active ? 2 : 1);
        door.BorderBrush = active
            ? new SolidColorBrush(Color.FromRgb(0, 168, 255))
            : new SolidColorBrush(Color.FromRgb(38, 68, 92));
    }

    private async Task EnterExperienceAsync(PublishedExperience selected)
    {
        try
        {
            _status.Text =
                $"Opening published Experience {selected.ExperienceId} {selected.Version} via the legacy numeric compatibility path (not proof-verified)...";
            SetDoorsEnabled(false);

            using var client = new ExperienceCatalogClient(GetRepositoryEndpoint());
            var manifest = await client.GetManifestAsync(selected);
            await LaunchManifestAsync(manifest, persistLastManifest: true, publishedExperience: selected);
        }
        catch (Exception ex)
        {
            HostExceptionDiagnostics.Record(
                $"Experience selection {selected.ExperienceId} {selected.Version}",
                ex);
            SetDoorsEnabled(true);
            _status.Text = $"The Experience could not be entered. Diagnostics saved locally. {ex.Message}";
        }
    }

    private void SetDoorsEnabled(bool enabled)
    {
        foreach (var child in _experienceDoors.Children)
        {
            if (child is UIElement element)
                element.IsHitTestVisible = enabled;
        }
    }

    private async Task LaunchManifestFileAsync(string path)
    {
        try
        {
            await LaunchManifestAsync(
                ExperienceManifest.LoadFile(path),
                persistLastManifest: true);
        }
        catch (Exception ex)
        {
            ShowMessage("Experience manifest could not be loaded.", ex.Message);
        }
    }

    private async Task LaunchManifestAsync(
        ExperienceManifest manifest,
        bool persistLastManifest,
        PublishedExperience? publishedExperience = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        // Reject structurally invalid host intents before starting or configuring host services.
        WorkshopSemanticExchange.ValidateManifestIntent(manifest);

        _webBridge.ConfigureEndpoint(GetWebBridgeEndpoint());
        _webBridge.Start();
        _webBridge.SetState("composing", false);

        // Start the destination composition immediately. Compose a small startup
        // manifest in parallel so its Moniker can be presented while the destination
        // loads; the hand-off waits for both the authored presentation window and the
        // destination runtime to be ready.
        var endpoint = GetRepositoryEndpoint();
        var compositionTask = Task.Run(() => AnyAppRuntime.ComposeAsync(manifest, endpoint));

        ExperienceManifest? fallbackMoniker = null;
        if (manifest.GetStartupMonikerBundleIds().Count == 0)
        {
            try
            {
                fallbackMoniker = ExperienceManifest.LoadEmbeddedResource(
                    "TheSingularityWorkshop.AnyApp.BundledExperiences.Moniker.manifest.json");
            }
            catch (FileNotFoundException)
            {
                // A destination can still run if the optional fallback Moniker is absent.
            }
        }

        var startupManifest = manifest.CreateStartupMonikerManifest(fallbackMoniker);
        if (startupManifest is not null)
        {
            var startupTask = Task.Run(() => AnyAppRuntime.ComposeAsync(startupManifest, endpoint));
            var startupRuntime = await startupTask;
            await PresentStartupMonikersAsync(startupManifest, startupRuntime);
        }

        var runtime = await compositionTask;
        await RenderRuntimeAsync(manifest, runtime);

        if (persistLastManifest &&
            manifest.ExperienceId != ForgeMicroBundle.ExperienceId)
        {
            var matchingPublication = publishedExperience is not null &&
                publishedExperience.ExperienceId == manifest.ExperienceId &&
                string.Equals(publishedExperience.Version, manifest.Version, StringComparison.Ordinal)
                    ? publishedExperience
                    : null;
            await LastManifestStore.SaveAsync(manifest, matchingPublication);
        }
    }

    private async Task PresentStartupMonikersAsync(
        ExperienceManifest manifest,
        RuntimeAssembly runtime)
    {
        _currentMonikerRoot = null;
        _currentMonikerMotion = runtime.TryGetBundle<MonikerWaveMotionMicroBundle>(
            MonikerWaveMotionMicroBundle.BundleId,
            out var motion)
            ? motion
            : null;

        _monikerMotionEnabled = false;
        if (runtime.TryGetBundle<RendererMicroBundle>(
                RendererMicroBundle.BundleId,
                out var renderer) &&
            renderer is { IsLoaded: true })
        {
            using var rendererMachine = new RendererComputationMachine(
                new RendererComputationContext(
                    $"Experience-{manifest.ExperienceId}-Moniker",
                    RepresentationTarget.Interactive));
            var representation = rendererMachine.Advance();
            _monikerMotionEnabled = representation is
                RepresentationTarget.Near or RepresentationTarget.Interactive;
        }

        foreach (var bundleId in manifest.GetStartupMonikerBundleIds())
        {
            if (!runtime.TryGetBundle<IMicroBundle>(bundleId, out var bundle) ||
                bundle is null ||
                !MicroBundleGuiSurface.TryGetRoot(bundle, out var root) ||
                root is null)
            {
                continue;
            }

            _currentMonikerRoot = bundleId == MonikerExperience.MonikerBundleId
                ? root
                : _currentMonikerRoot;

            RootHost.Children.Clear();
            var presentation = bundleId == MonikerExperience.MonikerBundleId
                ? MonikerExperience.ExecutePresentation(
                    root,
                    _currentMonikerMotion,
                    _monikerMotionEnabled)
                : root;
            RootHost.Children.Add(WpfGuiRenderer.Render(presentation));
            _webBridge.SetState("moniker", false);

            // Match WebPage's host-owned startup presentation window per Moniker.
            // The destination composition has already been running in parallel.
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }

    private async Task RenderRuntimeAsync(
        ExperienceManifest manifest,
        RuntimeAssembly runtime)
    {
        if (manifest.Bundles.Count == 0)
        {
            ShowMessage(
                "The selected Experience contains no MicroBundle requests.",
                $"Experience {manifest.ExperienceId} {manifest.Version} produced an empty runtime manifest.");
            return;
        }

        var startupMonikerIds = manifest.GetStartupMonikerBundleIds().ToHashSet();
        var selectedBundleId = manifest.Bundles
            .Select(bundle => bundle.BundleId)
            .FirstOrDefault(bundleId =>
                !startupMonikerIds.Contains(bundleId) &&
                HasGuiSurface(runtime, bundleId));

        if (selectedBundleId != 0 &&
            runtime.TryGetBundle<IMicroBundle>(
                selectedBundleId,
                out var selectedBundle) &&
            selectedBundle is not null &&
            MicroBundleGuiSurface.TryGetRoot(selectedBundle, out var selectedRoot) &&
            selectedRoot is not null)
        {
            RootHost.Children.Clear();
            var rendered = WpfGuiRenderer.Render(selectedRoot);
            RootHost.Children.Add(rendered);

            if (selectedBundleId == ForgeMicroBundle.BundleId)
                WireForgeNavigation(rendered);

            return;
        }

        if (selectedBundleId == 0)
        {
            await PresentWorkshopGatewayAsync(waitForMoniker: false);
            return;
        }

        ShowMessage(
            "The selected Experience could not be manifested.",
            $"MicroBundle {selectedBundleId} did not expose a semantic GUI surface for the native host.");
    }

    private static bool HasGuiSurface(RuntimeAssembly runtime, ulong bundleId) =>
        runtime.TryGetBundle<IMicroBundle>(bundleId, out var bundle) &&
        bundle is not null &&
        MicroBundleGuiSurface.TryGetRoot(bundle, out var root) &&
        root is not null;

    private void HandleBridgeCommand(string command)
    {
        switch (command.ToLowerInvariant())
        {
            case "return-hub":
                Dispatcher.Invoke(ShowDesktopMoniker);
                break;
            case "split-moniker":
                Dispatcher.Invoke(ShowSplitMoniker);
                break;
            case "whole-moniker":
                Dispatcher.Invoke(ShowDesktopMoniker);
                break;
            case "flip-moniker":
                Dispatcher.Invoke(ShowSplitMoniker);
                break;
        }
    }

    private void ShowSplitMoniker()
    {
        _livingDemo?.Dispose();
        _livingDemo = null;
        RootHost.Children.Clear();

        var shell = new Grid
        {
            Background = new LinearGradientBrush(
                Color.FromRgb(2, 7, 17),
                Color.FromRgb(7, 2, 17),
                90)
        };

        shell.Children.Add(CreateSplitMoniker(_webBridge.DesktopHalf));
        RootHost.Children.Add(shell);
        _webBridge.SetState("moniker-split", true);
    }

    private static FrameworkElement CreateSplitMoniker(string half)
    {
        const double halfWidth = 700;

        var window = new Grid
        {
            Width = halfWidth,
            Height = 300,
            ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var full = new StackPanel
        {
            Width = halfWidth * 2,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransform = new TranslateTransform(
                string.Equals(half, "right", StringComparison.OrdinalIgnoreCase) ? -halfWidth : 0,
                0)
        };

        full.Children.Add(CreateMonikerLine("THE", 62, Color.FromRgb(0, 168, 255)));
        full.Children.Add(CreateMonikerLine("SINGULARITY", 74, Color.FromRgb(255, 44, 255)));
        full.Children.Add(CreateMonikerLine("WORKSHOP", 74, Color.FromRgb(255, 122, 0)));

        window.Children.Add(full);
        return window;
    }

    private static TextBlock CreateMonikerLine(string text, double size, Color color)
        => new()
        {
            Text = text,
            Width = 1400,
            TextAlignment = TextAlignment.Center,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            FontSize = size,
            FontWeight = FontWeights.Black,
            Foreground = new SolidColorBrush(color),
            LineHeight = size * .86,
            Margin = new Thickness(0, -4, 0, -4)
        };

    private void ShowDesktopMoniker()
    {
        _livingDemo?.Dispose();
        _livingDemo = null;
        RootHost.Children.Clear();

        if (_currentMonikerRoot is null)
        {
            _ = LaunchMonikerAsync();
            return;
        }

        RootHost.Children.Add(
            WpfGuiRenderer.Render(
                MonikerExperience.ExecutePresentation(_currentMonikerRoot, _currentMonikerMotion, _monikerMotionEnabled)));

        _webBridge.SetState("moniker", false);
    }

    private async Task PresentWorkshopGatewayAsync(bool waitForMoniker = true)
    {
        if (waitForMoniker)
            await Task.Delay(TimeSpan.FromSeconds(3));

        await Dispatcher.InvokeAsync(() =>
        {
            RootHost.Children.Clear();

            var shell = new Grid
            {
                Background = new LinearGradientBrush(
                    Color.FromRgb(2, 7, 17),
                    Color.FromRgb(7, 2, 17),
                    90)
            };

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (_currentMonikerRoot is not null)
            {
                stack.Children.Add(
                    WpfGuiRenderer.Render(
                        MonikerExperience.ExecutePresentation(_currentMonikerRoot, _currentMonikerMotion, _monikerMotionEnabled)));
            }

            var enter = new Button
            {
                Content = "ENTER THE WORKSHOP",
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(34, 16, 34, 16),
                Margin = new Thickness(0, 28, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(4, 18, 30)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0, 234, 255)),
                BorderThickness = new Thickness(1),
                FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };

            enter.Click += (_, _) =>
            {
                _livingDemo?.Dispose();
                _livingDemo = AnyAppLivingDemo.Create();
                RootHost.Children.Clear();
                RootHost.Children.Add(_livingDemo);
                _webBridge.SetState("living", true);
            };

            stack.Children.Add(enter);
            shell.Children.Add(stack);
            RootHost.Children.Add(shell);
            _webBridge.SetState("hub", true);
        });
    }

    private void WireForgeNavigation(FrameworkElement root)
    {
        if (FindNamedElement(root, "forgeexplore") is Button explore)
        {
            explore.Click += async (_, _) =>
                await BrowseExperiencesAsync(GetRepositoryEndpoint());
        }
    }

    private static FrameworkElement? FindNamedElement(
        DependencyObject root,
        string name)
    {
        if (root is FrameworkElement element &&
            string.Equals(element.Name, name, StringComparison.Ordinal))
            return element;

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            var match = FindNamedElement(child, name);
            if (match is not null)
                return match;
        }

        return null;
    }

    private async Task LaunchMonikerAsync()
    {
        try
        {
            await LaunchManifestAsync(
                ExperienceManifest.LoadEmbeddedResource(
                    "TheSingularityWorkshop.AnyApp.BundledExperiences.Moniker.manifest.json"),
                persistLastManifest: false);
        }
        catch (Exception ex)
        {
            ShowMessage(
                "The Workshop Moniker could not be opened.",
                ex.Message);
        }
    }

    private async Task LaunchForgeAsync()
    {
        try
        {
            await LaunchManifestAsync(
                ExperienceManifest.LoadEmbeddedResource(
                    "TheSingularityWorkshop.AnyApp.BundledExperiences.Forge.manifest.json"),
                persistLastManifest: false);
        }
        catch (Exception ex)
        {
            ShowMessage(
                "The Forge could not be opened.",
                ex.Message);
        }
    }

    private void ShowBrowser()
    {
        RootHost.Children.Clear();
        RootHost.Background = new LinearGradientBrush(
            Color.FromRgb(1, 4, 10),
            Color.FromRgb(3, 12, 24),
            90);

        var shell = new Grid
        {
            Margin = new Thickness(42, 34, 42, 28)
        };

        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var hero = new Grid
        {
            Margin = new Thickness(0, 0, 0, 8)
        };

        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var avatar = CreateWorkshopAvatar();
        Grid.SetColumn(avatar, 0);
        hero.Children.Add(avatar);

        var heading = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(18, 0, 0, 0)
        };

        heading.Children.Add(new TextBlock
        {
            Text = "THE SINGULARITY WORKSHOP",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0, 168, 255)),
        });

        heading.Children.Add(new TextBlock
        {
            Text = "Choose a door.",
            FontSize = 38,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 8, 0, 4)
        });

        heading.Children.Add(new TextBlock
        {
            Text = "You are here. Experiences are places you enter, not applications you launch.",
            FontSize = 15,
            Foreground = new SolidColorBrush(Color.FromRgb(166, 188, 207))
        });

        Grid.SetColumn(heading, 1);
        hero.Children.Add(heading);

        Grid.SetRow(hero, 0);
        shell.Children.Add(hero);

        _experienceDoors.HorizontalAlignment = HorizontalAlignment.Left;
        _experienceDoors.VerticalAlignment = VerticalAlignment.Center;
        _experienceDoors.Margin = new Thickness(-12, 18, -12, 18);
        Grid.SetRow(_experienceDoors, 1);
        shell.Children.Add(_experienceDoors);

        _status.Text = "Opening the Experience repository...";
        _status.FontSize = 12;
        _status.Foreground = new SolidColorBrush(Color.FromRgb(128, 151, 171));
        Grid.SetRow(_status, 2);
        shell.Children.Add(_status);

        RootHost.Children.Add(shell);
    }

    private static Grid CreateWorkshopAvatar()
    {
        const string source =
            "https://raw.githubusercontent.com/TrentBest/WebPage/master/" +
            "TheSingularityWorkshop/wwwroot/Images/TheSingularityWorkshopLogo.png";

        var avatar = new Grid
        {
            Width = 132,
            Height = 132,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        var image = new BitmapImage(new Uri(source, UriKind.Absolute));
        var portal = new Ellipse
        {
            Width = 112,
            Height = 112,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Stroke = new SolidColorBrush(Color.FromRgb(0, 234, 255)),
            StrokeThickness = 2,
            Fill = new ImageBrush(image)
            {
                Stretch = Stretch.UniformToFill
            },
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 0,
                Opacity = 0.7,
                Color = Color.FromRgb(0, 234, 255)
            },
            ToolTip = "Your Workshop avatar"
        };

        var you = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = new SolidColorBrush(Color.FromRgb(2, 7, 17)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0, 168, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(7, 3, 7, 3),
            Child = new TextBlock
            {
                Text = "YOU",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 234, 255))
            }
        };

        avatar.Children.Add(portal);
        avatar.Children.Add(you);
        return avatar;
    }

    private void ShowMessage(string title, string detail)
    {
        RootHost.Children.Clear();
        RootHost.Children.Add(
            WpfGuiRenderer.Render(
                GuiBuilders.Warning("experience-launch", $"{title} {detail}")
                    .Property("margin", "32")
                    .Build()));
    }

    private static string? GetLaunchRequestArgument() =>
        Environment.GetCommandLineArgs().FirstOrDefault(value =>
            value.StartsWith("anyapp:", StringComparison.OrdinalIgnoreCase));

    private static string? GetLaunchFile()
    {
        const string prefix = "--experience-file=";
        var argument = Environment.GetCommandLineArgs().FirstOrDefault(
            value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        return argument is null
            ? null
            : System.IO.Path.GetFullPath(argument[prefix.Length..]);
    }

    private static Uri GetRepositoryEndpoint()
    {
        const string prefix = "--repository-endpoint=";
        var argument = Environment.GetCommandLineArgs().FirstOrDefault(
            value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        return argument is not null &&
               Uri.TryCreate(argument[prefix.Length..], UriKind.Absolute, out var endpoint)
            ? endpoint
            : DefaultRepositoryEndpoint;
    }

    private static Uri GetWebBridgeEndpoint()
    {
        const string prefix = "--web-bridge-endpoint=";
        var argument = Environment.GetCommandLineArgs().FirstOrDefault(
            value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (argument is not null &&
            Uri.TryCreate(argument[prefix.Length..], UriKind.Absolute, out var endpoint) &&
            endpoint.Scheme == Uri.UriSchemeHttp &&
            IPAddress.TryParse(endpoint.Host, out var address) &&
            IPAddress.IsLoopback(address))
            return endpoint;

        return new Uri("http://127.0.0.1:48156/");
    }
}
