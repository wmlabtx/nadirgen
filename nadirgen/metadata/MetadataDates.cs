using System.Globalization;
using System.Text.RegularExpressions;

namespace nadirgen.metadata;

internal enum DateKind
{
    Edit,
    Gps,
    FileSystem
}

internal sealed partial class MetadataDates
{
    private const int MinYear = 1990; // earlier values are unset clocks, such as 1970 or 1980

    private readonly record struct Entry(DateKind Kind, DateTime Wall, TimeSpan? Offset)
    {
        // without a time zone the time is taken as UTC
        public DateTime Utc => DateTime.SpecifyKind(Wall - (Offset ?? TimeSpan.Zero), DateTimeKind.Utc);
    }

    private readonly List<Entry> _dates = [];

    [GeneratedRegex(@"^(?<y>\d{4})(?<s>[-:/.])(?<mo>\d{1,2})\k<s>(?<d>\d{1,2})(?:(?:T|\s+|:)(?<h>\d{1,2})[:.](?<mi>\d{2})(?:[:.](?<sec>\d{2})(?:\.\d+)?)?\s*(?<zone>Z|[+\-]\d{2}:?\d{2})?)?", RegexOptions.CultureInvariant)]
    private static partial Regex SeparatedDate();

    [GeneratedRegex(@"^(?<y>\d{4})(?<mo>\d{2})(?<d>\d{2})(?:T?(?<h>\d{2})(?<mi>\d{2})(?<sec>\d{2})?(?<zone>Z|[+\-]\d{4})?)?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CompactDate();

    [GeneratedRegex(@"(?<!\d)\d{4}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex Year();

    public void Add(DateKind kind, string? text, string? zone = null)
    {
        if (TryParse(text, out var wall, out var offset)) {
            Add(kind, wall, offset ?? ParseZone(zone));
        }
    }

    public void Add(DateKind kind, DateTime wall, TimeSpan? offset = null)
    {
        var entry = new Entry(kind, wall, offset);
        if (wall.Year >= MinYear - 1 && wall.Year < 9999 &&
            entry.Utc.Year >= MinYear && entry.Utc <= DateTime.UtcNow.AddDays(2)) {
            _dates.Add(entry);
        }
    }

    public void AddUnixTime(DateKind kind, long seconds, TimeSpan? offset = null)
    {
        if (seconds > 0 && seconds < uint.MaxValue) {
            Add(kind, DateTime.UnixEpoch.AddSeconds(seconds), offset);
        }
    }

    public DateTime? Latest()
    {
        // The same moment is often written twice, with a time zone and without. The copy without it
        // would be read as UTC and could look hours later, so it is dropped.
        var zoned = _dates.Where(d => d.Offset != null).Select(d => d.Wall).ToHashSet();

        foreach (var kind in (ReadOnlySpan<DateKind>)[DateKind.Edit, DateKind.Gps, DateKind.FileSystem]) {
            var values = _dates
                .Where(d => d.Kind == kind && (d.Offset != null || !zoned.Contains(d.Wall)))
                .Select(d => d.Utc)
                .ToList();
            if (values.Count > 0) {
                return values.Max();
            }
        }

        return null;
    }

    public static string? ZoneFromGps(string? local, string gps)
    {
        if (!TryParse(local, out var wall, out var offset) || offset != null || !TryParse(gps, out var utc, out _) ||
            wall.Year < MinYear || utc.Year < MinYear) {
            return null;
        }

        // zones are multiples of 15 minutes; the rest is the age of the GPS fix and the error of the clock
        double minutes = (wall - utc).TotalMinutes;
        double zone = Math.Round(minutes / 15) * 15;
        if (zone is < -12 * 60 or > 14 * 60 || Math.Abs(minutes - zone) > 3) {
            return null;
        }

        var span = TimeSpan.FromMinutes(Math.Abs(zone));
        return $"{(zone < 0 ? '-' : '+')}{span.Hours:D2}:{span.Minutes:D2}";
    }

    private static TimeSpan? ParseZone(string? zone)
    {
        zone = zone?.Trim('\0', ' ');
        if (zone is "Z") {
            return TimeSpan.Zero;
        }

        if (zone is not { Length: 5 or 6 } || zone[0] is not ('+' or '-') ||
            !int.TryParse(zone.AsSpan(1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int hours) ||
            !int.TryParse(zone.AsSpan(zone.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) ||
            hours > 14 || minutes > 59) {
            return null;
        }

        var offset = new TimeSpan(hours, minutes, 0);
        return zone[0] == '-' ? -offset : offset;
    }

    private static bool TryParse(string? text, out DateTime wall, out TimeSpan? offset)
    {
        wall = default;
        offset = null;
        if (string.IsNullOrWhiteSpace(text)) {
            return false;
        }

        text = text.Trim('\0', ' ', '\t', '\r', '\n');
        var match = SeparatedDate().Match(text);
        if (!match.Success) {
            match = CompactDate().Match(text);
        }

        if (match.Success) {
            int Part(string group) => match.Groups[group].Success
                ? int.Parse(match.Groups[group].ValueSpan, CultureInfo.InvariantCulture)
                : 0;

            int year = Part("y"), month = Part("mo"), day = Part("d");
            int hour = Part("h"), minute = Part("mi"), second = Part("sec");
            if (year < 1 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) {
                return false;
            }

            if (hour > 23 || minute > 59 || second > 59) {
                hour = minute = second = 0;
            }

            wall = new DateTime(year, month, day, hour, minute, second);
            offset = ParseZone(match.Groups["zone"].Value);
            return true;
        }

        if (Year().IsMatch(text) &&
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var parsed)) {
            wall = parsed.DateTime;
            offset = parsed.Offset;
            return true;
        }

        return false;
    }
}
