using DesktopPet.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace DesktopPet.Infrastructure.Runtime;

public sealed class RuntimeHost : IDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private bool _disposed;

    internal RuntimeHost(
        IConfiguration configuration,
        DesktopPetOptions settings,
        ILogger logger,
        ServiceProvider serviceProvider)
    {
        Configuration = configuration;
        Settings = settings;
        Logger = logger;
        _serviceProvider = serviceProvider;
    }

    public IConfiguration Configuration { get; }

    public DesktopPetOptions Settings { get; }

    public ILogger Logger { get; }

    public IServiceProvider Services => _serviceProvider;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Logger.Information("DesktopPet runtime host stopped.");
        _serviceProvider.Dispose();

        if (Logger is IDisposable disposableLogger)
        {
            disposableLogger.Dispose();
        }
    }
}

