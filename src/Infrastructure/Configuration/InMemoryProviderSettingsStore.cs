using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Configuration;

public sealed class InMemoryProviderSettingsStore : IProviderSettingsStore
{
    private readonly object _gate = new();
    private ProviderSettings _settings;

    public InMemoryProviderSettingsStore(ProviderSettings settings)
    {
        _settings =
            ProviderSettingsValidator.NormalizeAndValidate(settings);
    }

    public ProviderSettings Load()
    {
        lock (_gate)
        {
            return _settings;
        }
    }

    public void Save(ProviderSettings settings)
    {
        var normalized =
            ProviderSettingsValidator.NormalizeAndValidate(settings);
        lock (_gate)
        {
            _settings = normalized;
        }
    }
}
