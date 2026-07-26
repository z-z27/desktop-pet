using DesktopPet.Application.Behaviors;
using DesktopPet.Application.Chat;
using DesktopPet.Application.Windowing;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using DesktopPet.Infrastructure.Runtime;
using DesktopPet.Presentation.Chat;
using DesktopPet.Presentation.Diagnostics;
using DesktopPet.Presentation.Visuals;
using DesktopPet.Presentation.Windowing;
using Godot;

namespace DesktopPet.Presentation;

public partial class Bootstrap : Node
{
    private RuntimeHost? _runtimeHost;
    private BehaviorService? _behaviorService;
    private ChatInterfaceController? _chatInterfaceController;
    private ProviderSettingsController? _providerSettingsController;
    private DesktopWindowShell? _desktopWindowShell;
    private PetVisualController? _petVisualController;
    private M2RuntimeDiagnosticController? _m2RuntimeDiagnosticController;

    public override void _Ready()
    {
        var projectDirectory = ResolveConfigurationDirectory();
        var commandLineArguments = OS.GetCmdlineUserArgs();
        _runtimeHost = RuntimeBootstrap.Create(
            projectDirectory,
            ResolveProviderSettingsOverride(commandLineArguments));
        var placementStore = _runtimeHost.Services.GetService(
                typeof(IWindowPlacementStore)) as IWindowPlacementStore
            ?? throw new InvalidOperationException(
                "The window placement store is not registered.");
        var windowVisibilityController = _runtimeHost.Services.GetService(
                typeof(IWindowVisibilityController)) as IWindowVisibilityController
            ?? throw new InvalidOperationException(
                "The window visibility controller is not registered.");

        _behaviorService = new BehaviorService(
            new PetRuntimeState(DateTimeOffset.UtcNow),
            new LocalBehaviorScheduler(
                ResolveBehaviorSchedulerSettings(commandLineArguments),
                new SystemBehaviorRandom()),
            BehaviorServiceSettings.Default);
        _behaviorService.BehaviorStarted += OnBehaviorStarted;
        _behaviorService.BehaviorCompleted += OnBehaviorCompleted;

        var chatService = _runtimeHost.Services.GetService(
                typeof(ChatService)) as ChatService
            ?? throw new InvalidOperationException(
                "The M4 chat service is not registered.");
        var providerSettingsService = _runtimeHost.Services.GetService(
                typeof(ProviderSettingsService)) as ProviderSettingsService
            ?? throw new InvalidOperationException(
                "The M5 provider settings service is not registered.");
        var modelRouter = _runtimeHost.Services.GetService(
                typeof(IModelProvider)) as IModelProvider
            ?? throw new InvalidOperationException(
                "The M5 model router is not registered.");
        var credentialStore = _runtimeHost.Services.GetService(
                typeof(IProviderCredentialStore)) as IProviderCredentialStore
            ?? throw new InvalidOperationException(
                "The M5 credential store is not registered.");

        _providerSettingsController =
            GetNode<ProviderSettingsController>("ProviderSettings");
        _providerSettingsController.Initialize(
            providerSettingsService,
            modelRouter,
            credentialStore,
            () => chatService.IsGenerating,
            () => _chatInterfaceController?.RefreshProviderStatus(),
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));

        _chatInterfaceController =
            GetNode<ChatInterfaceController>("ChatInterface");
        _chatInterfaceController.Initialize(
            chatService,
            TryBeginChatGeneration,
            HandleChatGenerationCompleted,
            HandleChatGenerationCancelled,
            HandleChatGenerationFailed,
            () => _providerSettingsController?.OpenSettings(),
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));

        _desktopWindowShell = new DesktopWindowShell(
            GetWindow(),
            GetTree(),
            GetNode<PopupMenu>("TrayMenu"),
            GetNode<StatusIndicator>("TrayIndicator"),
            placementStore,
            windowVisibilityController,
            position =>
                _petVisualController?.IsInteractivePoint(position) ?? true,
            position =>
            {
                _petVisualController?.HandleClick(position);
                _behaviorService?.RecordClick(DateTimeOffset.UtcNow);
            },
            () => _chatInterfaceController?.OpenChat(),
            () => _providerSettingsController?.OpenSettings(),
            HandleDragReleased,
            HandleLocomotionPhaseChanged,
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));
        _desktopWindowShell.Initialize();

        _petVisualController = new PetVisualController(
            this,
            GetNode<Sprite2D>("PlaceholderPet"),
            _runtimeHost.Settings.Live2D,
            projectDirectory,
            message => _runtimeHost.Logger.Information("{Message}", message),
            message => _runtimeHost.Logger.Warning("{Message}", message));
        _petVisualController.Initialize();
        ConfigureVisualForWindowShell();

        if (OS.IsDebugBuild())
        {
            _m2RuntimeDiagnosticController =
                M2RuntimeDiagnosticController.TryCreate(
                    OS.GetCmdlineUserArgs(),
                    () => _petVisualController?.Unload(),
                    ReloadVisualForDiagnostics,
                    () => _desktopWindowShell?.TryHideMainWindow() == true,
                    () => _desktopWindowShell?.TryShowMainWindow() == true,
                    () => _desktopWindowShell?.MainWindowVisible == true,
                    () => _petVisualController?.Mode == PetVisualMode.Live2D,
                    value => _petVisualController?.SetDiagnosticMouthOpen(value),
                    () => _petVisualController?.ReleaseDiagnosticMouth(),
                    message => GD.Print(message),
                    message => GD.PrintErr(message),
                    exitCode => GetTree().Quit(exitCode));
        }

        GD.Print(
            $"DesktopPet M1 transparent shell loaded. " +
            $"Tray available: {_desktopWindowShell.TrayAvailable}. " +
            $"Visual mode: {_petVisualController.Mode}.");
        GD.Print("DesktopPet M3 local behavior service loaded.");

        if (
            OS.IsDebugBuild() &&
            commandLineArguments.Contains(
                "--m4-chat-smoke",
                StringComparer.Ordinal)
        )
        {
            Callable.From(RunM4ChatSmokeAsync).CallDeferred();
        }
        else if (
            OS.IsDebugBuild() &&
            commandLineArguments.Contains(
                "--m5-provider-smoke",
                StringComparer.Ordinal)
        )
        {
            Callable.From(RunM5ProviderSmokeAsync).CallDeferred();
        }
        else if (
            OS.IsDebugBuild() &&
            commandLineArguments.Contains(
                "--m5-ollama-smoke",
                StringComparer.Ordinal)
        )
        {
            Callable.From(RunM5OllamaSmokeAsync).CallDeferred();
        }
    }

    public override void _Process(double delta)
    {
        _desktopWindowShell?.Process(delta);
        var visible = _desktopWindowShell?.MainWindowVisible ?? true;
        _behaviorService?.SetVisible(visible);
        _chatInterfaceController?.SetPetWindowVisible(visible);
        _petVisualController?.SetPaused(!visible);
        if (visible)
        {
            _behaviorService?.Advance(TimeSpan.FromSeconds(delta));
            var pointer = DisplayServer.MouseGetPosition() - GetWindow().Position;
            _petVisualController?.Process(
                delta,
                new Vector2(pointer.X, pointer.Y));
        }

        _m2RuntimeDiagnosticController?.Process(delta);
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (_desktopWindowShell?.HandleInput(inputEvent) == true)
        {
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _ExitTree()
    {
        _m2RuntimeDiagnosticController = null;
        _chatInterfaceController?.CancelGeneration();
        _chatInterfaceController = null;
        _providerSettingsController = null;
        if (_behaviorService is not null)
        {
            _behaviorService.BehaviorStarted -= OnBehaviorStarted;
            _behaviorService.BehaviorCompleted -= OnBehaviorCompleted;
            _behaviorService = null;
        }

        _petVisualController?.Dispose();
        _petVisualController = null;
        _desktopWindowShell?.Dispose();
        _desktopWindowShell = null;
        _runtimeHost?.Dispose();
        _runtimeHost = null;
    }

    private bool ReloadVisualForDiagnostics()
    {
        if (_petVisualController?.Reload() != true)
        {
            return false;
        }

        ConfigureVisualForWindowShell();
        return true;
    }

    private void ConfigureVisualForWindowShell()
    {
        if (_desktopWindowShell is null || _petVisualController is null)
        {
            return;
        }

        _desktopWindowShell.ConfigureLocomotion(
            _petVisualController.LocomotionSettings);
        if (
            _petVisualController.Mode == PetVisualMode.Live2D &&
            _petVisualController.DisplayBounds is { } live2DDisplayBounds
        )
        {
            _desktopWindowShell.ApplyLive2DMousePassthrough(live2DDisplayBounds);
        }
    }

    private void OnBehaviorStarted(BehaviorIntent intent)
    {
        GD.Print(
            $"DesktopPet M3 behavior started. " +
            $"Behavior: {intent.Behavior}; source: {intent.Source}.");
        _petVisualController?.ApplyBehavior(intent.Behavior);

        if (
            _desktopWindowShell is null ||
            intent.Source == BehaviorSource.DirectInteraction
        )
        {
            return;
        }

        var direction = intent.Behavior switch
        {
            PetBehavior.WalkLeft => HorizontalDirection.Left,
            PetBehavior.WalkRight => HorizontalDirection.Right,
            _ => (HorizontalDirection?)null,
        };
        if (
            direction is not null &&
            !_desktopWindowShell.TryStartWalk(direction.Value)
        )
        {
            _ = _behaviorService?.CompleteExternalBehavior(intent.Behavior);
        }
    }

    private void OnBehaviorCompleted(PetBehavior behavior)
    {
        GD.Print($"DesktopPet M3 behavior completed. Behavior: {behavior}.");
        if (
            behavior is PetBehavior.WalkLeft or PetBehavior.WalkRight &&
            _behaviorService?.State.CurrentBehavior != PetBehavior.Dragged
        )
        {
            _desktopWindowShell?.CancelLocomotion();
        }

        if (_behaviorService?.State.CurrentBehavior == PetBehavior.Idle)
        {
            _petVisualController?.ApplyBehavior(PetBehavior.Idle);
        }
    }

    private void HandleLocomotionPhaseChanged(LocomotionPhase phase)
    {
        if (_behaviorService is null)
        {
            _petVisualController?.ApplyLocomotionPhase(phase);
            return;
        }

        switch (phase)
        {
            case LocomotionPhase.Idle:
                if (
                    _behaviorService.State.CurrentBehavior is
                        PetBehavior.WalkLeft or
                        PetBehavior.WalkRight or
                        PetBehavior.Fall or
                        PetBehavior.Land
                )
                {
                    _behaviorService.CompleteExternalBehavior(
                        _behaviorService.State.CurrentBehavior);
                }

                break;
            case LocomotionPhase.Dragging:
                _chatInterfaceController?.CancelGeneration();
                _behaviorService.TryBeginDragging();
                break;
            case LocomotionPhase.WalkingLeft:
                StartDirectLocomotionBehavior(PetBehavior.WalkLeft);
                break;
            case LocomotionPhase.WalkingRight:
                StartDirectLocomotionBehavior(PetBehavior.WalkRight);
                break;
            case LocomotionPhase.Falling:
                StartDirectLocomotionBehavior(PetBehavior.Fall);
                break;
            case LocomotionPhase.Landing:
                _behaviorService.CompleteExternalBehavior(PetBehavior.Fall);
                StartDirectLocomotionBehavior(PetBehavior.Land);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(phase));
        }
    }

    private void HandleDragReleased(DragReleaseAction action)
    {
        _behaviorService?.EndDragging(
            DateTimeOffset.UtcNow,
            recordInteraction: action != DragReleaseAction.Click);
    }

    private void StartDirectLocomotionBehavior(PetBehavior behavior)
    {
        if (
            _behaviorService is null ||
            _behaviorService.State.CurrentBehavior == behavior
        )
        {
            return;
        }

        _behaviorService.TryStart(
            ScheduledBehavior.External(
                behavior,
                BehaviorSource.DirectInteraction));
    }

    private bool TryBeginChatGeneration()
    {
        return _behaviorService?.TryBeginChatting() == true;
    }

    private void HandleChatGenerationCompleted(ChatTurnResult result)
    {
        if (
            _behaviorService?.EndChatting(
                DateTimeOffset.UtcNow,
                conversationCompleted: true) != true
        )
        {
            return;
        }

        _ = _behaviorService.TryApplyConversationFeedback(
            result.Response.Emotion,
            result.Response.Behavior);
    }

    private void HandleChatGenerationCancelled()
    {
        _behaviorService?.EndChatting(
            DateTimeOffset.UtcNow,
            conversationCompleted: false);
    }

    private void HandleChatGenerationFailed()
    {
        _behaviorService?.EndChatting(
            DateTimeOffset.UtcNow,
            conversationCompleted: false);
    }

    private async void RunM4ChatSmokeAsync()
    {
        GD.Print("DesktopPet M4 chat smoke diagnostics started.");
        var passed =
            _chatInterfaceController is not null &&
            await _chatInterfaceController.RunSmokeDiagnosticsAsync();
        GD.Print(
            passed
                ? "DesktopPet M4 chat smoke diagnostics passed."
                : "DesktopPet M4 chat smoke diagnostics failed.");
        GetTree().Quit(passed ? 0 : 1);
    }

    private async void RunM5ProviderSmokeAsync()
    {
        GD.Print("DesktopPet M5 provider smoke diagnostics started.");
        var passed = false;
        try
        {
            var provider = _runtimeHost?.Services.GetService(
                typeof(IModelProvider)) as IModelProvider;
            if (
                provider is null ||
                provider.ProviderId != ProviderIds.Mock ||
                provider.SelectedModelId == "none"
            )
            {
                GD.PrintErr(
                    "DesktopPet M5 provider smoke router selection failed.");
                GetTree().Quit(1);
                return;
            }

            var health = await provider.CheckHealthAsync(
                CancellationToken.None);
            var models = await provider.ListModelsAsync(
                CancellationToken.None);
            var response = await provider.GenerateAsync(
                new ModelRequest("M5 offline diagnostic request.", []),
                CancellationToken.None);
            var parsed = new PetResponseParser().Parse(response.Content);
            passed =
                health.IsAvailable &&
                health.StatusCode == "offline_ready" &&
                models.Count == 1 &&
                !parsed.UsedFallback &&
                _providerSettingsController is not null;
            if (passed)
            {
                GD.Print(
                    "DesktopPet M5 provider smoke default Mock routing passed.");
                GD.Print(
                    "DesktopPet M5 provider smoke settings interface passed.");
            }
        }
        catch (Exception exception)
        {
            GD.PrintErr(
                $"DesktopPet M5 provider smoke failed safely. " +
                $"Code: {exception.GetType().Name}.");
        }

        GD.Print(
            passed
                ? "DesktopPet M5 provider smoke diagnostics passed."
                : "DesktopPet M5 provider smoke diagnostics failed.");
        GetTree().Quit(passed ? 0 : 1);
    }

    private async void RunM5OllamaSmokeAsync()
    {
        GD.Print("DesktopPet M5 Ollama smoke diagnostics started.");
        var passed = false;
        try
        {
            var provider = _runtimeHost?.Services.GetService(
                typeof(IModelProvider)) as IModelProvider;
            if (
                provider is null ||
                provider.ProviderId != ProviderIds.Ollama ||
                provider.SelectedModelId == "none"
            )
            {
                GD.PrintErr(
                    "DesktopPet M5 Ollama smoke configuration failed.");
                GetTree().Quit(1);
                return;
            }

            var health = await provider.CheckHealthAsync(
                CancellationToken.None);
            var models = await provider.ListModelsAsync(
                CancellationToken.None);
            var selectedModel = provider.SelectedModelId;
            if (
                !health.IsAvailable ||
                !models.Any(
                    model => string.Equals(
                        model.Id,
                        selectedModel,
                        StringComparison.Ordinal))
            )
            {
                GD.PrintErr(
                    "DesktopPet M5 Ollama smoke model discovery failed.");
                GetTree().Quit(1);
                return;
            }

            GD.Print(
                "DesktopPet M5 Ollama smoke model discovery passed.");
            var response = await provider.GenerateAsync(
                new ModelRequest(
                    "请用一句简短中文确认本地模型连接正常。",
                    []),
                CancellationToken.None);
            var parsed = new PetResponseParser().Parse(response.Content);
            passed =
                !parsed.UsedFallback &&
                !string.IsNullOrWhiteSpace(parsed.Response.Reply);
            if (passed)
            {
                GD.Print(
                    "DesktopPet M5 Ollama smoke structured response passed.");
            }
        }
        catch (ModelProviderException exception)
        {
            GD.PrintErr(
                $"DesktopPet M5 Ollama smoke failed safely. " +
                $"Status: {exception.StatusCode}.");
        }
        catch (Exception exception)
        {
            GD.PrintErr(
                $"DesktopPet M5 Ollama smoke failed safely. " +
                $"Code: {exception.GetType().Name}.");
        }

        GD.Print(
            passed
                ? "DesktopPet M5 Ollama smoke diagnostics passed."
                : "DesktopPet M5 Ollama smoke diagnostics failed.");
        GetTree().Quit(passed ? 0 : 1);
    }

    private static string ResolveConfigurationDirectory()
    {
        var projectDirectory = ProjectSettings.GlobalizePath("res://");
        if (
            !string.IsNullOrWhiteSpace(projectDirectory) &&
            Directory.Exists(projectDirectory)
        )
        {
            return projectDirectory;
        }

        var executableDirectory = Path.GetDirectoryName(OS.GetExecutablePath());
        if (
            !string.IsNullOrWhiteSpace(executableDirectory) &&
            Directory.Exists(executableDirectory)
        )
        {
            return executableDirectory;
        }

        throw new DirectoryNotFoundException(
            "DesktopPet could not resolve a configuration base directory.");
    }

    private static ProviderSettings? ResolveProviderSettingsOverride(
        IReadOnlyList<string> commandLineArguments)
    {
        if (
            commandLineArguments.Contains(
                "--m4-chat-smoke",
                StringComparer.Ordinal) ||
            commandLineArguments.Contains(
                "--m5-provider-smoke",
                StringComparer.Ordinal)
        )
        {
            return ProviderSettings.CreateDefault();
        }

        const string ollamaSmokePrefix = "--m5-ollama-model=";
        var modelArgument = commandLineArguments.FirstOrDefault(
            argument => argument.StartsWith(
                ollamaSmokePrefix,
                StringComparison.Ordinal));
        var ollamaSmokeRequested = commandLineArguments.Contains(
            "--m5-ollama-smoke",
            StringComparer.Ordinal);
        if (modelArgument is null && !ollamaSmokeRequested)
        {
            return null;
        }

        var modelId = modelArgument is null
            ? string.Empty
            : modelArgument[ollamaSmokePrefix.Length..].Trim();

        var defaults = ProviderSettings.CreateDefault();
        return defaults with
        {
            ActiveProviderId = ProviderIds.Ollama,
            RequestTimeoutSeconds = 180,
            Ollama = defaults.Ollama with
            {
                ModelId = modelId,
            },
        };
    }

    private static LocalBehaviorSchedulerSettings ResolveBehaviorSchedulerSettings(
        string[] commandLineArguments)
    {
        if (
            OS.IsDebugBuild() &&
            commandLineArguments.Contains(
                "--m3-fast-behavior",
                StringComparer.Ordinal)
        )
        {
            GD.Print("DesktopPet M3 fast behavior diagnostics enabled.");
            return LocalBehaviorSchedulerSettings.Default with
            {
                EvaluationInterval = TimeSpan.FromMilliseconds(250),
                MinimumIdleDelay = TimeSpan.FromSeconds(1),
                MaximumIdleDelay = TimeSpan.FromSeconds(2),
            };
        }

        return LocalBehaviorSchedulerSettings.Default;
    }
}
