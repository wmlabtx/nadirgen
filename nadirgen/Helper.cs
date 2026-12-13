using System.IO;

namespace nadirgen;

public static class Helper
{
    public static string TimeIntervalToString(TimeSpan ts)
    {
        if (ts.TotalDays >= 2.0)
            return $"{ts.TotalDays:F0} days";

        if (ts.TotalDays >= 1.0)
            return $"{ts.TotalDays:F0} day";

        if (ts.TotalHours >= 2.0)
            return $"{ts.TotalHours:F0} hours";

        if (ts.TotalHours >= 1.0)
            return $"{ts.TotalHours:F0} hour";

        if (ts.TotalMinutes >= 2.0)
            return $"{ts.TotalMinutes:F0} minutes";

        if (ts.TotalMinutes >= 1.0)
            return $"{ts.TotalMinutes:F0} minute";

        return $"{ts.TotalSeconds:F0} seconds";
    }

    public static string SizeToString(long size)
    {
        var str = $"{size} b";
        if (size < 1024)
            return str;

        var kSize = (double)size / 1024;
        str = $"{kSize:F1} Kb";
        if (kSize < 1024) {
            return str;
        }

        kSize /= 1024;
        str = $"{kSize:F4} Mb";
        return str;
    }
}