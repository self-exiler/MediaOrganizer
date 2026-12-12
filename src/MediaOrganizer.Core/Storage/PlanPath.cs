namespace MediaOrganizer.Core.Storage;


internal static class PlanPath
{
    
    public static (string Dir, string Leaf) Split(string relativePath)
    {
        var idx = relativePath.LastIndexOf('/');
        return idx <= 0
            ? ("", relativePath.TrimStart('/'))
            : (relativePath[..idx], relativePath[(idx + 1)..]);
    }
}
