namespace DesktopPet.Application.Chat;

public sealed class ProviderSettingsService
{
    private readonly object _gate = new();
    private readonly IProviderSettingsStore _store;
    private ProviderSettings _current;

    public ProviderSettingsService(IProviderSettingsStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));

        try
        {
            _current = ProviderSettingsValidator.NormalizeAndValidate(
                _store.Load());
        }
        catch (Exception exception) when (
            exception is ProviderSettingsValidationException or
            IOException or
            UnauthorizedAccessException)
        {
            _current = ProviderSettings.CreateDefault();
            LoadStatusCode = "defaults_after_invalid_local_settings";
        }
    }

    public event Action<ProviderSettings>? SettingsChanged;

    public string LoadStatusCode { get; } = "loaded";

    public ProviderSettings Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public ProviderSettings Save(ProviderSettings settings)
    {
        var normalized =
            ProviderSettingsValidator.NormalizeAndValidate(settings);

        lock (_gate)
        {
            _store.Save(normalized);
            _current = normalized;
        }

        SettingsChanged?.Invoke(normalized);
        return normalized;
    }
}
