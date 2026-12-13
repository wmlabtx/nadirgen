using System.Buffers.Binary;

namespace nadirgen.metadata;

internal static partial class MetadataReader
{
    private static void ReadMakerNote(ReadOnlySpan<byte> tiff, int start, int length, string make, MetadataInfo info)
    {
        var note = tiff.Slice(start, length);

        if (note.StartsWith("KDK"u8)) {
            ReadKodakNote(note, info);
            return;
        }

        if (note.StartsWith((ReadOnlySpan<byte>)[0x01, 0xF1])) {
            ReadReconyxNote(note, info);
            return;
        }

        int count;
        if (note.StartsWith("Nikon\0\x02"u8) && note.Length > 18) {
            var inner = note[10..];
            bool big = inner.StartsWith("MM"u8);
            uint ifd = U32(inner[4..], big);
            count = ifd < inner.Length ? CountEntries(inner, (int)ifd) : 0;
        }
        else if ((note.StartsWith("FUJIFILM"u8) || note.StartsWith("GENERALE"u8)) && note.Length > 12) {
            uint ifd = BinaryPrimitives.ReadUInt32LittleEndian(note[8..]);
            count = ifd < note.Length ? CountEntries(note, (int)ifd) : 0;
        }
        else if (note.StartsWith("OLYMPUS\0"u8)) {
            count = CountOlympus(tiff, start + 12, start);
        }
        else if (note.StartsWith("OM SYSTEM\0"u8)) {
            count = CountOlympus(tiff, start + 16, start);
        }
        else if (note.StartsWith("OLYMP\0"u8) || note.StartsWith("EPSON\0"u8)) {
            count = CountOlympus(tiff, start + 8, 0);
        }
        else {
            // other offsets are looked up in the whole TIFF block, as the IFD may be longer than the declared note
            int ifd = start + HeaderLength(note);
            count = CountEntries(tiff, ifd);

            if (note.StartsWith("AOC\0"u8) || note.StartsWith("PENTAX \0"u8) ||
                make.StartsWith("PENTAX", StringComparison.OrdinalIgnoreCase) ||
                make.StartsWith("Asahi", StringComparison.OrdinalIgnoreCase)) {
                ReadPentaxDate(tiff, ifd, count, info);
            }
        }

        info.MakerNoteTags += Math.Max(count, 1);
    }

    private static int HeaderLength(ReadOnlySpan<byte> note)
    {
        if (note.StartsWith("Apple iOS\0"u8)) return 14;
        if (note.StartsWith("Panasonic\0"u8) || note.StartsWith("SONY "u8)) return 12;
        if (note.StartsWith("PENTAX \0"u8) || note.StartsWith("SIGMA\0"u8) || note.StartsWith("FOVEON"u8)) return 10;
        if (note.StartsWith("GE\0\0"u8) || note.StartsWith("GENIC\0"u8)) return 18;
        if (note.StartsWith("Nikon\0\x01"u8) || note.StartsWith("SANYO\0"u8) || note.StartsWith("MOT\0"u8) ||
            note.StartsWith("RICOH"u8) || note.StartsWith("Ricoh"u8)) return 8;
        if (note.StartsWith("AOC\0"u8) || note.StartsWith("QVC\0"u8) || note.StartsWith("DCI\0"u8)) return 6;
        if (note.StartsWith("JVC "u8)) return 4;
        return 0;
    }

    private static bool TryReadIfd(ReadOnlySpan<byte> data, int pos, out int count, out bool big)
    {
        count = 0;
        big = false;
        if (pos < 0 || pos > data.Length - 14) {
            return false;
        }

        ushort entries = BinaryPrimitives.ReadUInt16LittleEndian(data[pos..]);
        if ((entries & 0xFF) == 0) {
            big = true;
            entries = BinaryPrimitives.ReadUInt16BigEndian(data[pos..]);
        }

        if (entries is 0 or > 1000) {
            return false;
        }

        ushort type = U16(data[(pos + 4)..], big);
        if (type is 0 or > 13) {
            return false;
        }

        count = Math.Min(entries, (data.Length - pos - 2) / 12);
        return true;
    }

    private static int CountEntries(ReadOnlySpan<byte> data, int pos)
    {
        if (!TryReadIfd(data, pos, out int count, out bool big)) {
            return 0;
        }

        int valid = 0;
        for (int i = 0; i < count; i++) {
            if (U16(data[(pos + 4 + i * 12)..], big) is > 0 and <= 13) {
                valid++;
            }
        }

        return valid;
    }

    private static int CountOlympus(ReadOnlySpan<byte> tiff, int pos, int offsetBase, int depth = 0)
    {
        if (!TryReadIfd(tiff, pos, out int count, out bool big)) {
            return 0;
        }

        int total = 0;
        for (int i = 0; i < count; i++) {
            var entry = tiff.Slice(pos + 2 + i * 12, 12);
            ushort tag = U16(entry, big);
            if (U16(entry[2..], big) is 0 or > 13) {
                continue;
            }

            if (depth == 0 && tag is 0x2010 or 0x2020 or 0x2030 or 0x2031 or 0x2040 or 0x2050 or 0x3000) {
                long sub = offsetBase + (long)U32(entry[8..], big);
                int found = sub < tiff.Length ? CountOlympus(tiff, (int)sub, offsetBase, 1) : 0;
                if (found > 0) {
                    total += found;
                    continue;
                }
            }

            total++;
        }

        return total;
    }

    private static void ReadPentaxDate(ReadOnlySpan<byte> tiff, int pos, int count, MetadataInfo info)
    {
        if (count == 0 || !TryReadIfd(tiff, pos, out int entries, out bool big)) {
            return;
        }

        string? date = null;
        string? time = null;
        for (int i = 0; i < entries; i++) {
            var entry = tiff.Slice(pos + 2 + i * 12, 12);
            ushort tag = U16(entry, big);
            var value = entry[8..];
            if (tag == 6 && U32(entry[4..], big) == 4) {
                date = $"{BinaryPrimitives.ReadUInt16BigEndian(value):D4}:{value[2]:D2}:{value[3]:D2}";
            }
            else if (tag == 7 && U32(entry[4..], big) is 3 or 4) {
                time = $"{value[0]:D2}:{value[1]:D2}:{value[2]:D2}";
            }
        }

        if (date != null) {
            info.Dates.Add(DateKind.Edit, $"{date} {time}".TrimEnd());
        }
    }

    private static void ReadReconyxNote(ReadOnlySpan<byte> note, MetadataInfo info)
    {
        info.MakerNoteTags++;
        if (note.Length < 34) {
            return;
        }

        Span<ushort> parts = stackalloc ushort[6];
        for (int i = 0; i < parts.Length; i++) {
            parts[i] = BinaryPrimitives.ReadUInt16LittleEndian(note[(22 + i * 2)..]);
        }

        // some cameras write these values big-endian although the rest is little-endian
        if ((parts[0] & 0xFF00) != 0 && (parts[0] & 0xFF) == 0) {
            for (int i = 0; i < parts.Length; i++) {
                parts[i] = BinaryPrimitives.ReverseEndianness(parts[i]);
            }
        }

        info.Dates.Add(DateKind.Edit,
            $"{parts[5]:D4}:{parts[3]:D2}:{parts[4]:D2} {parts[2]:D2}:{parts[1]:D2}:{parts[0]:D2}");
    }

    private static void ReadKodakNote(ReadOnlySpan<byte> note, MetadataInfo info)
    {
        info.MakerNoteTags++;
        if (!note.StartsWith("KDK INFO"u8) || note.Length < 8 + 0x18) {
            return;
        }

        var record = note[8..];
        info.Dates.Add(DateKind.Edit,
            $"{BinaryPrimitives.ReadUInt16BigEndian(record[0x10..]):D4}:{record[0x12]:D2}:{record[0x13]:D2} " +
            $"{record[0x14]:D2}:{record[0x15]:D2}:{record[0x16]:D2}");
    }
}
