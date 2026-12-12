namespace MediaOrganizer.Shared.Services;


public enum QrScanSource
{
    
    Camera,

    
    Gallery
}



public interface IQrScanner
{
    Task<string?> ScanAsync(QrScanSource source);
}
