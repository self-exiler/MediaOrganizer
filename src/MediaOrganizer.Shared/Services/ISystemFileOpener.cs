namespace MediaOrganizer.Shared.Services;





public interface ISystemFileOpener
{
    Task OpenAsync(string identifier);
}
