namespace MediaOrganizer.Shared.Services;


public interface IConfirmDialog
{
    Task<bool> ConfirmAsync(string title, string message);
}
