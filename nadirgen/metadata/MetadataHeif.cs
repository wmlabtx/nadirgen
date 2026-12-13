using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace nadirgen.metadata;

internal static partial class MetadataReader
{
    private static bool IsHeif(ReadOnlySpan<byte> data)
    {
        if (data.Length < 16 || !data[4..8].SequenceEqual("ftyp"u8)) {
            return false;
        }

        int end = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(data), (uint)data.Length);
        for (int pos = 8; pos + 4 <= end; pos += pos == 8 ? 8 : 4) {
            var brand = data.Slice(pos, 4);
            if (brand.SequenceEqual("mif1"u8) || brand.SequenceEqual("msf1"u8) ||
                brand.SequenceEqual("heic"u8) || brand.SequenceEqual("heix"u8) ||
                brand.SequenceEqual("heim"u8) || brand.SequenceEqual("heis"u8) ||
                brand.SequenceEqual("avif"u8)) {
                return true;
            }
        }

        return false;
    }

    private static ReadOnlySpan<byte> FindBox(ReadOnlySpan<byte> boxes, ReadOnlySpan<byte> type)
    {
        int pos = 0;
        while (TryReadBox(boxes, ref pos, out var found, out var content)) {
            if (found.SequenceEqual(type)) {
                return content;
            }
        }

        return default;
    }

    private static bool TryReadBox(ReadOnlySpan<byte> data, scoped ref int pos, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> content)
    {
        type = default;
        content = default;
        if (pos + 8 > data.Length) {
            return false;
        }

        long size = BinaryPrimitives.ReadUInt32BigEndian(data[pos..]);
        type = data.Slice(pos + 4, 4);
        int header = 8;
        if (size == 1 && pos + 16 <= data.Length) {
            size = (long)BinaryPrimitives.ReadUInt64BigEndian(data[(pos + 8)..]);
            header = 16;
        }
        else if (size == 0) {
            size = data.Length - pos;
        }

        if (size < header || size > data.Length - pos) {
            return false;
        }

        content = data.Slice(pos + header, (int)size - header);
        pos += (int)size;
        return true;
    }

    private static void ReadHeif(ReadOnlySpan<byte> data, MetadataInfo info)
    {
        var meta = FindBox(data, "meta"u8);
        if (meta.Length < 4) {
            return;
        }

        meta = meta[4..];

        var color = FindBox(FindBox(FindBox(meta, "iprp"u8), "ipco"u8), "colr"u8);
        if (color.Length > 4 && (color.StartsWith("prof"u8) || color.StartsWith("rICC"u8))) {
            ReadIcc(color[4..], info);
        }

        var items = ReadItemTypes(FindBox(meta, "iinf"u8));
        if (items.Count > 0) {
            ReadItems(data, FindBox(meta, "idat"u8), FindBox(meta, "iloc"u8), items, info);
        }
    }

    private enum Item { Exif, Xmp }

    private static Dictionary<uint, Item> ReadItemTypes(ReadOnlySpan<byte> iinf)
    {
        var items = new Dictionary<uint, Item>();
        if (iinf.Length < 6) {
            return items;
        }

        int pos = iinf[0] == 0 ? 6 : 8;
        while (TryReadBox(iinf, ref pos, out var type, out var entry)) {
            if (!type.SequenceEqual("infe"u8) || entry.Length < 12 || entry[0] is not (2 or 3)) {
                continue;
            }

            int idSize = entry[0] == 2 ? 2 : 4;
            uint id = (uint)ReadNumber(entry[4..], idSize);
            var rest = entry[(4 + idSize + 2)..];
            var itemType = rest[..4];
            if (itemType.SequenceEqual("Exif"u8)) {
                items[id] = Item.Exif;
            }
            else if (itemType.SequenceEqual("mime"u8) && rest.IndexOf("application/rdf+xml"u8) >= 0) {
                items[id] = Item.Xmp;
            }
        }

        return items;
    }

    private static void ReadItems(ReadOnlySpan<byte> file, ReadOnlySpan<byte> idat, ReadOnlySpan<byte> iloc,
        Dictionary<uint, Item> items, MetadataInfo info)
    {
        if (iloc.Length < 8) {
            return;
        }

        int version = iloc[0];
        int offsetSize = iloc[4] >> 4;
        int lengthSize = iloc[4] & 15;
        int baseSize = iloc[5] >> 4;
        int indexSize = version is 1 or 2 ? iloc[5] & 15 : 0;
        int idSize = version < 2 ? 2 : 4;
        int pos = 6;

        ulong Next(ReadOnlySpan<byte> box, int size)
        {
            ulong value = ReadNumber(box[pos..], size);
            pos += size;
            return value;
        }

        ulong count = Next(iloc, idSize);
        for (ulong i = 0; i < count && pos < iloc.Length; i++) {
            uint id = (uint)Next(iloc, idSize);
            // 0: offsets in the file, 1: offsets in the idat box
            ulong method = version is 1 or 2 ? Next(iloc, 2) & 15 : 0;
            pos += 2;
            ulong baseOffset = Next(iloc, baseSize);
            ulong extents = Next(iloc, 2);

            bool wanted = items.TryGetValue(id, out var kind);
            var source = method == 1 ? idat : file;
            var content = new MemoryStream();
            for (ulong j = 0; j < extents; j++) {
                pos += indexSize;
                ulong offset = baseOffset + Next(iloc, offsetSize);
                ulong length = Next(iloc, lengthSize);
                if (!wanted || method > 1 || offset > (ulong)source.Length) {
                    continue;
                }

                ulong available = (ulong)source.Length - offset;
                if (length == 0 || length > available) {
                    length = available;
                }

                if ((ulong)content.Length + length <= (ulong)source.Length) {
                    content.Write(source.Slice((int)offset, (int)length));
                }
            }

            if (!wanted || content.Length == 0) {
                continue;
            }

            ReadOnlySpan<byte> payload = content.GetBuffer().AsSpan(0, (int)content.Length);
            if (kind == Item.Xmp) {
                ReadXmp(payload, info);
            }
            else if (payload.Length > 4) {
                // the item begins with the offset of the TIFF header after these 4 bytes
                uint skip = BinaryPrimitives.ReadUInt32BigEndian(payload);
                if (skip < payload.Length - 4) {
                    ReadTiff(payload[(4 + (int)skip)..], info);
                }
            }
        }
    }

    private static ulong ReadNumber(ReadOnlySpan<byte> data, int size)
    {
        ulong value = 0;
        foreach (byte b in data[..size]) {
            value = (value << 8) | b;
        }

        return value;
    }
}
