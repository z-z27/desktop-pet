using System.Text;
using DesktopPet.Application.Chat;
using Godot;

namespace DesktopPet.Presentation.Chat;

public sealed partial class ChatInterfaceController : Node
{
    private const int BubbleMaximumCharacters = 80;
    private const int BubbleWindowWidth = 340;
    private const int BubbleMinimumHeight = 84;
    private const int BubbleMaximumHeight = 188;
    private const int BubbleTailHeight = 16;
    private const int BubbleVerticalPadding = 42;
    private const int BubbleLineHeight = 24;
    private const double BubbleLineCapacityUnits = 17d;
    private const float MessageBubbleMaximumWidth = 360f;
    private static readonly Vector2I ChatWindowSize = new(560, 680);

    private ChatService? _chatService;
    private Func<bool>? _tryBeginGeneration;
    private Action<ChatTurnResult>? _generationCompleted;
    private Action? _generationCancelled;
    private Action? _generationFailed;
    private Action? _openSettings;
    private Action<string>? _logInformation;
    private Action<string>? _logWarning;

    private Window? _chatWindow;
    private Window? _bubbleWindow;
    private PanelContainer? _bubblePanel;
    private Polygon2D? _bubbleTailBorder;
    private Polygon2D? _bubbleTailFill;
    private ScrollContainer? _transcriptScroll;
    private VBoxContainer? _messageList;
    private LineEdit? _input;
    private Button? _sendButton;
    private Button? _cancelButton;
    private Button? _clearButton;
    private Button? _settingsButton;
    private PanelContainer? _providerStatusPanel;
    private Label? _providerStatusDot;
    private Label? _providerStatus;
    private Label? _bubbleLabel;
    private Godot.Timer? _bubbleTimer;
    private CancellationTokenSource? _generationCancellation;
    private CancellationTokenSource? _lifetimeCancellation;
    private bool _initialized;
    private bool _petWindowVisible = true;

    public void Initialize(
        ChatService chatService,
        Func<bool> tryBeginGeneration,
        Action<ChatTurnResult> generationCompleted,
        Action generationCancelled,
        Action generationFailed,
        Action openSettings,
        Action<string> logInformation,
        Action<string> logWarning)
    {
        if (_initialized)
        {
            throw new InvalidOperationException(
                "The M4 chat interface is already initialized.");
        }

        _chatService = chatService
            ?? throw new ArgumentNullException(nameof(chatService));
        _tryBeginGeneration = tryBeginGeneration
            ?? throw new ArgumentNullException(nameof(tryBeginGeneration));
        _generationCompleted = generationCompleted
            ?? throw new ArgumentNullException(nameof(generationCompleted));
        _generationCancelled = generationCancelled
            ?? throw new ArgumentNullException(nameof(generationCancelled));
        _generationFailed = generationFailed
            ?? throw new ArgumentNullException(nameof(generationFailed));
        _openSettings = openSettings
            ?? throw new ArgumentNullException(nameof(openSettings));
        _logInformation = logInformation
            ?? throw new ArgumentNullException(nameof(logInformation));
        _logWarning = logWarning
            ?? throw new ArgumentNullException(nameof(logWarning));

        _lifetimeCancellation = new CancellationTokenSource();
        CreateBubbleWindow();
        CreateChatWindow();
        _initialized = true;
        _ = RefreshProviderStatusAsync(_lifetimeCancellation.Token);

        if (_chatService.ProviderId == ProviderIds.Mock)
        {
            GD.Print("DesktopPet M4 chat interface loaded. Provider: mock.");
        }

        GD.Print(
            $"DesktopPet M5 chat interface loaded. " +
            $"Provider: {_chatService.ProviderId}.");
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (
            !_initialized ||
            !_petWindowVisible ||
            _bubbleWindow?.Visible != true
        )
        {
            return;
        }

        PositionBubbleWindow();
    }

    public override void _ExitTree()
    {
        CancelGeneration();
        _lifetimeCancellation?.Cancel();
        _lifetimeCancellation?.Dispose();
        _lifetimeCancellation = null;
        _generationCancellation?.Dispose();
        _generationCancellation = null;
        _initialized = false;
    }

    public void OpenChat()
    {
        if (!_initialized || _chatWindow is null || _input is null)
        {
            return;
        }

        if (!_chatWindow.Visible)
        {
            CenterChatWindow();
            _chatWindow.Show();
        }

        _chatWindow.GrabFocus();
        _input.GrabFocus();
    }

    public void CancelGeneration()
    {
        _generationCancellation?.Cancel();
    }

    public void RefreshProviderStatus()
    {
        if (
            !_initialized ||
            _lifetimeCancellation?.IsCancellationRequested != false
        )
        {
            return;
        }

        _ = RefreshProviderStatusAsync(
            _lifetimeCancellation.Token);
    }

    public void SetPetWindowVisible(bool visible)
    {
        if (_petWindowVisible == visible)
        {
            return;
        }

        _petWindowVisible = visible;
        if (!visible)
        {
            _bubbleTimer?.Stop();
            _bubbleWindow?.Hide();
        }
    }

    public async Task<bool> RunSmokeDiagnosticsAsync()
    {
        if (
            !_initialized ||
            _chatService is null ||
            _input is null
        )
        {
            return false;
        }

        if (!_chatService.TryClear())
        {
            return false;
        }

        _input.Text = "你好";
        await SendCurrentInputAsync();
        var normalMessages = _chatService.Messages;
        if (
            normalMessages.Count != 2 ||
            normalMessages[^1].Role != ChatMessageRole.Assistant
        )
        {
            return false;
        }

        GD.Print("DesktopPet M4 chat smoke normal response passed.");

        _input.Text = "测试非法响应";
        await SendCurrentInputAsync();
        var fallbackMessages = _chatService.Messages;
        if (
            fallbackMessages.Count != 4 ||
            !fallbackMessages[^1].Content.Contains(
                "纯文本降级回复",
                StringComparison.Ordinal)
        )
        {
            return false;
        }

        GD.Print("DesktopPet M4 chat smoke fallback response passed.");

        _input.Text = "测试长回复";
        await SendCurrentInputAsync();
        var longReplyMessages = _chatService.Messages;
        if (
            longReplyMessages.Count != 6 ||
            longReplyMessages[^1].Role != ChatMessageRole.Assistant ||
            _bubbleWindow?.Size.Y <= BubbleMinimumHeight ||
            _bubbleLabel?.Text.EndsWith('…') != true
        )
        {
            return false;
        }

        GD.Print("DesktopPet M4 chat smoke dynamic bubble passed.");

        _input.Text = "取消测试";
        var cancellationTurn = SendCurrentInputAsync();
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        CancelGeneration();
        await cancellationTurn;
        var cancelledMessages = _chatService.Messages;
        if (
            cancelledMessages.Count != 7 ||
            cancelledMessages[^1].Role != ChatMessageRole.User
        )
        {
            return false;
        }

        GD.Print("DesktopPet M4 chat smoke cancellation passed.");

        _input.Text = "测试错误";
        await SendCurrentInputAsync();
        var failedMessages = _chatService.Messages;
        if (
            failedMessages.Count != 8 ||
            failedMessages[^1].Role != ChatMessageRole.User
        )
        {
            return false;
        }

        GD.Print("DesktopPet M4 chat smoke safe failure passed.");
        return true;
    }

    private void CreateBubbleWindow()
    {
        _bubbleWindow = new Window
        {
            Name = "PetBubbleWindow",
            Visible = false,
            Size = new Vector2I(BubbleWindowWidth, BubbleMinimumHeight),
            MinSize = new Vector2I(BubbleWindowWidth, BubbleMinimumHeight),
            MaxSize = new Vector2I(BubbleWindowWidth, BubbleMaximumHeight),
            Borderless = true,
            Transparent = true,
            TransparentBg = true,
            Unresizable = true,
            AlwaysOnTop = true,
            MousePassthrough = true,
            Unfocusable = true,
            ForceNative = true,
            Transient = false,
        };
        AddChild(_bubbleWindow);

        _bubblePanel = new PanelContainer();
        _bubblePanel.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.FullRect);
        _bubblePanel.OffsetBottom = -BubbleTailHeight;
        _bubblePanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 0.965f, 0.978f, 0.985f),
                new Color(0.93f, 0.63f, 0.72f, 1f),
                18));
        _bubbleWindow.AddChild(_bubblePanel);

        var margin = new MarginContainer();
        AddMargins(margin, 18, 12, 18, 12);
        _bubblePanel.AddChild(margin);

        _bubbleLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _bubbleLabel.AddThemeFontSizeOverride("font_size", 15);
        _bubbleLabel.AddThemeColorOverride(
            "font_color",
            new Color(0.22f, 0.20f, 0.27f));
        margin.AddChild(_bubbleLabel);

        _bubbleTailBorder = new Polygon2D
        {
            Polygon =
            [
                new Vector2(0f, 0f),
                new Vector2(34f, 0f),
                new Vector2(17f, BubbleTailHeight),
            ],
            Color = new Color(0.93f, 0.63f, 0.72f, 1f),
            ZIndex = 2,
        };
        _bubbleWindow.AddChild(_bubbleTailBorder);

        _bubbleTailFill = new Polygon2D
        {
            Polygon =
            [
                new Vector2(2f, 0f),
                new Vector2(32f, 0f),
                new Vector2(17f, BubbleTailHeight - 3f),
            ],
            Color = new Color(1f, 0.965f, 0.978f, 1f),
            ZIndex = 3,
        };
        _bubbleWindow.AddChild(_bubbleTailFill);
        ApplyBubbleTailOrientation(pointsUp: false);

        _bubbleTimer = new Godot.Timer
        {
            OneShot = true,
            WaitTime = 5d,
        };
        _bubbleTimer.Timeout += HideBubble;
        AddChild(_bubbleTimer);
    }

    private void CreateChatWindow()
    {
        _chatWindow = new Window
        {
            Name = "ChatWindow",
            Visible = false,
            Title = "DesktopPet",
            Size = ChatWindowSize,
            MinSize = new Vector2I(500, 560),
            Unresizable = false,
            Borderless = false,
            Transparent = false,
            TransparentBg = false,
            ForceNative = true,
            Transient = false,
        };
        _chatWindow.CloseRequested += OnChatWindowCloseRequested;
        AddChild(_chatWindow);

        var background = new PanelContainer();
        background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        background.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 0.968f, 0.978f, 1f),
                new Color(0.94f, 0.84f, 0.88f, 1f),
                0));
        _chatWindow.AddChild(background);

        var outerMargin = new MarginContainer();
        AddMargins(outerMargin, 22, 18, 22, 18);
        background.AddChild(outerMargin);

        var layout = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        layout.AddThemeConstantOverride("separation", 12);
        outerMargin.AddChild(layout);

        var title = new Label
        {
            Text = "和桌宠聊聊天",
        };
        title.AddThemeFontSizeOverride("font_size", 24);
        title.AddThemeColorOverride(
            "font_color",
            new Color(0.24f, 0.21f, 0.29f));
        layout.AddChild(title);

        var subtitle = new Label
        {
            Text = "想说什么都可以，我会认真听。",
        };
        subtitle.AddThemeFontSizeOverride("font_size", 14);
        subtitle.AddThemeColorOverride(
            "font_color",
            new Color(0.49f, 0.45f, 0.54f));
        layout.AddChild(subtitle);

        var providerStatusRow = new HBoxContainer();
        layout.AddChild(providerStatusRow);

        _providerStatusPanel = new PanelContainer();
        _providerStatusPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(0.91f, 0.97f, 0.95f, 1f),
                new Color(0.71f, 0.87f, 0.81f, 1f),
                12));
        providerStatusRow.AddChild(_providerStatusPanel);

        var statusMargin = new MarginContainer();
        AddMargins(statusMargin, 11, 6, 12, 6);
        _providerStatusPanel.AddChild(statusMargin);

        var statusContent = new HBoxContainer();
        statusContent.AddThemeConstantOverride("separation", 7);
        statusMargin.AddChild(statusContent);

        _providerStatusDot = new Label
        {
            Text = "●",
            VerticalAlignment = VerticalAlignment.Center,
        };
        _providerStatusDot.AddThemeFontSizeOverride("font_size", 11);
        _providerStatusDot.AddThemeColorOverride(
            "font_color",
            new Color(0.33f, 0.65f, 0.52f));
        statusContent.AddChild(_providerStatusDot);

        _providerStatus = new Label
        {
            Text = "正在确认模型状态…",
            VerticalAlignment = VerticalAlignment.Center,
        };
        _providerStatus.AddThemeFontSizeOverride("font_size", 13);
        _providerStatus.AddThemeColorOverride(
            "font_color",
            new Color(0.25f, 0.42f, 0.37f));
        statusContent.AddChild(_providerStatus);

        providerStatusRow.AddChild(
            new Control
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            });

        var conversationPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 390f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        conversationPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 1f, 1f, 0.96f),
                new Color(0.93f, 0.86f, 0.90f, 1f),
                18));
        layout.AddChild(conversationPanel);

        var conversationMargin = new MarginContainer();
        AddMargins(conversationMargin, 12, 14, 12, 14);
        conversationPanel.AddChild(conversationMargin);

        _transcriptScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        conversationMargin.AddChild(_transcriptScroll);

        _messageList = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
        };
        _messageList.AddThemeConstantOverride("separation", 12);
        _transcriptScroll.AddChild(_messageList);
        RenderMessages();

        var composerPanel = new PanelContainer();
        composerPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 1f, 1f, 1f),
                new Color(0.91f, 0.82f, 0.87f, 1f),
                15));
        layout.AddChild(composerPanel);

        var composerMargin = new MarginContainer();
        AddMargins(composerMargin, 10, 9, 10, 9);
        composerPanel.AddChild(composerMargin);

        var inputRow = new HBoxContainer();
        inputRow.AddThemeConstantOverride("separation", 8);
        composerMargin.AddChild(inputRow);

        _input = new LineEdit
        {
            PlaceholderText = "想和我说些什么？",
            MaxLength = ChatService.MaximumInputLength,
            CustomMinimumSize = new Vector2(0f, 42f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        ApplyLineEditStyle(_input);
        _input.TextSubmitted += OnInputSubmitted;
        inputRow.AddChild(_input);

        _sendButton = new Button
        {
            Text = "发送",
            CustomMinimumSize = new Vector2(74f, 42f),
        };
        ApplyButtonStyle(
            _sendButton,
            new Color(0.94f, 0.55f, 0.68f),
            new Color(0.97f, 0.62f, 0.73f),
            Colors.White);
        _sendButton.Pressed += OnSendPressed;
        inputRow.AddChild(_sendButton);

        _cancelButton = new Button
        {
            Text = "取消",
            Disabled = true,
            Visible = false,
            CustomMinimumSize = new Vector2(74f, 42f),
        };
        ApplyButtonStyle(
            _cancelButton,
            new Color(0.82f, 0.84f, 0.91f),
            new Color(0.75f, 0.78f, 0.87f),
            new Color(0.30f, 0.31f, 0.39f));
        _cancelButton.Pressed += CancelGeneration;
        inputRow.AddChild(_cancelButton);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 10);
        layout.AddChild(footer);

        _clearButton = new Button
        {
            Text = "清空对话",
        };
        ApplyQuietButtonStyle(_clearButton);
        _clearButton.Pressed += OnClearPressed;
        footer.AddChild(_clearButton);

        _settingsButton = new Button
        {
            Text = "模型设置",
        };
        ApplyQuietButtonStyle(_settingsButton);
        _settingsButton.Pressed += () => _openSettings?.Invoke();
        footer.AddChild(_settingsButton);

        var hint = new Label
        {
            Text = "对话只保留在本次运行中",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        hint.AddThemeFontSizeOverride("font_size", 12);
        hint.AddThemeColorOverride(
            "font_color",
            new Color(0.57f, 0.53f, 0.60f));
        footer.AddChild(hint);
    }

    private async void OnSendPressed()
    {
        await SendCurrentInputAsync();
    }

    private async void OnInputSubmitted(string submittedText)
    {
        _ = submittedText;
        await SendCurrentInputAsync();
    }

    private async Task SendCurrentInputAsync()
    {
        if (
            !_initialized ||
            _chatService is null ||
            _input is null ||
            _tryBeginGeneration is null ||
            _generationCompleted is null ||
            _generationCancelled is null ||
            _generationFailed is null ||
            _generationCancellation is not null
        )
        {
            return;
        }

        var input = _input.Text.Trim();
        if (string.IsNullOrWhiteSpace(input))
        {
            ShowBubble("请输入内容后再发送。", 3d);
            return;
        }

        if (!_tryBeginGeneration())
        {
            ShowBubble("现在暂时不能开始聊天，请稍后再试。", 3d);
            return;
        }

        _input.Text = string.Empty;
        _generationCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                _lifetimeCancellation?.Token ?? CancellationToken.None);
        SetGenerating(true);
        _bubbleTimer?.Stop();
        HideBubble();

        try
        {
            var result = await _chatService.SendAsync(
                input,
                _generationCancellation.Token);
            if (!_initialized)
            {
                return;
            }

            RenderMessages();
            ShowBubble(result.Response.Reply, 6d);
            _generationCompleted(result);
            _logInformation?.Invoke(
                $"M4 chat turn completed; provider={_chatService.ProviderId}; " +
                $"fallback={result.UsedFallback}; behavior={result.Response.Behavior}.");
            GD.Print(
                $"DesktopPet M4 chat turn completed. " +
                $"Fallback: {result.UsedFallback}; " +
                $"behavior: {result.Response.Behavior}.");
        }
        catch (OperationCanceledException)
        {
            if (_initialized)
            {
                RenderMessages();
                ShowBubble("本次回复已取消。", 3d);
                _generationCancelled();
                _logInformation?.Invoke("M4 chat generation was cancelled.");
                GD.Print("DesktopPet M4 chat generation cancelled.");
            }
        }
        catch (Exception exception) when (
            exception is ChatGenerationException or
            ChatBusyException or
            ChatInputException)
        {
            if (_initialized)
            {
                RenderMessages();
                var statusCode =
                    exception is ChatGenerationException generationException
                        ? generationException.StatusCode
                        : exception.GetType().Name;
                ShowBubble(
                    FriendlyGenerationFailure(statusCode),
                    4d);
                _generationFailed();
                _logWarning?.Invoke(
                    $"M4 chat generation failed safely; " +
                    $"status={statusCode}.");
                GD.Print("DesktopPet M4 chat generation failed safely.");
            }
        }
        finally
        {
            _generationCancellation?.Dispose();
            _generationCancellation = null;
            if (_initialized)
            {
                SetGenerating(false);
                RefreshProviderStatus();
            }
        }
    }

    private async Task RefreshProviderStatusAsync(
        CancellationToken cancellationToken)
    {
        if (_chatService is null || _providerStatus is null)
        {
            return;
        }

        try
        {
            var snapshot = await _chatService.GetProviderSnapshotAsync(
                cancellationToken);
            if (_initialized && _providerStatus is not null)
            {
                ApplyProviderStatus(
                    snapshot.ProviderId,
                    snapshot.ModelId,
                    snapshot.IsAvailable,
                    snapshot.StatusCode);
            }
        }
        catch (OperationCanceledException)
        {
            // Node shutdown owns this cancellation.
        }
        catch (Exception exception)
        {
            if (_initialized && _providerStatus is not null)
            {
                ApplyProviderStatus(
                    _chatService.ProviderId,
                    string.Empty,
                    isAvailable: false,
                    statusCode: "status_unavailable");
            }

            _logWarning?.Invoke(
                $"M4 provider status check failed safely; " +
                $"code={exception.GetType().Name}.");
        }
    }

    private void RenderMessages()
    {
        if (_chatService is null || _messageList is null)
        {
            return;
        }

        foreach (var child in _messageList.GetChildren())
        {
            _messageList.RemoveChild(child);
            child.QueueFree();
        }

        var messages = _chatService.Messages;
        if (messages.Count == 0)
        {
            _messageList.AddChild(CreateEmptyConversationState());
            return;
        }

        foreach (var message in messages)
        {
            _messageList.AddChild(CreateMessageRow(message));
        }

        Callable.From(ScrollTranscriptToBottom).CallDeferred();
    }

    private static Control CreateEmptyConversationState()
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 0.975f, 0.985f, 1f),
                new Color(0.96f, 0.87f, 0.91f, 1f),
                15));

        var margin = new MarginContainer();
        AddMargins(margin, 18, 22, 18, 22);
        panel.AddChild(margin);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 6);
        margin.AddChild(content);

        var heart = new Label
        {
            Text = "♡",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        heart.AddThemeFontSizeOverride("font_size", 26);
        heart.AddThemeColorOverride(
            "font_color",
            new Color(0.91f, 0.55f, 0.68f));
        content.AddChild(heart);

        var title = new Label
        {
            Text = "今天想聊些什么？",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 16);
        title.AddThemeColorOverride(
            "font_color",
            new Color(0.30f, 0.27f, 0.35f));
        content.AddChild(title);

        var hint = new Label
        {
            Text = "输入一句话，按 Enter 或点击“发送”就可以开始。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        hint.AddThemeFontSizeOverride("font_size", 13);
        hint.AddThemeColorOverride(
            "font_color",
            new Color(0.57f, 0.52f, 0.61f));
        content.AddChild(hint);
        return panel;
    }

    private static Control CreateMessageRow(ChatMessage message)
    {
        var fromUser = message.Role == ChatMessageRole.User;
        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        row.AddThemeConstantOverride("separation", 18);

        var spacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var bubble = CreateMessageBubble(message, fromUser);
        if (fromUser)
        {
            row.AddChild(spacer);
            row.AddChild(bubble);
        }
        else
        {
            row.AddChild(bubble);
            row.AddChild(spacer);
        }

        return row;
    }

    private static Control CreateMessageBubble(
        ChatMessage message,
        bool fromUser)
    {
        var bubbleWidth = EstimateMessageBubbleWidth(message.Content);
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(bubbleWidth, 0f),
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                fromUser
                    ? new Color(1f, 0.91f, 0.94f, 1f)
                    : new Color(0.92f, 0.96f, 1f, 1f),
                fromUser
                    ? new Color(0.96f, 0.74f, 0.82f, 1f)
                    : new Color(0.73f, 0.84f, 0.94f, 1f),
                16));

        var margin = new MarginContainer();
        AddMargins(margin, 14, 10, 14, 12);
        panel.AddChild(margin);

        var messageLabel = new Label
        {
            Text = message.Content,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(bubbleWidth - 28f, 0f),
        };
        messageLabel.AddThemeFontSizeOverride("font_size", 15);
        messageLabel.AddThemeColorOverride(
            "font_color",
            new Color(0.24f, 0.22f, 0.29f));
        margin.AddChild(messageLabel);
        return panel;
    }

    private static float EstimateMessageBubbleWidth(string text)
    {
        var units = 0d;
        foreach (var rune in text.EnumerateRunes().Take(42))
        {
            units += rune.Value switch
            {
                ' ' => 0.35d,
                <= 0x7f => 0.58d,
                > 0xffff => 2d,
                _ => 1d,
            };
        }

        return Math.Clamp(
            96f + ((float)units * 8.6f),
            174f,
            MessageBubbleMaximumWidth);
    }

    private void ScrollTranscriptToBottom()
    {
        if (_transcriptScroll is null)
        {
            return;
        }

        _transcriptScroll.ScrollVertical =
            checked((int)_transcriptScroll.GetVScrollBar().MaxValue);
    }

    private void ApplyProviderStatus(
        string providerId,
        string modelId,
        bool isAvailable,
        string statusCode)
    {
        if (
            _providerStatus is null ||
            _providerStatusDot is null ||
            _providerStatusPanel is null
        )
        {
            return;
        }

        var mode = providerId switch
        {
            ProviderIds.Mock => "离线陪伴",
            ProviderIds.Ollama => "本地模型",
            ProviderIds.OpenAICompatible => "云端模型",
            _ => "模型",
        };
        var selectedModel = string.IsNullOrWhiteSpace(modelId)
            ? "尚未选择"
            : modelId.Trim();
        _providerStatus.Text = isAvailable
            ? $"{mode} · {selectedModel}"
            : $"{mode}暂不可用 · {FriendlyProviderStatus(statusCode)}";
        _providerStatus.TooltipText =
            $"{providerId} · {statusCode} · {selectedModel}";

        var fill = isAvailable
            ? new Color(0.91f, 0.97f, 0.95f, 1f)
            : new Color(1f, 0.93f, 0.94f, 1f);
        var border = isAvailable
            ? new Color(0.71f, 0.87f, 0.81f, 1f)
            : new Color(0.94f, 0.72f, 0.76f, 1f);
        var accent = isAvailable
            ? new Color(0.33f, 0.65f, 0.52f)
            : new Color(0.82f, 0.39f, 0.48f);
        _providerStatusPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(fill, border, 12));
        _providerStatusDot.AddThemeColorOverride(
            "font_color",
            accent);
        _providerStatus.AddThemeColorOverride(
            "font_color",
            isAvailable
                ? new Color(0.25f, 0.42f, 0.37f)
                : new Color(0.55f, 0.28f, 0.34f));
    }

    private static string FriendlyProviderStatus(string statusCode)
    {
        return statusCode switch
        {
            "cloud_consent_required" => "等待云端授权",
            "credential_missing" => "需要保存 API Key",
            "authentication_failed" => "API Key 无效",
            "model_not_selected" => "尚未选择模型",
            "provider_unreachable" => "无法连接服务",
            "request_timeout" => "连接超时",
            "rate_limited" => "服务暂时繁忙",
            "status_unavailable" => "状态检查失败",
            _ => "请检查模型设置",
        };
    }

    private void SetGenerating(bool generating)
    {
        if (
            _input is null ||
            _sendButton is null ||
            _cancelButton is null ||
            _clearButton is null ||
            _settingsButton is null
        )
        {
            return;
        }

        _input.Editable = !generating;
        _input.PlaceholderText = generating
            ? "正在认真想怎么回答你…"
            : "想和我说些什么？";
        _sendButton.Disabled = generating;
        _sendButton.Visible = !generating;
        _cancelButton.Disabled = !generating;
        _cancelButton.Visible = generating;
        _clearButton.Disabled = generating;
        _settingsButton.Disabled = generating;
    }

    private static string FriendlyGenerationFailure(string statusCode)
    {
        return statusCode switch
        {
            "cloud_consent_required" =>
                "请先在模型设置中确认云端数据发送。",
            "credential_missing" =>
                "请先在模型设置中保存 API Key。",
            "authentication_failed" =>
                "API Key 无效或权限不足。",
            "model_not_selected" =>
                "请先在模型设置中选择模型。",
            "provider_unreachable" =>
                "当前模型服务无法连接。",
            "request_timeout" =>
                "模型回复超时，请稍后重试。",
            "rate_limited" =>
                "模型服务暂时限流，请稍后重试。",
            "invalid_provider_response" or "response_too_large" =>
                "模型返回了无法安全处理的内容。",
            _ => "回复失败，请检查模型设置后重试。",
        };
    }

    private void OnClearPressed()
    {
        if (_chatService?.TryClear() != true)
        {
            ShowBubble("生成期间不能清空记录。", 3d);
            return;
        }

        RenderMessages();
        ShowBubble("本轮聊天记录已清空。", 3d);
        _logInformation?.Invoke("M4 process-local chat history was cleared.");
    }

    private void OnChatWindowCloseRequested()
    {
        CancelGeneration();
        _chatWindow?.Hide();
    }

    private void ShowBubble(
        string text,
        double? autoHideSeconds)
    {
        if (
            !_petWindowVisible ||
            _bubbleWindow is null ||
            _bubbleLabel is null ||
            _bubbleTimer is null
        )
        {
            return;
        }

        var normalized = PrepareBubbleText(text);
        _bubbleLabel.Text = normalized;
        _bubbleWindow.Size = new Vector2I(
            BubbleWindowWidth,
            CalculateBubbleHeight(normalized));
        PositionBubbleWindow();
        _bubbleWindow.Show();

        _bubbleTimer.Stop();
        if (autoHideSeconds is not null)
        {
            _bubbleTimer.Start(autoHideSeconds.Value);
        }
    }

    private void HideBubble()
    {
        _bubbleWindow?.Hide();
    }

    private void PositionBubbleWindow()
    {
        if (_bubbleWindow is null)
        {
            return;
        }

        var mainWindow = GetWindow();
        var screen = DisplayServer.GetScreenFromRect(
            new Rect2I(mainWindow.Position, mainWindow.Size));
        if (screen < 0)
        {
            screen = DisplayServer.GetPrimaryScreen();
        }

        var bubbleSize = _bubbleWindow.Size;
        var usable = DisplayServer.ScreenGetUsableRect(screen);
        if (
            usable.Size.X < bubbleSize.X ||
            usable.Size.Y < bubbleSize.Y
        )
        {
            ApplyBubbleTailOrientation(pointsUp: false);
            _bubbleWindow.Position = mainWindow.Position;
            return;
        }

        var x =
            mainWindow.Position.X +
            ((mainWindow.Size.X - bubbleSize.X) / 2);
        var y = mainWindow.Position.Y - bubbleSize.Y - 8;
        var pointsUp = false;
        if (y < usable.Position.Y)
        {
            y = mainWindow.Position.Y + mainWindow.Size.Y + 8;
            pointsUp = true;
        }

        x = Math.Clamp(
            x,
            usable.Position.X,
            usable.End.X - bubbleSize.X);
        y = Math.Clamp(
            y,
            usable.Position.Y,
            usable.End.Y - bubbleSize.Y);
        ApplyBubbleTailOrientation(pointsUp);
        _bubbleWindow.Position = new Vector2I(x, y);
    }

    private void ApplyBubbleTailOrientation(bool pointsUp)
    {
        if (
            _bubbleWindow is null ||
            _bubblePanel is null ||
            _bubbleTailBorder is null ||
            _bubbleTailFill is null
        )
        {
            return;
        }

        _bubblePanel.OffsetTop = pointsUp ? BubbleTailHeight : 0;
        _bubblePanel.OffsetBottom = pointsUp ? 0 : -BubbleTailHeight;
        var tailY = pointsUp
            ? 0f
            : _bubbleWindow.Size.Y - BubbleTailHeight;
        var tailPosition = new Vector2(
            (BubbleWindowWidth - 34f) / 2f,
            tailY);
        _bubbleTailBorder.Position = tailPosition;
        _bubbleTailFill.Position = tailPosition;

        if (pointsUp)
        {
            _bubbleTailBorder.Polygon =
            [
                new Vector2(0f, BubbleTailHeight),
                new Vector2(34f, BubbleTailHeight),
                new Vector2(17f, 0f),
            ];
            _bubbleTailFill.Polygon =
            [
                new Vector2(2f, BubbleTailHeight),
                new Vector2(32f, BubbleTailHeight),
                new Vector2(17f, 3f),
            ];
            return;
        }

        _bubbleTailBorder.Polygon =
        [
            new Vector2(0f, 0f),
            new Vector2(34f, 0f),
            new Vector2(17f, BubbleTailHeight),
        ];
        _bubbleTailFill.Polygon =
        [
            new Vector2(2f, 0f),
            new Vector2(32f, 0f),
            new Vector2(17f, BubbleTailHeight - 3f),
        ];
    }

    private static string PrepareBubbleText(string text)
    {
        var normalizedBuilder = new StringBuilder(text.Length);
        var previousWasWhitespace = false;
        foreach (var rune in text.Trim().EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                if (
                    normalizedBuilder.Length > 0 &&
                    !previousWasWhitespace
                )
                {
                    normalizedBuilder.Append(' ');
                }

                previousWasWhitespace = true;
                continue;
            }

            normalizedBuilder.Append(rune.ToString());
            previousWasWhitespace = false;
        }

        var normalized = normalizedBuilder.ToString().TrimEnd();
        var runes = normalized.EnumerateRunes().ToArray();
        if (runes.Length <= BubbleMaximumCharacters)
        {
            return normalized;
        }

        normalizedBuilder.Clear();
        foreach (var rune in runes.Take(BubbleMaximumCharacters - 1))
        {
            normalizedBuilder.Append(rune.ToString());
        }

        normalizedBuilder.Append('…');
        return normalizedBuilder.ToString();
    }

    private static int CalculateBubbleHeight(string text)
    {
        var lineCount = 1;
        var currentLineUnits = 0d;
        foreach (var rune in text.EnumerateRunes())
        {
            var runeUnits = rune.Value switch
            {
                ' ' => 0.35d,
                <= 0x7f => 0.6d,
                > 0xffff => 2d,
                _ => 1d,
            };
            if (
                currentLineUnits > 0d &&
                currentLineUnits + runeUnits > BubbleLineCapacityUnits
            )
            {
                lineCount++;
                currentLineUnits = 0d;
            }

            currentLineUnits += runeUnits;
        }

        return Math.Clamp(
            BubbleVerticalPadding + (lineCount * BubbleLineHeight),
            BubbleMinimumHeight,
            BubbleMaximumHeight);
    }

    private void CenterChatWindow()
    {
        if (_chatWindow is null)
        {
            return;
        }

        var mainWindow = GetWindow();
        var screen = DisplayServer.GetScreenFromRect(
            new Rect2I(mainWindow.Position, mainWindow.Size));
        if (screen < 0)
        {
            screen = DisplayServer.GetPrimaryScreen();
        }

        var usable = DisplayServer.ScreenGetUsableRect(screen);
        if (
            usable.Size.X < _chatWindow.Size.X ||
            usable.Size.Y < _chatWindow.Size.Y
        )
        {
            _chatWindow.Position = usable.Position;
            return;
        }

        _chatWindow.Position = new Vector2I(
            usable.Position.X + ((usable.Size.X - _chatWindow.Size.X) / 2),
            usable.Position.Y + ((usable.Size.Y - _chatWindow.Size.Y) / 2));
    }

    private static StyleBoxFlat CreatePanelStyle(
        Color background,
        Color border,
        int radius)
    {
        return new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusBottomLeft = radius,
        };
    }

    private static void ApplyLineEditStyle(LineEdit lineEdit)
    {
        lineEdit.AddThemeStyleboxOverride(
            "normal",
            CreatePanelStyle(
                new Color(1f, 0.985f, 0.99f, 1f),
                new Color(0.91f, 0.84f, 0.88f, 1f),
                11));
        lineEdit.AddThemeStyleboxOverride(
            "focus",
            CreatePanelStyle(
                new Color(1f, 1f, 1f, 1f),
                new Color(0.94f, 0.55f, 0.68f, 1f),
                11));
        lineEdit.AddThemeColorOverride(
            "font_color",
            new Color(0.24f, 0.22f, 0.29f));
        lineEdit.AddThemeColorOverride(
            "font_placeholder_color",
            new Color(0.60f, 0.55f, 0.63f, 0.86f));
        lineEdit.AddThemeColorOverride(
            "caret_color",
            new Color(0.89f, 0.42f, 0.59f));
        lineEdit.AddThemeFontSizeOverride("font_size", 15);
    }

    private static void ApplyButtonStyle(
        Button button,
        Color background,
        Color hover,
        Color text)
    {
        button.AddThemeStyleboxOverride(
            "normal",
            CreatePanelStyle(background, background, 11));
        button.AddThemeStyleboxOverride(
            "hover",
            CreatePanelStyle(hover, hover, 11));
        button.AddThemeStyleboxOverride(
            "pressed",
            CreatePanelStyle(background, hover, 11));
        button.AddThemeStyleboxOverride(
            "disabled",
            CreatePanelStyle(
                new Color(
                    background.R,
                    background.G,
                    background.B,
                    0.48f),
                new Color(
                    background.R,
                    background.G,
                    background.B,
                    0.20f),
                11));
        button.AddThemeColorOverride("font_color", text);
        button.AddThemeColorOverride("font_hover_color", text);
        button.AddThemeColorOverride("font_pressed_color", text);
        button.AddThemeColorOverride(
            "font_disabled_color",
            new Color(text.R, text.G, text.B, 0.60f));
        button.AddThemeFontSizeOverride("font_size", 14);
    }

    private static void ApplyQuietButtonStyle(Button button)
    {
        button.CustomMinimumSize = new Vector2(96f, 34f);
        ApplyButtonStyle(
            button,
            new Color(1f, 1f, 1f, 0.72f),
            new Color(1f, 0.91f, 0.94f, 1f),
            new Color(0.47f, 0.38f, 0.47f));
    }

    private static void AddMargins(
        MarginContainer margin,
        int left,
        int top,
        int right,
        int bottom)
    {
        margin.AddThemeConstantOverride("margin_left", left);
        margin.AddThemeConstantOverride("margin_top", top);
        margin.AddThemeConstantOverride("margin_right", right);
        margin.AddThemeConstantOverride("margin_bottom", bottom);
    }
}
