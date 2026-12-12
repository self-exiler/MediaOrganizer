namespace MediaOrganizer.Shared.Services;





public interface IFolderPicker
{
    
    Task<string?> PickFolderAsync();
}
