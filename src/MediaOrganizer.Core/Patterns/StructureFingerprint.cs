namespace MediaOrganizer.Core.Patterns;


public static class StructureFingerprint
{
    public static string Compute(string fileName)
        => string.Concat(fileName.Select(Classify));

    private static char Classify(char c) =>
        c is >= '0' and <= '9' ? 'D' :
        char.IsLetter(c) ? 'L' : 'S';
}
