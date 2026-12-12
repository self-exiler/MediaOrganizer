using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Core.Patterns;


public static class PatternEngine
{
    private static readonly TimeZoneInfo LocalTz = TimeZoneInfo.Local;

    
    private static readonly Regex TimestampRegex = new(@"\d{10,}", RegexOptions.Compiled, TimeSpan.FromSeconds(1));
    private static readonly Regex YearRegex = new(@"19[7-9]\d|20\d\d|21\d\d", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    
    private static readonly ConcurrentDictionary<string, Regex?> RegexCache = new();

    private static Regex? GetCachedRegex(string pattern)
        => RegexCache.GetOrAdd(pattern, p =>
        {
            try { return new Regex(p, RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)); }
            catch { return null; }
        });

    
    
    
    private static Regex? NewRegex(string pattern)
    {
        try { return new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)); }
        catch { return null; }
    }

    
    public static bool ContainsLikelyDate(string fileName, bool hasTimestampPattern)
    {
        
        if (hasTimestampPattern && TimestampRegex.IsMatch(fileName))
            return true;
        
        
        foreach (var m in YearRegex.EnumerateMatches(fileName))
        {
            if (int.TryParse(fileName.Substring(m.Index, m.Length), out var y) && y >= 1970 && y <= 2100) return true;
        }
        return false;
    }

    
    public static DateTimeOffset? TryExtract(string fileName, PatternDefinition pattern, bool cache = true)
    {
        if (!pattern.Enabled || string.IsNullOrEmpty(pattern.Pattern)) return null;

        var regex = cache ? GetCachedRegex(pattern.Pattern) : NewRegex(pattern.Pattern);
        if (regex is null) return null;

        Match m;
        try
        {
            m = regex.Match(fileName);
        }
        catch (RegexMatchTimeoutException)
        {
            
            return null;
        }
        if (!m.Success) return null;

        var mapping = pattern.GroupMapping ?? new Dictionary<string, int>();
        var ignored = pattern.IgnoredGroups ?? [];

        
        if (mapping.TryGetValue("timestamp", out var tsGroup) && !ignored.Contains(tsGroup) && m.Groups[tsGroup].Success)
        {
            var digits = m.Groups[tsGroup].Value;
            if (pattern.TimestampLength is int len && digits.Length > len)
                digits = digits[..len];
            return TimestampToDate(digits, pattern.TimestampLength);
        }

        
        int Group(string key, int @default = 0)
        {
            if (!mapping.TryGetValue(key, out var idx)) return @default;
            if (ignored.Contains(idx)) return @default;
            var g = m.Groups[idx];
            return g.Success && int.TryParse(g.Value, out var v) ? v : @default;
        }

        var year = Group("year", -1);
        if (year < 1) return null;
        
        
        if (year is < 1970 or > 2100) return null;
        var month = Group("month", 1);
        var day = Group("day", 1);
        var hour = Group("hour");
        var minute = Group("minute");
        var second = Group("second");

        try
        {
            var dt = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
            return new DateTimeOffset(dt, LocalTz.GetUtcOffset(dt));
        }
        catch
        {
            return null; 
        }
    }

    private static DateTimeOffset? TimestampToDate(string digits, int? length)
    {
        if (!long.TryParse(digits, out var ts)) return null;
        try
        {
            return length switch
            {
                13 => DateTimeOffset.FromUnixTimeMilliseconds(ts),
                16 => DateTimeOffset.FromUnixTimeMilliseconds(ts / 1000), 
                _ => DateTimeOffset.FromUnixTimeSeconds(ts)               
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
