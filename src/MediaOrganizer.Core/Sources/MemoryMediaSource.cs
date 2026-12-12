namespace MediaOrganizer.Core.Sources;


public sealed class MemoryMediaSource(string name, byte[] bytes) : IMediaSource
{
    private readonly string _name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("名称不能为空", nameof(name)) : name;
    private readonly byte[] _bytes = bytes ?? throw new ArgumentNullException(nameof(bytes));

    public string Identifier => _name;
    public string DisplayName => _name;
    public long Length => _bytes.Length;
    public DateTimeOffset? ModifiedTime { get; } = DateTimeOffset.UtcNow;

    public Stream OpenRead() => new MemoryStream(_bytes, writable: false);

    public void Delete() {  }
}
