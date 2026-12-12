namespace MediaOrganizer.Shared.Services;





public interface IFileSaver
{
    
    Task SaveTextAsync(string suggestedName, string content);

    
    Task ShareTextAsync(string title, string content);
}
