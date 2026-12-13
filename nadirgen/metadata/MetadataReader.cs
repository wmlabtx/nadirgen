using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace nadirgen.metadata;

internal sealed class MetadataInfo
{
    public MetadataDates Dates { get; } = new();
    public int ExifTags { get; set; }
    public int MakerNoteTags { get; set; }
    public int IptcDataSets { get; set; }
    public int IccTags { get; set; }
    public long XmpBytes { get; set; }
    public int TextEntries { get; set; }
    public int OtherBlocks { get; set; }
}

internal static partial class MetadataReader
{
    private const int MaxInflatedBytes = 16 * 1024 * 1024;

    public static MetadataInfo Read(ReadOnlySpan<byte> data)
    {
        var info = new MetadataInfo();
        try {
            if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8])) {
                ReadJpeg(data, info);
            }
            else if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) {
                ReadPng(data, info);
            }
            else if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8)) {
                ReadGif(data, info);
            }
            else if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8)) {
                ReadWebp(data, info);
            }
            else if (IsHeif(data)) {
                ReadHeif(data, info);
            }
        }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or OverflowException or InvalidDataException) {
        }

        return info;
    }

    #region JPEG

    private sealed class JpegParts
    {
        public MemoryStream Photoshop { get; } = new();
        public SortedDictionary<int, byte[]> Icc { get; } = [];
        public Dictionary<string, SortedDictionary<uint, byte[]>> ExtendedXmp { get; } = [];
        public MemoryStream Flir { get; } = new();
        public HashSet<string> Other { get; } = [];
    }

    private static void ReadJpeg(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        var parts = new JpegParts();
        int pos = 2;
        while (pos + 2 <= data.Length) {
            if (data[pos] != 0xFF) {
                pos++;
                continue;
            }

            byte marker = data[pos + 1];
            if (marker == 0xFF) {
                pos++;
                continue;
            }

            pos += 2;
            if (marker is 0x00 or 0x01 or (>= 0xD0 and <= 0xD8)) {
                continue;
            }

            if (marker == 0xD9) {
                ReadJpegTrailer(data[pos..], info);
                break;
            }

            if (pos + 2 > data.Length) {
                break;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(data[pos..]);
            if (length < 2 || pos + length > data.Length) {
                break;
            }

            var segment = data.Slice(pos + 2, length - 2);
            pos += length;

            if (marker == 0xFE) {
                info.TextEntries++;
            }
            else if (marker is >= 0xE0 and <= 0xEF) {
                ReadJpegApp(marker, segment, info, parts);
            }
            else if (marker == 0xDA) {
                pos = SkipScan(data, pos);
            }
        }

        if (parts.Photoshop.Length > 0) {
            ReadPhotoshop(parts.Photoshop.ToArray(), info);
        }

        if (parts.Icc.Count > 0) {
            ReadIcc(Concat(parts.Icc.Values), info);
        }

        foreach (var chunks in parts.ExtendedXmp.Values) {
            ReadXmp(Concat(chunks.Values), info);
        }

        if (parts.Flir.Length > 0) {
            ReadFlir(parts.Flir.ToArray(), info);
        }

        info.OtherBlocks += parts.Other.Count;
    }

    private static int SkipScan(ReadOnlySpan<byte> data, int pos)
    {
        while (pos + 1 < data.Length) {
            int found = data[pos..].IndexOf((byte)0xFF);
            if (found < 0 || pos + found + 1 >= data.Length) {
                break;
            }

            pos += found;
            byte next = data[pos + 1];
            if (next != 0x00 && next != 0xFF && next is < 0xD0 or > 0xD7) {
                return pos;
            }

            pos++;
        }

        return data.Length;
    }

    private static void ReadJpegApp(byte marker, ReadOnlySpan<byte> segment, MetadataInfo info, JpegParts parts)
    {
        if (marker == 0xE1) {
            if (segment.StartsWith("Exif\0"u8) && segment.Length > 6) {
                ReadTiff(segment[6..], info);
                return;
            }

            if (segment.StartsWith(XmpHeader)) {
                ReadXmp(segment[XmpHeader.Length..], info);
                return;
            }

            if (segment.StartsWith(XmpExtensionHeader)) {
                var body = segment[XmpExtensionHeader.Length..];
                if (body.Length > 40) {
                    var guid = Encoding.ASCII.GetString(body[..32]);
                    if (!parts.ExtendedXmp.TryGetValue(guid, out var chunks)) {
                        parts.ExtendedXmp[guid] = chunks = [];
                    }

                    chunks[BinaryPrimitives.ReadUInt32BigEndian(body[36..])] = body[40..].ToArray();
                }

                return;
            }

            if (segment.StartsWith("FLIR\0"u8) && segment.Length > 8) {
                parts.Flir.Write(segment[8..]);
                parts.Other.Add("FLIR");
                return;
            }

            if (segment.StartsWith("QVCI\0"u8) && segment.Length >= 0x4D + 19) {
                info.Dates.Add(DateKind.Edit, Encoding.ASCII.GetString(segment.Slice(0x4D, 19)).Replace('.', ':'));
            }
        }
        else if (marker == 0xE2 && segment.StartsWith("ICC_PROFILE\0"u8) && segment.Length > 14) {
            parts.Icc[segment[12]] = segment[14..].ToArray();
            return;
        }
        else if (marker == 0xED && segment.StartsWith("Photoshop 3.0\0"u8)) {
            parts.Photoshop.Write(segment[14..]);
            return;
        }
        else if (marker == 0xE0 && (segment.StartsWith("JFIF\0"u8) || segment.StartsWith("JFXX\0"u8))) {
            return;
        }
        else if (marker == 0xE0 && segment.Length > 14 && segment[6..].StartsWith("HEAPJPGM"u8)) {
            ReadCiff(segment, info);
        }
        else if (marker == 0xEE && segment.StartsWith("Adobe"u8)) {
            return;
        }
        else if (marker == 0xEC && !segment.StartsWith("Ducky"u8)) {
            ReadPictureInfo(segment, info);
        }

        parts.Other.Add(SegmentName(marker, segment));
    }

    private static string SegmentName(byte marker, ReadOnlySpan<byte> segment)
    {
        int length = 0;
        while (length < segment.Length && length < 16 && segment[length] is >= 0x20 and < 0x7F) {
            length++;
        }

        return length >= 3 ? $"{marker:X2}{Encoding.ASCII.GetString(segment[..length])}" : $"{marker:X2}";
    }

    #endregion

    #region PNG

    private static void ReadPng(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        int pos = 8;
        while (pos + 8 <= data.Length) {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data[pos..]);
            var type = data.Slice(pos + 4, 4);
            if (length > data.Length - pos - 8) {
                break;
            }

            var chunk = data.Slice(pos + 8, (int)length);
            if (type.SequenceEqual("IEND"u8)) {
                break;
            }

            if (type.SequenceEqual("eXIf"u8)) {
                ReadExif(chunk, info);
            }
            else if (type.SequenceEqual("tEXt"u8) || type.SequenceEqual("zTXt"u8) || type.SequenceEqual("iTXt"u8)) {
                ReadPngText(type[0], chunk, info);
            }
            else if (type.SequenceEqual("iCCP"u8)) {
                int end = chunk.IndexOf((byte)0);
                if (end >= 0 && end + 2 <= chunk.Length) {
                    ReadIcc(Inflate(chunk[(end + 2)..]), info);
                }
            }
            else if (type.SequenceEqual("tIME"u8) && chunk.Length >= 7) {
                info.Dates.Add(DateKind.Edit,
                    $"{BinaryPrimitives.ReadUInt16BigEndian(chunk):D4}:{chunk[2]:D2}:{chunk[3]:D2} {chunk[4]:D2}:{chunk[5]:D2}:{chunk[6]:D2}", "Z"); // UTC by the PNG specification
            }
            else if (type.SequenceEqual("caBX"u8)) {
                info.OtherBlocks++;
            }

            pos += 12 + (int)length;
        }
    }

    private static void ReadPngText(byte kind, ReadOnlySpan<byte> chunk, MetadataInfo info)
    {
        int end = chunk.IndexOf((byte)0);
        if (end <= 0) {
            return;
        }

        var keyword = Encoding.Latin1.GetString(chunk[..end]);
        var rest = chunk[(end + 1)..];
        byte[] value;
        if (kind == (byte)'t') {
            value = rest.ToArray();
        }
        else if (kind == (byte)'z') {
            value = rest.Length > 1 ? Inflate(rest[1..]) : [];
        }
        else {
            if (rest.Length < 2) {
                return;
            }

            bool compressed = rest[0] != 0;
            rest = rest[2..];
            for (int i = 0; i < 2; i++) {
                int zero = rest.IndexOf((byte)0);
                if (zero < 0) {
                    return;
                }

                rest = rest[(zero + 1)..];
            }

            value = compressed ? Inflate(rest) : rest.ToArray();
        }

        if (keyword == "XML:com.adobe.xmp") {
            ReadXmp(value, info);
        }
        else if (keyword.StartsWith("Raw profile type ", StringComparison.Ordinal)) {
            ReadRawProfile(keyword["Raw profile type ".Length..], value, info);
        }
        else {
            info.TextEntries++;
            switch (keyword.ToLowerInvariant()) {
                case "creation time" or "create-date":
                    info.Dates.Add(DateKind.Edit, Encoding.UTF8.GetString(value));
                    break;
                // ImageMagick copies these from the file system, so they do not tell when the picture was edited
                case "date:create" or "date:modify" or "modify-date":
                    info.Dates.Add(DateKind.FileSystem, Encoding.UTF8.GetString(value));
                    break;
            }
        }
    }

    private static void ReadRawProfile(string type, byte[] value, MetadataInfo info)
    {
        var lines = Encoding.ASCII.GetString(value).Split('\n', 4);
        if (lines.Length < 4) {
            return;
        }

        var hex = string.Concat(lines[3].Where(char.IsAsciiHexDigit));
        ReadOnlySpan<byte> profile = Convert.FromHexString(hex.AsSpan(0, hex.Length & ~1));

        if (profile.StartsWith("Exif\0"u8) && profile.Length > 6) {
            ReadTiff(profile[6..], info);
        }
        else if (profile.StartsWith(XmpHeader)) {
            ReadXmp(profile[XmpHeader.Length..], info);
        }
        else if (profile.StartsWith("Photoshop 3.0\0"u8)) {
            ReadPhotoshop(profile[14..], info);
        }
        else if (profile.StartsWith("8BIM"u8)) {
            ReadPhotoshop(profile, info);
        }
        else {
            switch (type.ToLowerInvariant()) {
                case "exif" or "app1":
                    ReadExif(profile, info);
                    break;
                case "iptc" or "8bim":
                    ReadIptc(profile, info);
                    break;
                case "xmp":
                    ReadXmp(profile, info);
                    break;
                case "icc" or "icm":
                    ReadIcc(profile, info);
                    break;
                default:
                    info.OtherBlocks++;
                    break;
            }
        }
    }

    #endregion

    #region GIF

    private static void ReadGif(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        if (data.Length < 13) {
            return;
        }

        int pos = 13 + ColorTableSize(data[10]);
        while (pos < data.Length) {
            byte block = data[pos++];
            if (block == 0x2C) {
                if (pos + 9 > data.Length) {
                    break;
                }

                pos += 9 + ColorTableSize(data[pos + 8]) + 1;
                pos = SkipSubBlocks(data, pos);
            }
            else if (block == 0x21 && pos < data.Length) {
                byte label = data[pos++];
                if (label == 0xFE) {
                    info.TextEntries++;
                }
                else if (label == 0xFF && pos + 12 <= data.Length && data[pos] == 11) {
                    var application = data.Slice(pos + 1, 11);
                    int start = pos + 12;
                    if (application.SequenceEqual("XMP DataXMP"u8)) {
                        // XMP is not split into sub-blocks: a 258-byte "magic" trailer makes skipping work
                        int end = SkipSubBlocks(data, start);
                        int length = end - start - 258;
                        if (length > 0) {
                            ReadXmp(data.Slice(start, length), info);
                        }
                    }
                    else if (application.SequenceEqual("ICCRGBG1012"u8)) {
                        ReadIcc(JoinSubBlocks(data, start), info);
                    }
                }

                pos = SkipSubBlocks(data, pos);
            }
            else {
                break;
            }
        }
    }

    private static int ColorTableSize(byte flags) => (flags & 0x80) != 0 ? 3 << ((flags & 7) + 1) : 0;

    private static int SkipSubBlocks(ReadOnlySpan<byte> data, int pos)
    {
        while (pos < data.Length) {
            int length = data[pos++];
            if (length == 0) {
                break;
            }

            pos += length;
        }

        return Math.Min(pos, data.Length);
    }

    private static byte[] JoinSubBlocks(ReadOnlySpan<byte> data, int pos)
    {
        var result = new MemoryStream();
        while (pos < data.Length && data[pos] != 0) {
            int length = Math.Min(data[pos], data.Length - pos - 1);
            result.Write(data.Slice(pos + 1, length));
            pos += 1 + length;
        }

        return result.ToArray();
    }

    #endregion

    #region WebP

    private static void ReadWebp(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        int pos = 12;
        while (pos + 8 <= data.Length) {
            var type = data.Slice(pos, 4);
            uint declared = BinaryPrimitives.ReadUInt32LittleEndian(data[(pos + 4)..]);
            int length = (int)Math.Min(declared, (uint)(data.Length - pos - 8));
            var chunk = data.Slice(pos + 8, length);

            if (type.SequenceEqual("EXIF"u8)) {
                ReadExif(chunk, info);
            }
            else if (type.SequenceEqual("XMP "u8) || type.SequenceEqual("XMP\0"u8)) {
                ReadXmp(chunk, info);
            }
            else if (type.SequenceEqual("ICCP"u8)) {
                ReadIcc(chunk, info);
            }
            else if (type.SequenceEqual("LIST"u8) && chunk.StartsWith("INFO"u8)) {
                ReadRiffInfo(chunk[4..], info);
            }

            pos += 8 + length + (length & 1);
        }
    }

    private static void ReadRiffInfo(ReadOnlySpan<byte> list, MetadataInfo info)
    {
        int pos = 0;
        while (pos + 8 <= list.Length) {
            uint declared = BinaryPrimitives.ReadUInt32LittleEndian(list[(pos + 4)..]);
            int length = (int)Math.Min(declared, (uint)(list.Length - pos - 8));
            if (list.Slice(pos, 4).SequenceEqual("ICRD"u8)) {
                info.Dates.Add(DateKind.Edit, Encoding.UTF8.GetString(list.Slice(pos + 8, length)));
            }

            info.TextEntries++;
            pos += 8 + length + (length & 1);
        }
    }

    #endregion

    private static byte[] Inflate(ReadOnlySpan<byte> compressed)
    {
        using var zlib = new ZLibStream(new MemoryStream(compressed.ToArray()), CompressionMode.Decompress);
        var result = new MemoryStream();
        var buffer = new byte[8192];
        try {
            int read;
            while (result.Length < MaxInflatedBytes && (read = zlib.Read(buffer, 0, buffer.Length)) > 0) {
                result.Write(buffer, 0, read);
            }
        }
        catch (Exception e) when (e is InvalidDataException or IOException) {
            // zlib reports some damage as ZLibException, an IOException; keep what was decompressed
        }

        return result.ToArray();
    }

    private static byte[] Concat(IEnumerable<byte[]> chunks)
    {
        var result = new MemoryStream();
        foreach (var chunk in chunks) {
            result.Write(chunk);
        }

        return result.ToArray();
    }
}
