using DesktopPet.Application.Chat;
using Godot;

namespace DesktopPet.Presentation.Chat;

public sealed partial class ProviderSettingsController : Node
{
    private static readonly Vector2I SettingsWindowSize = new(680, 760);

    private ProviderSettingsService? _settingsService;
    private IModelProvider? _modelRouter;
    private IProviderCredentialStore? _credentialStore;
    private Func<bool>? _isGenerating;
    private Action? _settingsApplied;
    private Action<string>? _logInformation;
    private Action<string>? _logWarning;

    private Window? _window;
    private OptionButton? _provider;
    private LineEdit? _baseUrl;
    private LineEdit? _modelId;
    private OptionButton? _modelOptions;
    private SpinBox? _timeout;
    private CheckBox? _cloudConsent;
    private Label? _cloudWarning;
    private Label? _credentialStatus;
    private LineEdit? _credentialInput;
    private Button? _saveCredentialButton;
    private Button? _deleteCredentialButton;
    private Button? _refreshModelsButton;
    private Button? _testConnectionButton;
    private Button? _saveButton;
    private PanelContainer? _statusPanel;
    private Label? _status;

    private ProviderSettings _workingSettings =
        ProviderSettings.CreateDefault();
    private string _loadedProviderId = ProviderIds.Mock;
    private IReadOnlyList<ModelInfo> _listedModels = [];
    private CancellationTokenSource? _lifetimeCancellation;
    private CancellationTokenSource? _operationCancellation;
    private bool _initialized;
    private bool _networkOperationActive;
    private bool? _lastControlsLocked;

    public void Initialize(
        ProviderSettingsService settingsService,
        IModelProvider modelRouter,
        IProviderCredentialStore credentialStore,
        Func<bool> isGenerating,
        Action settingsApplied,
        Action<string> logInformation,
        Action<string> logWarning)
    {
        if (_initialized)
        {
            throw new InvalidOperationException(
                "The M5 provider settings interface is already initialized.");
        }

        _settingsService = settingsService
            ?? throw new ArgumentNullException(nameof(settingsService));
        _modelRouter = modelRouter
            ?? throw new ArgumentNullException(nameof(modelRouter));
        _credentialStore = credentialStore
            ?? throw new ArgumentNullException(nameof(credentialStore));
        _isGenerating = isGenerating
            ?? throw new ArgumentNullException(nameof(isGenerating));
        _settingsApplied = settingsApplied
            ?? throw new ArgumentNullException(nameof(settingsApplied));
        _logInformation = logInformation
            ?? throw new ArgumentNullException(nameof(logInformation));
        _logWarning = logWarning
            ?? throw new ArgumentNullException(nameof(logWarning));

        _lifetimeCancellation = new CancellationTokenSource();
        CreateSettingsWindow();
        _initialized = true;
        LoadPersistedSettings();
        GD.Print("DesktopPet M5 provider settings interface loaded.");
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (!_initialized)
        {
            return;
        }

        var controlsLocked =
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false);
        if (_lastControlsLocked != controlsLocked)
        {
            _lastControlsLocked = controlsLocked;
            UpdateControlState();
        }
    }

    public override void _ExitTree()
    {
        _operationCancellation?.Cancel();
        _operationCancellation?.Dispose();
        _operationCancellation = null;
        _lifetimeCancellation?.Cancel();
        _lifetimeCancellation?.Dispose();
        _lifetimeCancellation = null;
        _initialized = false;
    }

    public void OpenSettings()
    {
        if (!_initialized || _window is null)
        {
            return;
        }

        LoadPersistedSettings();
        if (!_window.Visible)
        {
            CenterWindow();
            _window.Show();
        }

        _window.GrabFocus();
    }

    private void CreateSettingsWindow()
    {
        _window = new Window
        {
            Name = "ProviderSettingsWindow",
            Visible = false,
            Title = "模型与连接",
            Size = SettingsWindowSize,
            MinSize = new Vector2I(600, 680),
            Unresizable = false,
            ForceNative = true,
            Transient = false,
        };
        _window.CloseRequested += OnCloseRequested;
        AddChild(_window);

        var background = new PanelContainer();
        background.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.FullRect);
        background.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 0.968f, 0.978f, 1f),
                new Color(0.94f, 0.84f, 0.88f, 1f),
                0));
        _window.AddChild(background);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddMargins(margin, 24, 20, 24, 20);
        background.AddChild(margin);

        var layout = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        layout.AddThemeConstantOverride("separation", 12);
        margin.AddChild(layout);

        var title = new Label
        {
            Text = "模型与连接",
        };
        title.AddThemeFontSizeOverride("font_size", 24);
        title.AddThemeColorOverride(
            "font_color",
            new Color(0.24f, 0.21f, 0.29f));
        layout.AddChild(title);

        var subtitle = new Label
        {
            Text = "选择桌宠使用的对话模型，并管理连接信息。",
        };
        subtitle.AddThemeFontSizeOverride("font_size", 14);
        subtitle.AddThemeColorOverride(
            "font_color",
            new Color(0.49f, 0.45f, 0.54f));
        layout.AddChild(subtitle);

        var privacyPanel = new PanelContainer();
        privacyPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(0.93f, 0.97f, 1f, 1f),
                new Color(0.76f, 0.85f, 0.94f, 1f),
                14));
        layout.AddChild(privacyPanel);

        var privacyMargin = new MarginContainer();
        AddMargins(privacyMargin, 14, 10, 14, 10);
        privacyPanel.AddChild(privacyMargin);

        var privacy = new Label
        {
            Text =
                "默认使用离线 Mock。只有你明确选择并保存云端 Provider 后，" +
                "DesktopPet 才会连接云端；不会自动回退到其他 Provider。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        privacy.AddThemeFontSizeOverride("font_size", 13);
        privacy.AddThemeColorOverride(
            "font_color",
            new Color(0.30f, 0.43f, 0.56f));
        privacyMargin.AddChild(privacy);

        var sectionTitle = new Label
        {
            Text = "连接方式",
        };
        sectionTitle.AddThemeFontSizeOverride("font_size", 16);
        sectionTitle.AddThemeColorOverride(
            "font_color",
            new Color(0.34f, 0.29f, 0.38f));
        layout.AddChild(sectionTitle);

        var connectionPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        connectionPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(1f, 1f, 1f, 0.98f),
                new Color(0.93f, 0.86f, 0.90f, 1f),
                16));
        layout.AddChild(connectionPanel);

        var connectionMargin = new MarginContainer();
        AddMargins(connectionMargin, 16, 14, 16, 14);
        connectionPanel.AddChild(connectionMargin);

        var form = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        form.AddThemeConstantOverride("separation", 9);
        connectionMargin.AddChild(form);

        _provider = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 38f),
        };
        _provider.AddItem("离线 Mock", 0);
        _provider.AddItem("本机 Ollama", 1);
        _provider.AddItem("OpenAI 兼容（DeepSeek 等）", 2);
        ApplyOptionButtonStyle(_provider);
        _provider.ItemSelected += OnProviderSelected;
        AddField(form, "对话来源", _provider);

        _baseUrl = new LineEdit
        {
            PlaceholderText = "https://api.example.com 或本机回环地址",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 38f),
        };
        ApplyLineEditStyle(_baseUrl);
        AddField(form, "服务地址", _baseUrl);

        _modelId = new LineEdit
        {
            PlaceholderText = "先刷新列表，或手动输入模型 ID",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MaxLength = 200,
            CustomMinimumSize = new Vector2(0f, 38f),
        };
        ApplyLineEditStyle(_modelId);
        AddField(form, "模型 ID", _modelId);

        _modelOptions = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 38f),
        };
        ApplyOptionButtonStyle(_modelOptions);
        _modelOptions.ItemSelected += OnListedModelSelected;
        AddField(form, "可用模型", _modelOptions);

        _timeout = new SpinBox
        {
            MinValue = ProviderSettings.MinimumTimeoutSeconds,
            MaxValue = ProviderSettings.MaximumTimeoutSeconds,
            Step = 1d,
            Value = ProviderSettings.DefaultTimeoutSeconds,
            Suffix = " 秒",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 38f),
        };
        ApplyLineEditStyle(_timeout.GetLineEdit());
        AddField(form, "请求超时", _timeout);

        _cloudConsent = new CheckBox
        {
            Text = "我明确同意向当前云端 Provider 发送聊天数据",
        };
        _cloudConsent.AddThemeColorOverride(
            "font_color",
            new Color(0.42f, 0.34f, 0.43f));
        form.AddChild(_cloudConsent);

        _cloudWarning = new Label
        {
            Text =
                "云端发送范围：当前输入，以及本次程序运行期间最近最多 20 条聊天消息。" +
                "Key 不写入配置或日志，仅保存到 Windows Credential Manager。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _cloudWarning.AddThemeColorOverride(
            "font_color",
            new Color(0.72f, 0.43f, 0.20f));
        _cloudWarning.AddThemeFontSizeOverride("font_size", 12);
        form.AddChild(_cloudWarning);

        _credentialStatus = new Label
        {
            Text = "API Key：未检查",
        };
        _credentialStatus.AddThemeColorOverride(
            "font_color",
            new Color(0.46f, 0.40f, 0.49f));
        form.AddChild(_credentialStatus);

        var credentialRow = new HBoxContainer();
        credentialRow.AddThemeConstantOverride("separation", 8);
        form.AddChild(credentialRow);

        _credentialInput = new LineEdit
        {
            PlaceholderText = "粘贴 Key（保存后立即清空，不会回显）",
            Secret = true,
            MaxLength = 1_280,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 38f),
        };
        ApplyLineEditStyle(_credentialInput);
        credentialRow.AddChild(_credentialInput);

        _saveCredentialButton = new Button
        {
            Text = "保存 Key",
            CustomMinimumSize = new Vector2(88f, 38f),
        };
        ApplySecondaryButtonStyle(_saveCredentialButton);
        _saveCredentialButton.Pressed += OnSaveCredentialPressed;
        credentialRow.AddChild(_saveCredentialButton);

        _deleteCredentialButton = new Button
        {
            Text = "删除 Key",
            CustomMinimumSize = new Vector2(88f, 38f),
        };
        ApplyDangerButtonStyle(_deleteCredentialButton);
        _deleteCredentialButton.Pressed += OnDeleteCredentialPressed;
        credentialRow.AddChild(_deleteCredentialButton);

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 8);
        layout.AddChild(actionRow);

        _refreshModelsButton = new Button
        {
            Text = "刷新模型列表",
            CustomMinimumSize = new Vector2(112f, 38f),
        };
        ApplySecondaryButtonStyle(_refreshModelsButton);
        _refreshModelsButton.Pressed += OnRefreshModelsPressed;
        actionRow.AddChild(_refreshModelsButton);

        _testConnectionButton = new Button
        {
            Text = "测试连接",
            CustomMinimumSize = new Vector2(92f, 38f),
        };
        ApplySecondaryButtonStyle(_testConnectionButton);
        _testConnectionButton.Pressed += OnTestConnectionPressed;
        actionRow.AddChild(_testConnectionButton);

        actionRow.AddChild(
            new Control
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            });

        _saveButton = new Button
        {
            Text = "保存设置",
            CustomMinimumSize = new Vector2(96f, 38f),
        };
        ApplyPrimaryButtonStyle(_saveButton);
        _saveButton.Pressed += OnSavePressed;
        actionRow.AddChild(_saveButton);

        var closeButton = new Button
        {
            Text = "关闭",
            CustomMinimumSize = new Vector2(76f, 38f),
        };
        ApplySecondaryButtonStyle(closeButton);
        closeButton.Pressed += OnCloseRequested;
        actionRow.AddChild(closeButton);

        _statusPanel = new PanelContainer();
        _statusPanel.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                new Color(0.93f, 0.97f, 1f, 1f),
                new Color(0.76f, 0.85f, 0.94f, 1f),
                13));
        layout.AddChild(_statusPanel);

        var statusMargin = new MarginContainer();
        AddMargins(statusMargin, 13, 9, 13, 9);
        _statusPanel.AddChild(statusMargin);

        _status = new Label
        {
            Text = "尚未进行操作。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _status.AddThemeFontSizeOverride("font_size", 13);
        statusMargin.AddChild(_status);
    }

    private void LoadPersistedSettings()
    {
        if (_settingsService is null)
        {
            return;
        }

        _workingSettings = _settingsService.Current;
        _loadedProviderId = _workingSettings.ActiveProviderId;
        if (_provider is not null)
        {
            _provider.Selected =
                ProviderIndex(_workingSettings.ActiveProviderId);
        }

        if (_timeout is not null)
        {
            _timeout.Value = _workingSettings.RequestTimeoutSeconds;
        }

        if (_cloudConsent is not null)
        {
            _cloudConsent.ButtonPressed =
                _workingSettings.CloudDataConsent;
        }

        LoadEndpointFields(_loadedProviderId);
        RefreshCredentialStatus();
        SetStatus(
            $"当前 Provider：{ProviderDisplayName(_loadedProviderId)}。");
        UpdateControlState();
    }

    private void LoadEndpointFields(string providerId)
    {
        if (
            _baseUrl is null ||
            _modelId is null ||
            _modelOptions is null
        )
        {
            return;
        }

        var endpoint = providerId switch
        {
            ProviderIds.OpenAICompatible =>
                _workingSettings.OpenAICompatible,
            ProviderIds.Ollama => _workingSettings.Ollama,
            _ => null,
        };
        _baseUrl.Text = endpoint?.BaseUrl ?? string.Empty;
        _modelId.Text = endpoint?.ModelId ?? string.Empty;
        _listedModels = [];
        PopulateModelOptions();
    }

    private ProviderSettings CaptureWorkingSettings()
    {
        if (
            _provider is null ||
            _baseUrl is null ||
            _modelId is null ||
            _timeout is null ||
            _cloudConsent is null
        )
        {
            return _workingSettings;
        }

        var updated = _workingSettings;
        var endpoint = _loadedProviderId switch
        {
            ProviderIds.OpenAICompatible =>
                updated.OpenAICompatible with
                {
                    BaseUrl = _baseUrl.Text,
                    ModelId = _modelId.Text,
                },
            ProviderIds.Ollama =>
                updated.Ollama with
                {
                    BaseUrl = _baseUrl.Text,
                    ModelId = _modelId.Text,
                },
            _ => null,
        };
        updated = _loadedProviderId switch
        {
            ProviderIds.OpenAICompatible => updated with
            {
                OpenAICompatible = endpoint!,
            },
            ProviderIds.Ollama => updated with
            {
                Ollama = endpoint!,
            },
            _ => updated,
        };

        return updated with
        {
            ActiveProviderId = ProviderIdFromIndex(_provider.Selected),
            RequestTimeoutSeconds =
                checked((int)Math.Round(_timeout.Value)),
            CloudDataConsent = _cloudConsent.ButtonPressed,
        };
    }

    private bool TrySaveSettings(bool showSuccess)
    {
        if (_settingsService is null)
        {
            return false;
        }

        try
        {
            var saved = _settingsService.Save(
                CaptureWorkingSettings());
            _workingSettings = saved;
            _loadedProviderId = saved.ActiveProviderId;
            _settingsApplied?.Invoke();
            if (showSuccess)
            {
                SetStatus(
                    $"设置已保存。当前 Provider：" +
                    $"{ProviderDisplayName(saved.ActiveProviderId)}。");
            }

            _logInformation?.Invoke(
                $"M5 provider settings saved; " +
                $"provider={saved.ActiveProviderId}; " +
                $"cloudConsent={saved.CloudDataConsent}.");
            return true;
        }
        catch (Exception exception) when (
            exception is ProviderSettingsValidationException or
            IOException or
            UnauthorizedAccessException)
        {
            SetStatus(
                "设置无效或无法保存。请检查 Base URL、模型 ID 和超时值。",
                isError: true);
            _logWarning?.Invoke(
                $"M5 provider settings save failed safely; " +
                $"code={exception.GetType().Name}.");
            return false;
        }
    }

    private async void OnRefreshModelsPressed()
    {
        if (
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false) ||
            _modelRouter is null ||
            !TrySaveSettings(showSuccess: false)
        )
        {
            return;
        }

        await RunNetworkOperationAsync(
            async cancellationToken =>
            {
                SetStatus("正在刷新模型列表…");
                var models = await _modelRouter.ListModelsAsync(
                    cancellationToken);
                _listedModels = models;
                PopulateModelOptions();
                SetStatus($"已发现 {models.Count} 个模型。");
            });
    }

    private async void OnTestConnectionPressed()
    {
        if (
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false) ||
            _modelRouter is null ||
            !TrySaveSettings(showSuccess: false)
        )
        {
            return;
        }

        await RunNetworkOperationAsync(
            async cancellationToken =>
            {
                SetStatus("正在测试连接…");
                var health = await _modelRouter.CheckHealthAsync(
                    cancellationToken);
                SetStatus(
                    health.IsAvailable
                        ? $"连接正常：{health.StatusCode}。"
                        : $"连接不可用：{FriendlyStatus(health.StatusCode)}。",
                    isError: !health.IsAvailable);
            });
    }

    private async Task RunNetworkOperationAsync(
        Func<CancellationToken, Task> operation)
    {
        _networkOperationActive = true;
        UpdateControlState();
        _operationCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                _lifetimeCancellation?.Token ?? CancellationToken.None);
        try
        {
            await operation(_operationCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            if (_initialized)
            {
                SetStatus("操作已取消。");
            }
        }
        catch (ModelProviderException exception)
        {
            if (_initialized)
            {
                SetStatus(
                    $"操作失败：{FriendlyStatus(exception.StatusCode)}。",
                    isError: true);
                _logWarning?.Invoke(
                    $"M5 provider operation failed safely; " +
                    $"status={exception.StatusCode}.");
            }
        }
        catch (Exception exception)
        {
            if (_initialized)
            {
                SetStatus(
                    "操作失败，但没有泄露上游响应或凭据信息。",
                    isError: true);
                _logWarning?.Invoke(
                    $"M5 provider operation failed safely; " +
                    $"code={exception.GetType().Name}.");
            }
        }
        finally
        {
            _operationCancellation?.Dispose();
            _operationCancellation = null;
            _networkOperationActive = false;
            if (_initialized)
            {
                UpdateControlState();
            }
        }
    }

    private void OnProviderSelected(long index)
    {
        _workingSettings = CaptureWorkingSettings();
        _loadedProviderId = ProviderIdFromIndex(checked((int)index));
        _workingSettings = _workingSettings with
        {
            ActiveProviderId = _loadedProviderId,
        };
        LoadEndpointFields(_loadedProviderId);
        RefreshCredentialStatus();
        UpdateControlState();
        SetStatus(
            $"已选择 {ProviderDisplayName(_loadedProviderId)}；" +
            "点击“保存设置”后生效。");
    }

    private void OnListedModelSelected(long index)
    {
        var modelIndex = checked((int)index) - 1;
        if (
            modelIndex >= 0 &&
            modelIndex < _listedModels.Count &&
            _modelId is not null
        )
        {
            _modelId.Text = _listedModels[modelIndex].Id;
        }
    }

    private void PopulateModelOptions()
    {
        if (_modelOptions is null)
        {
            return;
        }

        _modelOptions.Clear();
        _modelOptions.AddItem("手动输入模型 ID", 0);
        var selected = 0;
        for (var index = 0; index < _listedModels.Count; index++)
        {
            var model = _listedModels[index];
            _modelOptions.AddItem(model.DisplayName, index + 1);
            if (
                _modelId is not null &&
                string.Equals(
                    model.Id,
                    _modelId.Text.Trim(),
                    StringComparison.Ordinal)
            )
            {
                selected = index + 1;
            }
        }

        _modelOptions.Selected = selected;
    }

    private void OnSavePressed()
    {
        if (
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false)
        )
        {
            SetStatus("生成或连接检查期间不能修改 Provider。", isError: true);
            return;
        }

        _ = TrySaveSettings(showSuccess: true);
        UpdateControlState();
    }

    private void OnSaveCredentialPressed()
    {
        if (
            _credentialStore is null ||
            _credentialInput is null ||
            _loadedProviderId != ProviderIds.OpenAICompatible ||
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false)
        )
        {
            return;
        }

        var credential = _credentialInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(credential))
        {
            SetStatus("请输入需要保存的 API Key。", isError: true);
            return;
        }

        try
        {
            _credentialStore.Write(
                ProviderSettings.OpenAICredentialReference,
                credential);
            _credentialInput.Text = string.Empty;
            RefreshCredentialStatus();
            SetStatus(
                "Key 已保存到 Windows Credential Manager；" +
                "保存 Key 不会自动启用云端。");
            _logInformation?.Invoke(
                "M5 provider credential was saved to Windows Credential Manager.");
        }
        catch (Exception exception)
        {
            _credentialInput.Text = string.Empty;
            SetStatus(
                "Key 无法保存到 Windows Credential Manager。",
                isError: true);
            _logWarning?.Invoke(
                $"M5 provider credential save failed safely; " +
                $"code={exception.GetType().Name}.");
        }
    }

    private void OnDeleteCredentialPressed()
    {
        if (
            _credentialStore is null ||
            _loadedProviderId != ProviderIds.OpenAICompatible ||
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false)
        )
        {
            return;
        }

        try
        {
            var deleted = _credentialStore.Delete(
                ProviderSettings.OpenAICredentialReference);
            if (_credentialInput is not null)
            {
                _credentialInput.Text = string.Empty;
            }

            RefreshCredentialStatus();
            SetStatus(
                deleted
                    ? "Key 已从 Windows Credential Manager 删除。"
                    : "Windows Credential Manager 中没有可删除的 Key。");
            _logInformation?.Invoke(
                "M5 provider credential delete was requested.");
        }
        catch (Exception exception)
        {
            SetStatus(
                "无法从 Windows Credential Manager 删除 Key。",
                isError: true);
            _logWarning?.Invoke(
                $"M5 provider credential delete failed safely; " +
                $"code={exception.GetType().Name}.");
        }
    }

    private void RefreshCredentialStatus()
    {
        if (_credentialStatus is null)
        {
            return;
        }

        if (_loadedProviderId != ProviderIds.OpenAICompatible)
        {
            _credentialStatus.Text = "API Key：当前 Provider 不需要";
            return;
        }

        try
        {
            var present = _credentialStore?.Contains(
                ProviderSettings.OpenAICredentialReference) == true;
            _credentialStatus.Text = present
                ? "API Key：已安全保存（不会回显）"
                : "API Key：未保存";
        }
        catch (Exception exception)
        {
            _credentialStatus.Text = "API Key：状态不可用";
            _logWarning?.Invoke(
                $"M5 credential status check failed safely; " +
                $"code={exception.GetType().Name}.");
        }
    }

    private void UpdateControlState()
    {
        var locked =
            _networkOperationActive ||
            (_isGenerating?.Invoke() ?? false);
        var isMock = _loadedProviderId == ProviderIds.Mock;
        var isCloud =
            _loadedProviderId == ProviderIds.OpenAICompatible;

        if (_provider is not null)
        {
            _provider.Disabled = locked;
        }

        if (_baseUrl is not null)
        {
            _baseUrl.Editable = !locked && !isMock;
        }

        if (_modelId is not null)
        {
            _modelId.Editable = !locked && !isMock;
        }

        if (_modelOptions is not null)
        {
            _modelOptions.Disabled = locked || isMock;
        }

        if (_timeout is not null)
        {
            _timeout.Editable = !locked;
        }

        if (_cloudConsent is not null)
        {
            _cloudConsent.Visible = isCloud;
            _cloudConsent.Disabled = locked || !isCloud;
        }

        if (_cloudWarning is not null)
        {
            _cloudWarning.Visible = isCloud;
        }

        if (_credentialInput is not null)
        {
            _credentialInput.Visible = isCloud;
            _credentialInput.Editable = !locked && isCloud;
        }

        if (_saveCredentialButton is not null)
        {
            _saveCredentialButton.Visible = isCloud;
            _saveCredentialButton.Disabled = locked || !isCloud;
        }

        if (_deleteCredentialButton is not null)
        {
            _deleteCredentialButton.Visible = isCloud;
            _deleteCredentialButton.Disabled = locked || !isCloud;
        }

        if (_refreshModelsButton is not null)
        {
            _refreshModelsButton.Disabled = locked || isMock;
        }

        if (_testConnectionButton is not null)
        {
            _testConnectionButton.Disabled = locked;
        }

        if (_saveButton is not null)
        {
            _saveButton.Disabled = locked;
        }
    }

    private void OnCloseRequested()
    {
        _operationCancellation?.Cancel();
        _window?.Hide();
    }

    private void CenterWindow()
    {
        if (_window is null)
        {
            return;
        }

        var screen = DisplayServer.GetPrimaryScreen();
        var usable = DisplayServer.ScreenGetUsableRect(screen);
        _window.Position = new Vector2I(
            usable.Position.X +
            Math.Max(0, (usable.Size.X - _window.Size.X) / 2),
            usable.Position.Y +
            Math.Max(0, (usable.Size.Y - _window.Size.Y) / 2));
    }

    private void SetStatus(
        string text,
        bool isError = false)
    {
        if (_status is null)
        {
            return;
        }

        _status.Text = text;
        _status.AddThemeColorOverride(
            "font_color",
            isError
                ? new Color(0.68f, 0.25f, 0.34f)
                : new Color(0.30f, 0.43f, 0.56f));
        _statusPanel?.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(
                isError
                    ? new Color(1f, 0.93f, 0.94f, 1f)
                    : new Color(0.93f, 0.97f, 1f, 1f),
                isError
                    ? new Color(0.94f, 0.72f, 0.76f, 1f)
                    : new Color(0.76f, 0.85f, 0.94f, 1f),
                13));
    }

    private static string FriendlyStatus(string statusCode)
    {
        return statusCode switch
        {
            "ready" or "offline_ready" => "可用",
            "cloud_consent_required" => "尚未明确同意发送云端数据",
            "credential_missing" => "尚未保存 API Key",
            "authentication_failed" => "API Key 无效或权限不足",
            "model_not_selected" => "尚未选择模型",
            "provider_unreachable" => "无法连接 Provider",
            "request_timeout" => "请求超时",
            "rate_limited" => "Provider 暂时限流",
            "invalid_provider_response" => "Provider 返回格式无效",
            "response_too_large" => "Provider 响应超过安全上限",
            _ when statusCode.StartsWith(
                "provider_http_",
                StringComparison.Ordinal) =>
                $"Provider 返回 HTTP {statusCode["provider_http_".Length..]}",
            _ => statusCode,
        };
    }

    private static int ProviderIndex(string providerId)
    {
        return providerId switch
        {
            ProviderIds.Mock => 0,
            ProviderIds.Ollama => 1,
            ProviderIds.OpenAICompatible => 2,
            _ => 0,
        };
    }

    private static string ProviderIdFromIndex(int index)
    {
        return index switch
        {
            0 => ProviderIds.Mock,
            1 => ProviderIds.Ollama,
            2 => ProviderIds.OpenAICompatible,
            _ => ProviderIds.Mock,
        };
    }

    private static string ProviderDisplayName(string providerId)
    {
        return providerId switch
        {
            ProviderIds.Mock => "离线 Mock",
            ProviderIds.Ollama => "本机 Ollama",
            ProviderIds.OpenAICompatible => "OpenAI 兼容",
            _ => providerId,
        };
    }

    private static void AddField(
        VBoxContainer layout,
        string labelText,
        Control control)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        layout.AddChild(row);

        var label = new Label
        {
            Text = labelText,
            CustomMinimumSize = new Vector2(104f, 0f),
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeFontSizeOverride("font_size", 13);
        label.AddThemeColorOverride(
            "font_color",
            new Color(0.43f, 0.37f, 0.46f));
        row.AddChild(label);
        row.AddChild(control);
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
                10));
        lineEdit.AddThemeStyleboxOverride(
            "focus",
            CreatePanelStyle(
                Colors.White,
                new Color(0.94f, 0.55f, 0.68f, 1f),
                10));
        lineEdit.AddThemeColorOverride(
            "font_color",
            new Color(0.24f, 0.22f, 0.29f));
        lineEdit.AddThemeColorOverride(
            "font_placeholder_color",
            new Color(0.60f, 0.55f, 0.63f, 0.86f));
        lineEdit.AddThemeColorOverride(
            "caret_color",
            new Color(0.89f, 0.42f, 0.59f));
        lineEdit.AddThemeFontSizeOverride("font_size", 14);
    }

    private static void ApplyOptionButtonStyle(OptionButton button)
    {
        ApplyButtonStyle(
            button,
            new Color(1f, 0.985f, 0.99f, 1f),
            new Color(1f, 0.94f, 0.96f, 1f),
            new Color(0.31f, 0.27f, 0.35f),
            new Color(0.91f, 0.84f, 0.88f, 1f));
    }

    private static void ApplyPrimaryButtonStyle(Button button)
    {
        ApplyButtonStyle(
            button,
            new Color(0.94f, 0.55f, 0.68f, 1f),
            new Color(0.97f, 0.62f, 0.73f, 1f),
            Colors.White,
            new Color(0.94f, 0.55f, 0.68f, 1f));
    }

    private static void ApplySecondaryButtonStyle(Button button)
    {
        ApplyButtonStyle(
            button,
            new Color(1f, 1f, 1f, 0.88f),
            new Color(0.94f, 0.97f, 1f, 1f),
            new Color(0.39f, 0.36f, 0.44f),
            new Color(0.83f, 0.85f, 0.91f, 1f));
    }

    private static void ApplyDangerButtonStyle(Button button)
    {
        ApplyButtonStyle(
            button,
            new Color(1f, 0.94f, 0.95f, 1f),
            new Color(1f, 0.88f, 0.90f, 1f),
            new Color(0.66f, 0.27f, 0.35f),
            new Color(0.94f, 0.72f, 0.76f, 1f));
    }

    private static void ApplyButtonStyle(
        Button button,
        Color background,
        Color hover,
        Color text,
        Color border)
    {
        button.AddThemeStyleboxOverride(
            "normal",
            CreatePanelStyle(background, border, 10));
        button.AddThemeStyleboxOverride(
            "hover",
            CreatePanelStyle(hover, border, 10));
        button.AddThemeStyleboxOverride(
            "pressed",
            CreatePanelStyle(background, hover, 10));
        button.AddThemeStyleboxOverride(
            "disabled",
            CreatePanelStyle(
                new Color(
                    background.R,
                    background.G,
                    background.B,
                    0.48f),
                new Color(border.R, border.G, border.B, 0.34f),
                10));
        button.AddThemeColorOverride("font_color", text);
        button.AddThemeColorOverride("font_hover_color", text);
        button.AddThemeColorOverride("font_pressed_color", text);
        button.AddThemeColorOverride(
            "font_disabled_color",
            new Color(text.R, text.G, text.B, 0.48f));
        button.AddThemeFontSizeOverride("font_size", 13);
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
