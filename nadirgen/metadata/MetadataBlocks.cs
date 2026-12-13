using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace nadirgen.metadata;

internal static partial class MetadataReader
{
    private static ReadOnlySpan<byte> XmpHeader => "http://ns.adobe.com/xap/1.0/\0"u8;
    private static ReadOnlySpan<byte> XmpExtensionHeader => "http://ns.adobe.com/xmp/extension/\0"u8;

    private static void ReadExif(ReadOnlySpan<byte> data, MetadataInfo info)
        => ReadTiff(data.StartsWith("Exif\0"u8) && data.Length > 6 ? data[6..] : data, info);

    private enum Ifd { Main, Exif, Gps, Interop, Thumbnail }

    private static void ReadTiff(ReadOnlySpan<byte> tiff, MetadataInfo info)
    {
        if (tiff.Length < 8) {
            return;
        }

        bool big = tiff.StartsWith("MM"u8);
        if (!big && !tiff.StartsWith("II"u8)) {
            return;
        }

        var visited = new HashSet<uint>();
        var pending = new Stack<(uint Offset, Ifd Kind)>();
        pending.Push((U32(tiff[4..], big), Ifd.Main));
        string? gpsDate = null;
        string? gpsTime = null;
        string make = string.Empty;
        var dates = new Dictionary<ushort, string>();
        var zones = new Dictionary<ushort, string>();
        int noteStart = 0;
        int noteLength = 0;

        while (pending.TryPop(out var ifd)) {
            if (ifd.Offset < 8 || ifd.Offset > tiff.Length - 2 || !visited.Add(ifd.Offset)) {
                continue;
            }

            int count = U16(tiff[(int)ifd.Offset..], big);

            long next = ifd.Offset + 2 + count * 12L;
            if (ifd.Kind == Ifd.Main && next + 4 <= tiff.Length) {
                pending.Push((U32(tiff[(int)next..], big), Ifd.Thumbnail));
            }

            for (int i = 0; i < count; i++) {
                long entryPos = ifd.Offset + 2 + i * 12L;
                if (entryPos + 12 > tiff.Length) {
                    break;
                }

                var entry = tiff.Slice((int)entryPos, 12);
                ushort tag = U16(entry, big);
                ushort type = U16(entry[2..], big);
                uint items = U32(entry[4..], big);
                int unit = type switch {
                    1 or 2 or 6 or 7 or 129 => 1,
                    3 or 8 => 2,
                    4 or 9 or 11 or 13 => 4,
                    5 or 10 or 12 => 8,
                    _ => 0
                };
                if (unit == 0) {
                    continue;
                }

                long size = (long)items * unit;
                long offset = size <= 4 ? entryPos + 8 : U32(entry[8..], big);
                bool inside = offset + size <= tiff.Length;
                var value = inside ? tiff.Slice((int)offset, (int)size) : default;

                if (ifd.Kind == Ifd.Main && tag == 0x8769) {
                    pending.Push((U32(entry[8..], big), Ifd.Exif));
                    continue;
                }

                if (ifd.Kind == Ifd.Main && tag == 0x8825) {
                    pending.Push((U32(entry[8..], big), Ifd.Gps));
                    continue;
                }

                if (ifd.Kind == Ifd.Exif && tag == 0xA005) {
                    pending.Push((U32(entry[8..], big), Ifd.Interop));
                    continue;
                }

                if (ifd.Kind == Ifd.Exif && tag == 0x927C && inside && size > 4) {
                    noteStart = (int)offset;
                    noteLength = (int)size;
                    continue;
                }

                info.ExifTags++;

                if (ifd.Kind == Ifd.Thumbnail) {
                    continue; // its dates describe the preview, not the picture
                }

                if (ifd.Kind == Ifd.Gps) {
                    if (tag == 0x001D) {
                        gpsDate = Ascii(value);
                    }
                    else if (tag == 0x0007 && type == 5 && value.Length >= 24) {
                        gpsTime = GpsTime(value, big);
                    }
                }
                else {
                    switch (tag) {
                        case 0x010F: // Make
                            make = Ascii(value);
                            break;
                        case 0x0132 or 0x9003 or 0x9004: // DateTime, DateTimeOriginal, DateTimeDigitized
                            dates[tag] = Ascii(value);
                            break;
                        case 0x9010 or 0x9011 or 0x9012: // OffsetTime, ...Original, ...Digitized
                            zones[tag] = Ascii(value);
                            break;
                        case 0x02BC:
                            ReadXmp(value, info);
                            break;
                        case 0x83BB:
                            ReadIptc(value, info);
                            break;
                        case 0x8649:
                            ReadPhotoshop(value, info);
                            break;
                        case 0x8773:
                            ReadIcc(value, info);
                            break;
                    }
                }
            }
        }

        var shot = dates.GetValueOrDefault((ushort)0x9003) ?? dates.GetValueOrDefault((ushort)0x9004);
        var cameraZone = gpsTime == null ? null : MetadataDates.ZoneFromGps(shot, $"{gpsDate} {gpsTime}");
        foreach (var (tag, date) in dates) {
            ushort zoneTag = tag switch { 0x9003 => 0x9011, 0x9004 => 0x9012, _ => 0x9010 };
            info.Dates.Add(DateKind.Edit, date, zones.GetValueOrDefault(zoneTag) ?? cameraZone);
        }

        if (noteLength > 0) {
            ReadMakerNote(tiff, noteStart, noteLength, make, info);
        }

        if (!string.IsNullOrWhiteSpace(gpsDate)) {
            info.Dates.Add(DateKind.Gps, $"{gpsDate} {gpsTime}".TrimEnd(), "Z");
        }
    }

    private static string? GpsTime(ReadOnlySpan<byte> value, bool big)
    {
        Span<int> parts = stackalloc int[3];
        for (int i = 0; i < 3; i++) {
            uint numerator = U32(value[(i * 8)..], big);
            uint denominator = U32(value[(i * 8 + 4)..], big);
            if (denominator == 0 || numerator / denominator > 60) {
                return null;
            }

            parts[i] = (int)(numerator / denominator);
        }

        return $"{parts[0]:D2}:{parts[1]:D2}:{parts[2]:D2}";
    }

    private static ushort U16(ReadOnlySpan<byte> data, bool big)
        => big ? BinaryPrimitives.ReadUInt16BigEndian(data) : BinaryPrimitives.ReadUInt16LittleEndian(data);

    private static uint U32(ReadOnlySpan<byte> data, bool big)
        => big ? BinaryPrimitives.ReadUInt32BigEndian(data) : BinaryPrimitives.ReadUInt32LittleEndian(data);

    private static string Ascii(ReadOnlySpan<byte> value)
    {
        int end = value.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? value : value[..end]);
    }

    private static void ReadPhotoshop(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        int pos = 0;
        while (pos + 12 <= data.Length && data.Slice(pos, 4).SequenceEqual("8BIM"u8)) {
            ushort id = BinaryPrimitives.ReadUInt16BigEndian(data[(pos + 4)..]);
            int nameSize = (data[pos + 6] + 2) & ~1;
            int sizePos = pos + 6 + nameSize;
            if (sizePos + 4 > data.Length) {
                break;
            }

            uint size = BinaryPrimitives.ReadUInt32BigEndian(data[sizePos..]);
            if (size > data.Length - sizePos - 4) {
                break;
            }

            var resource = data.Slice(sizePos + 4, (int)size);
            switch (id) {
                case 0x0404:
                    ReadIptc(resource, info);
                    break;
                case 0x040F:
                    ReadIcc(resource, info);
                    break;
                case 0x0422:
                    ReadExif(resource, info);
                    break;
                case 0x0424:
                    ReadXmp(resource, info);
                    break;
            }

            pos = sizePos + 4 + (int)((size + 1) & ~1u);
        }
    }

    private static void ReadIptc(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        string? created = null, createdTime = null, digitized = null, digitizedTime = null;
        int pos = 0;
        while (pos + 5 <= data.Length && data[pos] == 0x1C) {
            byte record = data[pos + 1];
            byte dataSet = data[pos + 2];
            int length = BinaryPrimitives.ReadUInt16BigEndian(data[(pos + 3)..]);
            pos += 5;

            if ((length & 0x8000) != 0) {
                int bytes = length & 0x7FFF;
                if (bytes is 0 or > 4 || pos + bytes > data.Length) {
                    break;
                }

                length = 0;
                for (int i = 0; i < bytes; i++) {
                    length = (length << 8) | data[pos++];
                }
            }

            if (length < 0 || length > data.Length - pos) {
                break;
            }

            var value = data.Slice(pos, length);
            pos += length;
            if (record != 2) {
                continue;
            }

            info.IptcDataSets++;
            switch (dataSet) {
                case 55:
                    created = Ascii(value);
                    break;
                case 60:
                    createdTime = Ascii(value);
                    break;
                case 62:
                    digitized = Ascii(value);
                    break;
                case 63:
                    digitizedTime = Ascii(value);
                    break;
            }
        }

        AddIptcDate(created, createdTime, info);
        AddIptcDate(digitized, digitizedTime, info);
    }

    private static void AddIptcDate(string? date, string? time, MetadataInfo info)
    {
        if (date == null) {
            return;
        }

        info.Dates.Add(DateKind.Edit, date.Length == 8 && time is { Length: >= 6 } ? $"{date}T{time}" : date);
    }

    private static void ReadIcc(ReadOnlySpan<byte> profile, MetadataInfo info)
    {
        if (profile.Length >= 132) {
            uint count = BinaryPrimitives.ReadUInt32BigEndian(profile[128..]);
            info.IccTags += (int)Math.Min(count, (uint)((profile.Length - 132) / 12));
        }
    }

    private const string NsPhotoshop = "http://ns.adobe.com/photoshop/1.0/";
    private const string NsXmp = "http://ns.adobe.com/xap/1.0/";
    private const string NsExif = "http://ns.adobe.com/exif/1.0/";
    private const string NsTiff = "http://ns.adobe.com/tiff/1.0/";
    private const string NsPdf = "http://ns.adobe.com/pdf/1.3/";
    private const string NsDc = "http://purl.org/dc/elements/1.1/";

    private const string NsEvent = "http://ns.adobe.com/xap/1.0/sType/ResourceEvent#";

    // xmp:MetadataDate is left out on purpose: it changes when a picture is only catalogued
    private static DateKind? XmpDateKind(XName name) => (name.NamespaceName, name.LocalName) switch {
        (NsPhotoshop, "DateCreated") => DateKind.Edit,
        (NsXmp, "CreateDate" or "ModifyDate") => DateKind.Edit,
        (NsExif, "DateTimeOriginal" or "DateTimeDigitized") => DateKind.Edit,
        (NsTiff, "DateTime") => DateKind.Edit,
        (NsPdf, "CreationDate" or "ModDate") => DateKind.Edit,
        (NsDc, "date") => DateKind.Edit,
        (NsEvent, "when") => DateKind.Edit,
        (NsExif, "GPSTimeStamp") => DateKind.Gps,
        _ => null
    };

    private static bool IsMetadataOnlyEvent(XElement element)
    {
        var changed = XName.Get("changed", NsEvent);
        var value = element.Attribute(changed)?.Value
            ?? element.Element(changed)?.Value
            ?? element.Parent?.Element(changed)?.Value;
        return value?.Trim() == "/metadata";
    }

    [GeneratedRegex(@"\b(?:photoshop:DateCreated|(?:xmp|xap):CreateDate|(?:xmp|xap):ModifyDate|exif:DateTimeOriginal|exif:DateTimeDigitized|stEvt:when)(?:\s*=\s*[""']|>)(?<value>\d{4}[^""'<]*)", RegexOptions.CultureInvariant)]
    private static partial Regex XmpDate();

    private static void ReadXmp(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        int length = data.Length;
        while (length > 0 && data[length - 1] is 0 or (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t') {
            length--;
        }

        if (length == 0) {
            return;
        }

        info.XmpBytes += data.Length;
        var packet = data[..length].ToArray();
        try {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new MemoryStream(packet), settings);
            foreach (var element in XDocument.Load(reader).Descendants()) {
                if (IsMetadataOnlyEvent(element)) {
                    continue;
                }

                if (XmpDateKind(element.Name) is { } kind) {
                    if (element.HasElements) {
                        foreach (var item in element.Descendants().Where(e => !e.HasElements)) {
                            info.Dates.Add(kind, item.Value);
                        }
                    }
                    else {
                        info.Dates.Add(kind, element.Value);
                    }
                }

                foreach (var attribute in element.Attributes()) {
                    if (XmpDateKind(attribute.Name) is { } attributeKind) {
                        info.Dates.Add(attributeKind, attribute.Value);
                    }
                }
            }
        }
        catch (XmlException) {
            foreach (Match match in XmpDate().Matches(Encoding.UTF8.GetString(packet))) {
                info.Dates.Add(DateKind.Edit, match.Groups["value"].Value);
            }
        }
    }

    private static void ReadCiff(ReadOnlySpan<byte> segment, MetadataInfo info)
    {
        bool big = segment.StartsWith("MM"u8);
        uint headerLength = U32(segment[2..], big);
        if (headerLength < segment.Length) {
            ReadCiffDirectory(segment[(int)headerLength..], big, info, 0);
        }
    }

    private static void ReadCiffDirectory(ReadOnlySpan<byte> block, bool big, MetadataInfo info, int depth)
    {
        if (depth > 8 || block.Length < 6) {
            return;
        }

        uint directory = U32(block[^4..], big);
        if (directory > block.Length - 2) {
            return;
        }

        int count = U16(block[(int)directory..], big);
        for (int i = 0; i < count; i++) {
            long entryPos = directory + 2 + i * 10L;
            if (entryPos + 10 > block.Length) {
                break;
            }

            var entry = block.Slice((int)entryPos, 10);
            ushort tag = U16(entry, big);
            if ((tag & 0xC000) != 0) {
                continue;
            }

            uint size = U32(entry[2..], big);
            uint offset = U32(entry[6..], big);
            if ((long)offset + size > block.Length) {
                continue;
            }

            var value = block.Slice((int)offset, (int)size);
            if (tag == 0x180E && value.Length >= 4) {
                // local time, then the zone in seconds, then flags (the high bit marks a valid zone)
                TimeSpan? zone = null;
                if (value.Length >= 12 && (U32(value[8..], big) & 0x80000000) != 0) {
                    int seconds = (int)U32(value[4..], big);
                    if (Math.Abs((long)seconds) <= 14 * 3600) {
                        zone = TimeSpan.FromSeconds(seconds);
                    }
                }

                info.Dates.AddUnixTime(DateKind.Edit, U32(value, big), zone);
            }
            else if ((tag & 0x3800) is 0x2800 or 0x3000 && size < block.Length) {
                ReadCiffDirectory(value, big, info, depth + 1);
            }
        }
    }

    private static void ReadFlir(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        if (data.Length < 0x40 || !(data.StartsWith("FFF\0"u8) || data.StartsWith("AFF\0"u8))) {
            return;
        }

        uint version = U32(data[0x14..], true);
        bool big = version is >= 100 and < 200;
        uint directory = U32(data[0x18..], big);
        uint count = U32(data[0x1C..], big);
        for (uint i = 0; i < count; i++) {
            long entryPos = directory + i * 0x20L;
            if (entryPos + 0x20 > data.Length) {
                break;
            }

            var entry = data.Slice((int)entryPos, 0x20);
            uint offset = U32(entry[0x0C..], big);
            uint length = U32(entry[0x10..], big);
            if (U16(entry, big) != 0x20 || (long)offset + length > data.Length || length < 0x38E) {
                continue;
            }

            var camera = data.Slice((int)offset, (int)length);
            bool cameraBig = BinaryPrimitives.ReadUInt16BigEndian(camera) < 0x100;
            uint seconds = U32(camera[0x384..], cameraBig);
            info.Dates.AddUnixTime(DateKind.Edit, seconds, TimeSpan.Zero);
        }
    }

    private static void ReadPictureInfo(ReadOnlySpan<byte> segment, MetadataInfo info)
    {
        int pos = segment.IndexOf("TimeDate="u8);
        if (pos < 0) {
            return;
        }

        var value = segment[(pos + 9)..];
        int length = 0;
        while (length < value.Length && char.IsAsciiDigit((char)value[length])) {
            length++;
        }

        if (long.TryParse(Encoding.ASCII.GetString(value[..length]), out var seconds)) {
            info.Dates.AddUnixTime(DateKind.Edit, seconds);
        }
    }

    private static void ReadJpegTrailer(ReadOnlySpan<byte> trailer, MetadataInfo info)
    {
        ReadPhotoMechanic(trailer, info);
        ReadFotoStation(trailer, info);
        ReadAfcp(trailer, info);
    }

    private static void ReadPhotoMechanic(ReadOnlySpan<byte> trailer, MetadataInfo info)
    {
        int end = trailer.LastIndexOf("cbipcbbl"u8);
        if (end < 4) {
            return;
        }

        uint size = BinaryPrimitives.ReadUInt32BigEndian(trailer[(end - 4)..]);
        if (size <= end - 4) {
            ReadIptc(trailer.Slice(end - 4 - (int)size, (int)size), info);
        }
    }

    private static void ReadFotoStation(ReadOnlySpan<byte> trailer, MetadataInfo info)
    {
        // records are read backwards; footer: tag, size including the footer, signature
        ReadOnlySpan<byte> signature = [0xA1, 0xB2, 0xC3, 0xD4];
        int found = trailer.LastIndexOf(signature);
        int end = found < 0 ? 0 : found + 4;
        while (end >= 10 && trailer[(end - 4)..end].SequenceEqual(signature)) {
            ushort tag = BinaryPrimitives.ReadUInt16BigEndian(trailer[(end - 10)..]);
            uint size = BinaryPrimitives.ReadUInt32BigEndian(trailer[(end - 8)..]);
            if (size < 10 || size > end) {
                break;
            }

            if (tag == 1) {
                ReadIptc(trailer.Slice(end - (int)size, (int)size - 10), info);
            }

            end -= (int)size;
        }
    }

    private static void ReadAfcp(ReadOnlySpan<byte> trailer, MetadataInfo info)
    {
        bool big = true;
        int start = trailer.IndexOf("AXS!"u8);
        if (start < 0) {
            big = false;
            start = trailer.IndexOf("AXS*"u8);
        }

        if (start < 0 || start + 12 > trailer.Length) {
            return;
        }

        var directory = trailer[start..];
        int count = U16(directory[6..], big);
        int footer = trailer.LastIndexOf(trailer.Slice(start, 4));
        if (footer <= start || footer + 8 > trailer.Length) {
            return;
        }

        // the footer repeats the file offset of the header, which converts file offsets to trailer positions
        long shift = start - (long)U32(trailer[(footer + 4)..], big);
        for (int i = 0; i < count && 12 + (i + 1) * 12 <= directory.Length; i++) {
            var entry = directory.Slice(12 + i * 12, 12);
            uint size = U32(entry[4..], big);
            long offset = U32(entry[8..], big) + shift;
            if (entry.StartsWith("IPTC"u8) && offset >= 0 && offset + size <= trailer.Length) {
                ReadIptc(trailer.Slice((int)offset, (int)size), info);
            }
        }
    }
}
