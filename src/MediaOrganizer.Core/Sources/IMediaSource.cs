namespace MediaOrganizer.Core.Sources;





public interface IMediaSource
{
    
    string Identifier { get; }

    
    string DisplayName { get; }

    long Length { get; }

    
    DateTimeOffset? ModifiedTime { get; }

    
    Stream OpenRead();

    
    void Delete();
}
