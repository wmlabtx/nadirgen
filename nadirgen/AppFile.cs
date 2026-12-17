﻿using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.IO.Hashing;
using System.Text;
using System.Text.RegularExpressions;
using nadirgen.diffusion;

namespace nadirgen;

public sealed record AppFileContent(byte[] Container, string Mineral, DateTime Created);

public static partial class AppFile
{
    private static readonly Lock _lock = new();

    [GeneratedRegex(@"^\d{6}\.([0-9a-z]{16})(?:\(\d+\))?$", RegexOptions.IgnoreCase)]
    private static partial Regex RecycledFileNameRegex();

    public static bool IsRecycledName(string filename) => RecycledFileNameRegex().IsMatch(Path.GetFileNameWithoutExtension(filename));

    public const string Extension = ".png";

    private const byte Version = 1;
    private const int DataChunkSize = 1 << 20;
    private const int HeaderFixedSize = 15; // version, created, container length, mineral length
    private const int HeaderChunkEnd = 33; // signature and the IHDR chunk

    // lowercase: ancillary, private; uppercase: reserved bit, unsafe to copy
    private static ReadOnlySpan<byte> HeaderType => "pxHD"u8;
    private static ReadOnlySpan<byte> DataType => "pxDT"u8;
    private static ReadOnlySpan<byte> EndType => "IEND"u8;

    private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> End => [0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0xAE, 0x42, 0x60, 0x82];

    public static string Save(ReadOnlySpan<byte> container, SdxlGenerator generator, string directory)
    {
        var path = Path.Combine(directory, AppHash.GetHash(container) + Extension);
        if (File.Exists(path)) return path; // the name is the hash of the content

        var random = Random.Shared;
        var prompt = StonePrompts.Random(random, generator.Fits, out var mineral, out var fingerprint);
        var image = generator.Generate(prompt);
        var rgb = PaletteRemap.Apply(image.Rgb, PaletteRemap.RandomRotation(random));
        var cover = PngEncoder.EncodeRgb(rgb, image.Width, image.Height);

        Directory.CreateDirectory(directory);
        var temp = path + ".tmp";
        try {
            using (var stream = File.Create(temp)) {
                Write(stream, cover, container, mineral, DateTime.UtcNow, fingerprint);
            }

            File.Move(temp, path, overwrite: true);
        }
        finally {
            File.Delete(temp);
        }

        return path;
    }

    public static void Write(Stream output, ReadOnlySpan<byte> cover, ReadOnlySpan<byte> container, string mineral, DateTime created,
        string? fingerprint = null)
    {
        if (cover.Length < HeaderChunkEnd + End.Length || !cover.StartsWith(Signature)
            || !cover[12..16].SequenceEqual("IHDR"u8) || !cover.EndsWith(End))
            throw new ArgumentException("Cover must be a PNG from IHDR to IEND", nameof(cover));

        var utc = created.ToUniversalTime();
        output.Write(cover[..HeaderChunkEnd]);
        WriteText(output, "Title", fingerprint is null ? mineral : $"{mineral} [{fingerprint}]");
        WriteText(output, "Creation Time", utc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        WriteText(output, "Software", "nadirgen");
        WriteModificationTime(output, utc);
        output.Write(cover[HeaderChunkEnd..^End.Length]);
        WriteChunk(output, HeaderType, EncodeHeader(container.Length, mineral, created));
        for (int offset = 0; offset < container.Length; offset += DataChunkSize) {
            WriteChunk(output, DataType, container.Slice(offset, Math.Min(DataChunkSize, container.Length - offset)));
        }

        output.Write(End);
    }

    public static AppFileContent Read(string path)
    {
        using var stream = File.OpenRead(path);
        return Read(stream);
    }

    public static AppFileContent Read(Stream input)
    {
        Span<byte> prefix = stackalloc byte[8];
        ReadExactly(input, prefix);
        if (!prefix.SequenceEqual(Signature)) throw new InvalidDataException("Not a PNG file");

        byte[]? container = null;
        string mineral = string.Empty;
        DateTime created = default;
        int filled = 0;

        while (true) {
            ReadExactly(input, prefix);
            uint length = BinaryPrimitives.ReadUInt32BigEndian(prefix);
            var type = prefix[4..];
            if (type.SequenceEqual(EndType)) break;
            if (length + 4L > input.Length - input.Position) throw new InvalidDataException("PNG file is truncated");

            if (type.SequenceEqual(HeaderType)) {
                if (container is not null) throw new InvalidDataException("Duplicate container header");

                var header = new byte[length];
                ReadChunkData(input, type, header);
                container = DecodeHeader(header, input.Length - input.Position, out mineral, out created);
            }
            else if (type.SequenceEqual(DataType)) {
                if (container is null || length > container.Length - filled)
                    throw new InvalidDataException("Unexpected container data");

                ReadChunkData(input, type, container.AsSpan(filled, (int)length));
                filled += (int)length;
            }
            else {
                input.Seek(length + 4L, SeekOrigin.Current);
            }
        }

        if (container is null) throw new InvalidDataException("PNG file has no container");
        if (filled != container.Length) throw new InvalidDataException("Container is incomplete");

        return new AppFileContent(container, mineral, created);
    }

    // big-endian: version (1), created in Unix ms (8), container length (4), mineral length (2), mineral in UTF-8
    private static byte[] EncodeHeader(int containerLength, string mineral, DateTime created)
    {
        var name = Encoding.UTF8.GetBytes(mineral);
        var header = new byte[HeaderFixedSize + name.Length];
        header[0] = Version;
        BinaryPrimitives.WriteInt64BigEndian(header.AsSpan(1), new DateTimeOffset(created.ToUniversalTime()).ToUnixTimeMilliseconds());
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(9), containerLength);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(13), checked((ushort)name.Length));
        name.CopyTo(header, HeaderFixedSize);
        return header;
    }

    private static byte[] DecodeHeader(ReadOnlySpan<byte> header, long remaining, out string mineral, out DateTime created)
    {
        if (header.Length < HeaderFixedSize || header[0] != Version)
            throw new InvalidDataException("Unsupported container header");

        long milliseconds = BinaryPrimitives.ReadInt64BigEndian(header[1..]);
        int length = BinaryPrimitives.ReadInt32BigEndian(header[9..]);
        int nameLength = BinaryPrimitives.ReadUInt16BigEndian(header[13..]);
        if (length < 0 || length > remaining || nameLength != header.Length - HeaderFixedSize
            || milliseconds < DateTimeOffset.MinValue.ToUnixTimeMilliseconds()
            || milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
            throw new InvalidDataException("Corrupted container header");

        mineral = Encoding.UTF8.GetString(header[HeaderFixedSize..]);
        created = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
        return new byte[length];
    }

    private static void WriteText(Stream output, string keyword, string text)
    {
        // zeros: end of keyword, no compression, compression method, empty language tag, empty translated keyword
        byte[] data = [.. Encoding.Latin1.GetBytes(keyword), 0, 0, 0, 0, 0, .. Encoding.UTF8.GetBytes(text)];
        WriteChunk(output, "iTXt"u8, data);
    }

    private static void WriteModificationTime(Stream output, DateTime utc)
    {
        Span<byte> data = [0, 0, (byte)utc.Month, (byte)utc.Day, (byte)utc.Hour, (byte)utc.Minute, (byte)utc.Second];
        BinaryPrimitives.WriteUInt16BigEndian(data, (ushort)utc.Year);
        WriteChunk(output, "tIME"u8, data);
    }

    // chunk: length, type, data, CRC of type and data
    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        output.Write(number);
        output.Write(type);
        output.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, Checksum(type, data));
        output.Write(number);
    }

    private static void ReadChunkData(Stream input, ReadOnlySpan<byte> type, Span<byte> data)
    {
        ReadExactly(input, data);
        Span<byte> crc = stackalloc byte[4];
        ReadExactly(input, crc);
        if (BinaryPrimitives.ReadUInt32BigEndian(crc) != Checksum(type, data))
            throw new InvalidDataException("Chunk CRC mismatch");
    }

    private static uint Checksum(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var crc = new Crc32();
        crc.Append(type);
        crc.Append(data);
        return crc.GetCurrentHashAsUInt32();
    }

    private static void ReadExactly(Stream input, Span<byte> buffer)
    {
        if (input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) < buffer.Length) {
            throw new InvalidDataException("PNG file is truncated");
        }
    }

    public static string GetFileName(string name, string hp)
    {
        name = name.ToLowerInvariant();
        return $"{hp}\\{name[0]}\\{name[1]}\\{name}";
    }

    public static string GetFileName(string hash, string rootpath, string extension)
    {
        var name = hash.ToLowerInvariant();
        return $"{rootpath}\\{name[0]}\\{name[1]}\\{name}.{extension}";
    }

    public static string GetRecycledName(string name, string ext, string folder, DateTime now)
    {
        string result;
        var counter = 0;
        do {
            result = $"{folder}\\{now.Year}-{now.Month:D2}-{now.Day:D2}\\{now.Hour:D2}{now.Minute:D2}{now.Second:D2}.{name}";
            if (counter > 0) {
                result += $"({counter})";
            }

            if (!string.IsNullOrEmpty(ext)) {
                result += $".{ext}";
            }

            counter++;
        }
        while (File.Exists(result));
        return result;
    }

    public static byte[]? ReadData(string hash, string rootpath, byte[] key)
    {
        if (!AppHash.IsValidHash(hash)) {
            throw new ArgumentException("Invalid hash", nameof(hash));
        }

        var mexFile = GetFileName(hash: hash, rootpath: rootpath, extension: AppConsts.MexExtension);
        var pngFile = GetFileName(hash: hash, rootpath: rootpath, extension: AppConsts.PngExtension);

        lock (_lock) {
            byte[]? imagedata = null;

            if (File.Exists(mexFile)) {
                var encrypted = File.ReadAllBytes(mexFile);
                // old files have no key: trying it first costs an exception per image
                imagedata = AppCrypto.Decrypt(encrypted, hash) ?? AppCrypto.Decrypt(encrypted, hash, key);
            }
            else if (File.Exists(pngFile)) {
                try {
                    var content = Read(pngFile);
                    imagedata = AppCrypto.Decrypt(content.Container, hash, key);
                }
                catch (InvalidDataException) {
                    return null;
                }
            }

            if (imagedata != null && AppHash.GetHash(imagedata).Equals(hash, StringComparison.Ordinal)) {
                return imagedata;
            }

            return null;
        }
    }

    public static void WriteData(string hash, byte[] imagedata, string rootpath, byte[] key, AppTexture texture)
    {
        if (!AppHash.IsValidHash(hash)) {
            throw new ArgumentException("Invalid hash", nameof(hash));
        }

        var (cover, mineral, fingerprint) = texture.Generate();
        var encrypted = AppCrypto.Encrypt(imagedata, hash, key);
        var file = GetFileName(hash: hash, rootpath: rootpath, extension: AppConsts.PngExtension);
        var temp = file + ".tmp";

        lock (_lock) {
            var dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir)) {
                Directory.CreateDirectory(dir);
            }

            try {
                using (var fs = File.Create(temp)) {
                    Write(fs, cover, encrypted, mineral, DateTime.UtcNow, fingerprint);
                    // the source may be deleted right after: the data must be on the disk, not in the system cache
                    fs.Flush(flushToDisk: true);
                }

                File.Move(temp, file, overwrite: true);
            }
            catch {
                if (File.Exists(temp)) {
                    try {
                        File.Delete(temp);
                    }
                    catch {
                    }
                }

                throw;
            }
        }
    }

    public static byte[]? ReadFile(string filename, byte[]? key = null)
    {
        if (!File.Exists(filename)) {
            return null;
        }

        var ext = Path.GetExtension(filename).TrimStart('.');
        byte[]? imagedata = File.ReadAllBytes(filename);

        if (ext.Equals(AppConsts.MzxExtension, StringComparison.OrdinalIgnoreCase)) {
            var password = Path.GetFileNameWithoutExtension(filename);
            imagedata = AppCrypto.DecryptLegacy(imagedata, password);
        }
        else if (ext.Equals(AppConsts.MexExtension, StringComparison.OrdinalIgnoreCase)) {
            var password = ExtractPasswordFromFileName(filename);
            imagedata = DecryptWithOptionalKey(imagedata, password, key);
        }
        else if (ext.Equals(AppConsts.PngExtension, StringComparison.OrdinalIgnoreCase)) {
            AppFileContent? content = null;
            try {
                using var ms = new MemoryStream(imagedata, writable: false);
                content = Read(ms);
            }
            catch (InvalidDataException) {
                // regular PNG
            }

            if (content != null) {
                var password = ExtractPasswordFromFileName(filename);
                imagedata = DecryptWithOptionalKey(content.Container, password, key);
            }
        }

        if (imagedata == null || imagedata.Length < 16) {
            return null;
        }

        return imagedata;
    }

    private static string ExtractPasswordFromFileName(string filename)
    {
        var password = Path.GetFileNameWithoutExtension(filename);
        // 055444.52j230emdv4ejmi6.mex -> 52j230emdv4ejmi6
        var match = RecycledFileNameRegex().Match(password);
        return match.Success ? match.Groups[1].Value : password;
    }

    private static byte[]? DecryptWithOptionalKey(ReadOnlySpan<byte> encrypted, string password, byte[]? key) =>
        key != null
            ? AppCrypto.Decrypt(encrypted, password, key) ?? AppCrypto.Decrypt(encrypted, password)
            : AppCrypto.Decrypt(encrypted, password);
}
