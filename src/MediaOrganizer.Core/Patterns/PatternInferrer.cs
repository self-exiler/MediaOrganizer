using System.Text;
using System.Text.RegularExpressions;
using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Core.Patterns;


public enum MarkRole { None, Year, Month, Day, Hour, Minute, Second, Timestamp, Ignore, Required }


public sealed record CharCell(char Char, MarkRole Role);







public static class PatternInferrer
{
    
    public static PatternDefinition? Infer(string regex, IReadOnlyList<string> samples)
    {
        try
        {
            var probe = new PatternDefinition
            {
                Name = "__test__",
                Pattern = regex,
                Enabled = true,
                GroupMapping = new Dictionary<string, int>()
            };

            var sample = samples.FirstOrDefault() ?? "";
            var m = Regex.Match(sample, regex, RegexOptions.CultureInvariant);
            if (!m.Success) return probe; 

            var map = new Dictionary<string, int>();
            
            
            var whitelist = new HashSet<string>(StringComparer.Ordinal)
                { "year", "month", "day", "hour", "minute", "second", "timestamp" };
            for (var i = 1; i < m.Groups.Count; i++)
            {
                var name = m.Groups[i].Name;
                if (!string.IsNullOrEmpty(name) && whitelist.Contains(name))
                    map[name] = i;
            }

            if (map.Count == 0)
            {
                
                var n = m.Groups.Count - 1;
                if (n == 1 && long.TryParse(m.Groups[1].Value, out var ts))
                {
                    var len = m.Groups[1].Value.Length;
                    if (len is 10 or 13 or 16)
                    {
                        map["timestamp"] = 1;
                        probe.TimestampLength = len;
                    }
                }
                else if (n >= 3)
                {
                    map["year"] = 1; map["month"] = 2; map["day"] = 3;
                    if (n >= 6) { map["hour"] = 4; map["minute"] = 5; map["second"] = 6; }
                }
            }

            probe.GroupMapping = map;
            
            if (map.TryGetValue("timestamp", out var tsIdx) && m.Groups[tsIdx].Success)
            {
                var len = m.Groups[tsIdx].Value.Length;
                if (len is 10 or 13 or 16) probe.TimestampLength = len;
            }
            return probe;
        }
        catch
        {
            return null; 
        }
    }

    
    public static IReadOnlyList<CharCell> ToCharCells(string fileName)
        => fileName.Select(c => new CharCell(c, MarkRole.None)).ToArray();

    
    
    
    
    
    
    
    
    public static PatternDefinition? GenerateFromMarks(string fileName, IReadOnlyList<CharCell> cells)
    {
        if (cells.Count == 0) return null;

        
        var segments = new List<(int Start, int End, MarkRole Role)>();
        var i = 0;
        while (i < cells.Count)
        {
            if (cells[i].Role == MarkRole.None) { i++; continue; }
            var role = cells[i].Role;
            var start = i;
            while (i < cells.Count && cells[i].Role == role) i++;
            segments.Add((start, i, role));
        }

        if (segments.Count == 0) return null;

        var sb = new StringBuilder();
        sb.Append('^');

        var map = new Dictionary<string, int>();
        var ignored = new List<int>();
        var group = 0;
        var currentPos = 0;

        foreach (var (start, end, role) in segments)
        {
            
            if (start > currentPos)
                sb.Append("(?:.*)");

            var segment = new string(cells.Skip(start).Take(end - start).Select(c => c.Char).ToArray());
            group++;

            if (role == MarkRole.Ignore)
            {
                ignored.Add(group);
                sb.Append("(.*)");
            }
            else if (role == MarkRole.Required)
            {
                sb.Append($"({Regex.Escape(segment)})");
            }
            else if (role == MarkRole.Timestamp)
            {
                sb.Append($"(\\d{{{segment.Length}}})");
                map["timestamp"] = group;
            }
            else
            {
                sb.Append($"(\\d{{{segment.Length}}})");
                map[RoleKey(role)] = group;
            }

            currentPos = end;
        }

        
        if (currentPos < cells.Count)
            sb.Append("(?:.*)");

        sb.Append('$');

        var pattern = new PatternDefinition
        {
            Name = "__test__",
            Pattern = sb.ToString(),
            Enabled = true,
            GroupMapping = map,
            IgnoredGroups = ignored
        };
        if (map.TryGetValue("timestamp", out _))
            pattern.TimestampLength = cells.Count(c => c.Role == MarkRole.Timestamp);
        return pattern;
    }

    private static string RoleKey(MarkRole role) => role switch
    {
        MarkRole.Year => "year",
        MarkRole.Month => "month",
        MarkRole.Day => "day",
        MarkRole.Hour => "hour",
        MarkRole.Minute => "minute",
        MarkRole.Second => "second",
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    
    
    
    
    
    
    
    
    public static string GenerateVariantRegex(IReadOnlyList<string> samples)
    {
        if (samples.Count == 0) return "";
        if (samples.Count == 1)
        {
            
            return Regex.Escape(samples[0]);
        }

        var minLen = samples.Min(s => s.Length);
        var n = samples.Count;

        bool AllDigit(int p) { for (int i = 0; i < n; i++) if (!char.IsDigit(samples[i][p])) return false; return true; }
        bool AllSame(int p) { char c = samples[0][p]; for (int i = 1; i < n; i++) if (samples[i][p] != c) return false; return true; }

        
        
        var parts = new List<(bool IsDigitRun, int Len, string Lit)>();

        
        void FoldLiteralRun(int p0, int end)
        {
            while (p0 < end)
            {
                char c = samples[0][p0];
                int r0 = p0;
                while (r0 < end && samples[0][r0] == c) r0++;
                int len = r0 - p0;
                parts.Add((false, 0, len > 1 ? Regex.Escape(c.ToString()) + "{" + len + "}" : Regex.Escape(c.ToString())));
                p0 = r0;
            }
        }

        int pos = 0;
        while (pos < minLen)
        {
            if (AllDigit(pos))
            {
                
                int end = pos;
                while (end < minLen && AllDigit(end)) end++;

                bool variable = false;
                for (int p = pos; p < end; p++) if (!AllSame(p)) { variable = true; break; }

                if (variable)
                {
                    parts.Add((true, end - pos, ""));
                }
                else
                {
                    
                    FoldLiteralRun(pos, end);
                }
                pos = end;
            }
            else if (AllSame(pos))
            {
                
                int r = pos;
                while (r < minLen && AllSame(r) && !AllDigit(r)) r++;
                FoldLiteralRun(pos, r);
                pos = r;
            }
            else
            {
                
                int r = pos;
                while (r < minLen && !AllDigit(r) && !AllSame(r)) r++;
                parts.Add((false, 0, new string('.', r - pos)));
                pos = r;
            }
        }

        var digitLens = parts.Where(p => p.IsDigitRun).Select(p => p.Len).ToArray();
        var frags = DigitFragments(digitLens);

        var sb = new StringBuilder();
        int di = 0;
        foreach (var part in parts)
            sb.Append(part.IsDigitRun ? frags[di++] : part.Lit);
        return sb.ToString();
    }

    
    private static IReadOnlyList<string> DigitFragments(IReadOnlyList<int> lens)
    {
        
        var seq = DateFieldNames(lens);
        if (seq is not null && seq.Length == lens.Count)
            return lens.Select((len, i) => Named(len, seq[i])).ToArray();

        
        var frags = new List<string>();
        foreach (var len in lens)
        {
            if (len == 8) frags.Add("(?<year>\\d{4})(?<month>\\d{2})(?<day>\\d{2})");               
            else if (len == 14) frags.Add("(?<year>\\d{4})(?<month>\\d{2})(?<day>\\d{2})(?<hour>\\d{2})(?<minute>\\d{2})(?<second>\\d{2})"); 
            else if (len == 6) frags.Add("(?<hour>\\d{2})(?<minute>\\d{2})(?<second>\\d{2})");     
            else frags.Add(Named(len, SingleField(len)));
        }
        return frags;
    }

    private static string[]? DateFieldNames(IReadOnlyList<int> lens)
    {
        if (lens.SequenceEqual([4, 2, 2])) return ["year", "month", "day"];
        if (lens.SequenceEqual([4, 2, 2, 2, 2, 2])) return ["year", "month", "day", "hour", "minute", "second"];
        if (lens.SequenceEqual([2, 2, 2])) return ["month", "day", "hour"];
        if (lens.SequenceEqual([1, 2])) return ["year", "month"];
        return null;
    }

    
    private static string? SingleField(int len) => len switch
    {
        4 => "year",
        10 or 13 or 16 => "timestamp",
        _ => null
    };

    private static string Named(int len, string? name)
        => name is null ? $"(\\d{{{len}}})" : $"(?<{name}>\\d{{{len}}})";
}
