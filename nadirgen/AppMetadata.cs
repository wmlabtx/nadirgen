using nadirgen.metadata;

namespace nadirgen;

public static class AppMetadata
{
    private const int MaxMetaLength = 30;

    public static void GetMetadata(ReadOnlySpan<byte> data, out DateTime? dateLatest, out string? meta)
    {
        var info = MetadataReader.Read(data);
        dateLatest = info.Dates.Latest();
        meta = Format(info);
    }

    private static string? Format(MetadataInfo info)
    {
        // E: EXIF tags, M: MakerNote, P: IPTC, C: ICC, X: XMP bytes, T: text, O: other blocks
        ReadOnlySpan<(char Key, long Value)> items = [
            ('E', info.ExifTags),
            ('M', info.MakerNoteTags),
            ('P', info.IptcDataSets),
            ('C', info.IccTags),
            ('X', info.XmpBytes),
            ('T', info.TextEntries),
            ('O', info.OtherBlocks)
        ];

        var result = string.Empty;
        foreach (var (key, value) in items) {
            if (value == 0) {
                continue;
            }

            var next = result.Length == 0 ? $"{key}:{value}" : $"{result} {key}:{value}";
            if (next.Length > MaxMetaLength) {
                break;
            }

            result = next;
        }

        return result.Length == 0 ? null : result;
    }
}
