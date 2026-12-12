namespace MediaOrganizer.Core.Extraction;





public static class ExifDateParser
{
    
    public static bool TryParse(string value, out DateTime dt)
    {
        value = value.Trim();
        return DateTime.TryParseExact(value, "yyyy:MM:dd HH:mm:ss",
                   System.Globalization.CultureInfo.InvariantCulture,
                   System.Globalization.DateTimeStyles.None, out dt)
               || DateTime.TryParseExact(value, "yyyy:MM:dd",
                   System.Globalization.CultureInfo.InvariantCulture,
                   System.Globalization.DateTimeStyles.None, out dt);
    }
}
