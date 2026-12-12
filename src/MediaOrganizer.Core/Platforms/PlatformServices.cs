using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Core.Platforms;


public sealed class PlatformServices
{
    public static PlatformServices Current { get; set; } = new();

    public ICredentialCrypto? Credentials { get; init; }
    public Func<string, IFileStorage> CreateLocalStorage { get; init; } = path => new LocalFileStorage(path);
    public Action<string>? LogSink { get; init; }

    
    public Func<NetworkProfile, Task<bool>> EnsureNetworkAccessAsync { get; init; } = _ => Task.FromResult(true);

    public void Log(string message) => LogSink?.Invoke(message);
}
