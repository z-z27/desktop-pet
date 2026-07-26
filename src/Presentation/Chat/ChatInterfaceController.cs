using System.Text;
using DesktopPet.Application.Chat;
using Godot;

namespace DesktopPet.Presentation.Chat;

public sealed partial class ChatInterfaceController : Node
{
    private const int BubbleMaximumCharacters = 80;
    private const int BubbleWindowWidth = 320;
    private const int BubbleMinimumHeight = 72;
    private const int BubbleMaximumHeight = 176;
    private const int BubbleVerticalPadding = 26;
    private const int BubbleLineHeight = 24;
    private const double BubbleLineCapacityUnits = 15d;
    private static readonly Vector2I ChatWindowSize = new(520, 620);

    private ChatService? _chatService;
    private Func<bool>? _tryBeginGeneration;
    private Action<ChatTurnResult>? _generationCompleted;
    private Action? _generationCancelled;
    private Action? _generationFailed;
    private Action<string>? _logInformation;
    private Action<string>? _logWarning;

    private Window? _chatWindow;
    private Window? _bubbleWindow;
    private RichTextLabel? _transcript;
    private LineEdit? _input;
    private Button? _sendButton;
    private Button? _cancelButton;
    private Button? _clearButton;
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
        _logInformation = logInformation
            ?? throw new ArgumentNullException(nameof(logInformation));
        _logWarning = logWarning
            ?? throw new ArgumentNullException(nameof(logWarning));

        _lifetimeCancellation = new CancellationTokenSource();
        CreateBubbleWindow();
        CreateChatWindow();
        _initialized = true;
        _ = RefreshProviderStatusAsync(_lifetimeCancellation.Token);

        GD.Print("DesktopPet M4 chat interface loaded. Provider: mock.");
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
            Transient = true,
        };
        AddChild(_bubbleWindow);

        var panel = new PanelContainer();
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        panel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(0.10f, 0.12f, 0.16f, 0.96f),
                new Color(0.42f, 0.74f, 0.96f, 1f),
                14));
        _bubbleWindow.AddChild(panel);

        var margin = new MarginContainer();
        AddMargins(margin, 14, 10, 14, 10);
        panel.AddChild(margin);

        _bubbleLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _bubbleLabel.AddThemeFontSizeOverride("font_size", 15);
        margin.AddChild(_bubbleLabel);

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
            Title = "DesktopPet 聊天",
            Size = ChatWindowSize,
            MinSize = new Vector2I(440, 520),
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
                new Color(0.075f, 0.09f, 0.12f, 1f),
                new Color(0.19f, 0.27f, 0.36f, 1f),
                0));
        _chatWindow.AddChild(background);

        var outerMargin = new MarginContainer();
        AddMargins(outerMargin, 18, 16, 18, 16);
        background.AddChild(outerMargin);

        var layout = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        layout.AddThemeConstantOverride("separation", 10);
        outerMargin.AddChild(layout);

        var title = new Label
        {
            Text = "DesktopPet · 本地 Mock 聊天",
        };
        title.AddThemeFontSizeOverride("font_size", 22);
        layout.AddChild(title);

        _providerStatus = new Label
        {
            Text = "Provider: mock · 正在检查…",
        };
        _providerStatus.AddThemeColorOverride(
            "font_color",
            new Color(0.62f, 0.78f, 0.92f));
        layout.AddChild(_providerStatus);

        _transcript = new RichTextLabel
        {
            BbcodeEnabled = false,
            SelectionEnabled = true,
            ContextMenuEnabled = true,
            ScrollActive = true,
            FitContent = false,
            CustomMinimumSize = new Vector2(0f, 390f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Text = "还没有消息。输入内容后按 Enter 或点击“发送”。",
        };
        _transcript.AddThemeFontSizeOverride("normal_font_size", 15);
        layout.AddChild(_transcript);

        var inputRow = new HBoxContainer();
        inputRow.AddThemeConstantOverride("separation", 8);
        layout.AddChild(inputRow);

        _input = new LineEdit
        {
            PlaceholderText = "输入消息…",
            MaxLength = ChatService.MaximumInputLength,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _input.TextSubmitted += OnInputSubmitted;
        inputRow.AddChild(_input);

        _sendButton = new Button
        {
            Text = "发送",
        };
        _sendButton.Pressed += OnSendPressed;
        inputRow.AddChild(_sendButton);

        _cancelButton = new Button
        {
            Text = "取消",
            Disabled = true,
        };
        _cancelButton.Pressed += CancelGeneration;
        inputRow.AddChild(_cancelButton);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 10);
        layout.AddChild(footer);

        _clearButton = new Button
        {
            Text = "清空本轮记录",
        };
        _clearButton.Pressed += OnClearPressed;
        footer.AddChild(_clearButton);

        var hint = new Label
        {
            Text =
                "特殊测试：测试非法响应、取消测试、测试错误、测试长回复。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        hint.AddThemeColorOverride(
            "font_color",
            new Color(0.66f, 0.69f, 0.74f));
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
        ShowBubble("思考中…", autoHideSeconds: null);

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
                ShowBubble("回复失败，请稍后重试。", 4d);
                _generationFailed();
                _logWarning?.Invoke(
                    $"M4 chat generation failed safely; " +
                    $"code={exception.GetType().Name}.");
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
                _providerStatus.Text =
                    $"Provider: {snapshot.ProviderId} · " +
                    $"{snapshot.StatusCode} · 模型: {snapshot.ModelId}";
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
                _providerStatus.Text = "Provider: mock · 状态不可用";
            }

            _logWarning?.Invoke(
                $"M4 provider status check failed safely; " +
                $"code={exception.GetType().Name}.");
        }
    }

    private void RenderMessages()
    {
        if (_chatService is null || _transcript is null)
        {
            return;
        }

        var messages = _chatService.Messages;
        if (messages.Count == 0)
        {
            _transcript.Text =
                "还没有消息。输入内容后按 Enter 或点击“发送”。";
            return;
        }

        var builder = new StringBuilder();
        foreach (var message in messages)
        {
            builder.AppendLine(
                message.Role == ChatMessageRole.User
                    ? "你"
                    : "桌宠");
            builder.AppendLine(message.Content);
            builder.AppendLine();
        }

        _transcript.Text = builder.ToString().TrimEnd();
    }

    private void SetGenerating(bool generating)
    {
        if (
            _input is null ||
            _sendButton is null ||
            _cancelButton is null ||
            _clearButton is null
        )
        {
            return;
        }

        _input.Editable = !generating;
        _sendButton.Disabled = generating;
        _cancelButton.Disabled = !generating;
        _clearButton.Disabled = generating;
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
            _bubbleWindow.Position = mainWindow.Position;
            return;
        }

        var x =
            mainWindow.Position.X +
            ((mainWindow.Size.X - bubbleSize.X) / 2);
        var y = mainWindow.Position.Y - bubbleSize.Y - 8;
        if (y < usable.Position.Y)
        {
            y = mainWindow.Position.Y + mainWindow.Size.Y + 8;
        }

        x = Math.Clamp(
            x,
            usable.Position.X,
            usable.End.X - bubbleSize.X);
        y = Math.Clamp(
            y,
            usable.Position.Y,
            usable.End.Y - bubbleSize.Y);
        _bubbleWindow.Position = new Vector2I(x, y);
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
