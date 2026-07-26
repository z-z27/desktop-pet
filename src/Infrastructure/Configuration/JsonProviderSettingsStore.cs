using System.Text.Json;
using DesktopPet.Application.Chat;

namespace DesktopPet.Infrastructure.Configuration;

public sealed class JsonProviderSettingsStore : IProviderSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly object _gate = new();

    public JsonProviderSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public ProviderSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(FilePath))
            {
                return ProviderSettings.CreateDefault();
            }

            try
            {
                using var stream = new FileStream(
                    FilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);
                return JsonSerializer.Deserialize<ProviderSettings>(
                           stream,
                           SerializerOptions)
                       ?? ProviderSettings.CreateDefault();
            }
            catch (JsonException)
            {
                return ProviderSettings.CreateDefault();
            }
            catch (NotSupportedException)
            {
                return ProviderSettings.CreateDefault();
            }
        }
    }

    public void Save(ProviderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized =
            ProviderSettingsValidator.NormalizeAndValidate(settings);

        lock (_gate)
        {
            var directory = Path.GetDirectoryName(FilePath)
                ?? throw new InvalidOperationException(
                    "The provider settings path has no parent directory.");
            Directory.CreateDirectory(directory);

            var temporaryPath = FilePath + ".tmp";
            try
            {
                using (var stream = new FileStream(
                    temporaryPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None))
                {
                    JsonSerializer.Serialize(
                        stream,
                        normalized,
                        SerializerOptions);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporaryPath, FilePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }
    }
}
