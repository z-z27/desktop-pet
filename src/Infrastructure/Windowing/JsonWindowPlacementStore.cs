using System.Text.Json;
using DesktopPet.Application.Windowing;

namespace DesktopPet.Infrastructure.Windowing;

public sealed class JsonWindowPlacementStore : IWindowPlacementStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly object _gate = new();

    public JsonWindowPlacementStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public WindowPlacementState? Load()
    {
        lock (_gate)
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            try
            {
                using var stream = new FileStream(
                    FilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);

                return JsonSerializer.Deserialize<WindowPlacementState>(
                    stream,
                    SerializerOptions);
            }
            catch (JsonException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
        }
    }

    public void Save(WindowPlacementState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!WindowPlacementPolicy.IsValid(state))
        {
            throw new ArgumentException("Window placement state is invalid.", nameof(state));
        }

        lock (_gate)
        {
            var directory = Path.GetDirectoryName(FilePath)
                ?? throw new InvalidOperationException(
                    "The window placement path has no parent directory.");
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
                    JsonSerializer.Serialize(stream, state, SerializerOptions);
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
