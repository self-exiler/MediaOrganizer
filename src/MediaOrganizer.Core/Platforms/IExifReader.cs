namespace MediaOrganizer.Core.Platforms;





public interface IExifReader
{
    
    DateTimeOffset? ReadImageExif(Stream stream);
}
