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
    private DesktopWindowShell? _desktopWindowShell;
    private PetVisualController? _petVisualController;
    private M2RuntimeDiagnosticController? _m2RuntimeDiagnosticController;

    public override void _Ready()
    {
        var projectDirectory = ResolveConfigurationDirectory();
        var commandLineArguments = OS.GetCmdlineUserArgs();
        _runtimeHost = RuntimeBootstrap.Create(projectDirectory);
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
        _chatInterfaceController =
            GetNode<ChatInterfaceController>("ChatInterface");
        _chatInterfaceController.Initialize(
            chatService,
            TryBeginChatGeneration,
            HandleChatGenerationCompleted,
            HandleChatGenerationCancelled,
            HandleChatGenerationFailed,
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
