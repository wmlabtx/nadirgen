using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows.Media.Imaging;
using ImageMagick;
using ImageMagick.Configuration;

namespace nadirgen;

public sealed class AppPicture : IDisposable
{
    public const long MaxPixels = 256_000_000;

    private const int CompositeSize = 512;
    private const int DifferenceThreshold = 50;
    private const float DimFactor = 0.2f;

    // raster pictures only: scripts and documents can make ImageMagick read other files
    private const string Policy = """
        <policymap>
          <policy domain="delegate" rights="none" pattern="*"/>
          <policy domain="coder" rights="none" pattern="{SVG,SVGZ,MSVG,MVG,MSL,PDF,PS,PS2,PS3,EPS,EPT,XPS,AI,TEXT,TXT,URL,HTTP,HTTPS,LABEL,CAPTION,PANGO,EPHEMERAL,WMF,WMZ,EMF}"/>
          <policy domain="path" rights="none" pattern="@*"/>
        </policymap>
        """;

    private readonly byte[] pixels;

    static AppPicture()
    {
        var files = ConfigurationFiles.Default;
        files.Policy.Data = Policy;
        MagickNET.Initialize(files, Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "nadirgen-magick")).FullName);
    }

    private AppPicture(byte[] pixels, int width, int height, MagickFormat format, bool isTruncated)
    {
        this.pixels = pixels;
        Width = width;
        Height = height;
        Format = format;
        IsTruncated = isTruncated;
    }

    public MagickFormat Format { get; }
    public bool IsTruncated { get; }
    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 3;
    public ReadOnlySpan<byte> Pixels => pixels;
    public ReadOnlySpan<byte> Row(int y) => Pixels.Slice(y * Stride, Stride);

    internal Span<byte> WritablePixels => pixels;

    internal static AppPicture Create(int width, int height) =>
        new(new byte[width * height * 3], width, height, MagickFormat.Unknown, isTruncated: false);

    // the flip is applied first, then the clockwise rotation
    public AppPicture Orient(RotateMode rotateMode, FlipMode flipMode)
    {
        bool swapped = rotateMode is RotateMode.Rotate90 or RotateMode.Rotate270;
        int width = swapped ? Height : Width;
        int height = swapped ? Width : Height;
        var result = new byte[pixels.Length];
        Parallel.For(0, Height, y => {
            int fy = flipMode == FlipMode.Vertical ? Height - 1 - y : y;
            for (int x = 0; x < Width; x++) {
                int fx = flipMode == FlipMode.Horizontal ? Width - 1 - x : x;
                var (tx, ty) = rotateMode switch {
                    RotateMode.None => (fx, fy),
                    RotateMode.Rotate90 => (Height - 1 - fy, fx),
                    RotateMode.Rotate180 => (Width - 1 - fx, Height - 1 - fy),
                    RotateMode.Rotate270 => (fy, Width - 1 - fx),
                    _ => throw new ArgumentOutOfRangeException(nameof(rotateMode))
                };
                pixels.AsSpan((y * Width + x) * 3, 3).CopyTo(result.AsSpan((ty * width + tx) * 3));
            }
        });

        return new AppPicture(result, width, height, Format, IsTruncated);
    }

    public static AppPicture Load(string path) => Load(File.ReadAllBytes(path).AsSpan());

    public static bool TryLoad(string path, [NotNullWhen(true)] out AppPicture? picture)
    {
        try {
            picture = Load(path);
            return true;
        }
        catch (InvalidDataException) {
            picture = null;
            return false;
        }
    }

    public static bool TryLoad(ReadOnlySpan<byte> data, [NotNullWhen(true)] out AppPicture? picture)
    {
        try {
            picture = Load(data);
            return true;
        }
        catch (InvalidDataException) {
            picture = null;
            return false;
        }
    }

    public static bool TryLoad(ReadOnlySpan<byte> data, RotateMode rotateMode, FlipMode flipMode, [NotNullWhen(true)] out AppPicture? picture)
    {
        if (!TryLoad(data, out picture)) {
            return false;
        }

        if (rotateMode != RotateMode.None || flipMode != FlipMode.None) {
            using var stored = picture;
            picture = stored.Orient(rotateMode, flipMode);
        }

        return true;
    }

    public string Extension => GetExtension(Format);

    public static string GetExtension(ReadOnlySpan<byte> data)
    {
        try {
            return GetExtension(DetectFormat(data));
        }
        catch (MagickException) {
            return GetExtension(MagickFormat.Unknown);
        }
    }

    public static string GetExtension(MagickFormat format) => format switch {
        MagickFormat.Unknown => "xxx",
        MagickFormat.Jpeg => "jpg",
        MagickFormat.Gif87 => "gif",
        MagickFormat.Bmp2 or MagickFormat.Bmp3 => "bmp",
        MagickFormat.Tiff64 => "tiff",
        _ => format.ToString().ToLowerInvariant()
    };

    // ImageMagick does not recognize these by content; Unknown leaves the detection to it
    private static MagickFormat Hint(ReadOnlySpan<byte> data)
    {
        if (data.EndsWith("TRUEVISION-XFILE.\0"u8)) return MagickFormat.Tga;

        // an icon or a cursor has a count of images, an uncompressed TGA of the same beginning has zeros there
        if (data.Length < 6 || BinaryPrimitives.ReadUInt16LittleEndian(data[4..]) == 0) return MagickFormat.Unknown;
        if (data.StartsWith((ReadOnlySpan<byte>)[0, 0, 1, 0])) return MagickFormat.Ico;
        if (data.StartsWith((ReadOnlySpan<byte>)[0, 0, 2, 0])) return MagickFormat.Cur;
        return MagickFormat.Unknown;
    }

    private static MagickReadSettings ReadSettings(ReadOnlySpan<byte> data) =>
        new() { Format = Hint(data), FrameIndex = 0, FrameCount = 1 };

    // by the content only, the name of a file is never looked at
    private static MagickFormat DetectFormat(ReadOnlySpan<byte> data)
    {
        using var info = new MagickImage();
        info.Ping(data, ReadSettings(data));
        return info.Format;
    }

    public BitmapSource ToImageSource()
    {
        var source = BitmapSource.Create(
            Width, Height, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, Pixels.ToArray(), Stride);
        source.Freeze();
        return source;
    }

    public static AppPicture Load(ReadOnlySpan<byte> data)
    {
        try {
            var settings = ReadSettings(data);

            using var info = new MagickImage();
            info.Ping(data, settings);
            if ((long)info.Width * info.Height > MaxPixels)
                throw new InvalidDataException($"Image {info.Width}x{info.Height} is too large");

            var format = info.Format;
            bool isTruncated = !HasEnd(data, format);

            using var image = new MagickImage(isTruncated ? Repair(data, format) : data, settings);
            if (format is MagickFormat.Gif or MagickFormat.Gif87) {
                ExpandToCanvas(image);
                image.ColorAlpha(MagickColors.Black); // transparent pixels have an arbitrary palette color
            }
            image.AutoOrient();

            // RGB and gray samples are taken as they are: a conversion would apply the gamma of the file
            if (image.ColorSpace is not (ColorSpace.sRGB or ColorSpace.RGB or ColorSpace.Gray or ColorSpace.LinearGray))
                image.ColorSpace = ColorSpace.sRGB;
            image.HasAlpha = false;

            using var source = image.GetPixels();
            var pixels = source.ToByteArray("BGR") ?? throw new InvalidDataException("Image has no pixels");
            return new AppPicture(pixels, (int)image.Width, (int)image.Height, format, isTruncated);
        }
        catch (Exception e) when (e is not (InvalidDataException or OutOfMemoryException)) {
            throw new InvalidDataException(e.Message, e);
        }
    }

    public void Dispose() { }

    // the first frame of a GIF may cover only a part of the logical screen
    private static void ExpandToCanvas(MagickImage image)
    {
        var page = image.Page;
        if (page.Width == 0 || page.Height == 0 || (page.Width == image.Width && page.Height == image.Height)) return;

        image.ResetPage();
        image.BackgroundColor = MagickColors.Black;
        image.Extent(new MagickGeometry(-page.X, -page.Y, page.Width, page.Height));
    }

    private static bool HasEnd(ReadOnlySpan<byte> data, MagickFormat format) => format switch {
        MagickFormat.Jpeg => HasJpegEnd(data),
        MagickFormat.Png or MagickFormat.APng => HasPngEnd(data),
        MagickFormat.Gif or MagickFormat.Gif87 => HasGifEnd(data),
        MagickFormat.WebP => HasWebpEnd(data),
        _ => true
    };

    // walks the markers: data may follow the end, and an EXIF thumbnail has its own end marker
    private static bool HasJpegEnd(ReadOnlySpan<byte> data)
    {
        int i = 2;
        while (i < data.Length) {
            int found = data[i..].IndexOf((byte)0xFF);
            if (found < 0) break;

            i += found;
            while (i < data.Length && data[i] == 0xFF) i++;
            if (i == data.Length) break;

            byte marker = data[i++];
            if (marker == 0xD9) return true;
            if (marker is 0x00 or 0x01 or (>= 0xD0 and <= 0xD8)) continue; // no length field
            if (i + 2 > data.Length) break;

            i += BinaryPrimitives.ReadUInt16BigEndian(data[i..]);
        }

        return false;
    }

    private static ReadOnlySpan<byte> Repair(ReadOnlySpan<byte> data, MagickFormat format)
    {
        // without the marker the decoder silently returns a solid color for some progressive files
        if (format == MagickFormat.Jpeg) return (byte[])[.. data, 0xFF, 0xD9];

        if (format is MagickFormat.Png or MagickFormat.APng) {
            ReadOnlySpan<byte> iend = [0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];

            // only the last chunk is restored: all others are whole and what is left is a beginning of IEND
            int i = 8;
            while (i + 12L <= data.Length) {
                long next = i + 12L + BinaryPrimitives.ReadUInt32BigEndian(data[i..]);
                if (next > data.Length) break;
                i = (int)next;
            }

            if (i <= data.Length && iend.StartsWith(data[i..])) return (byte[])[.. data[..i], .. iend];
        }

        return data;
    }

    private static bool HasPngEnd(ReadOnlySpan<byte> data)
    {
        // chunk: length, type, body, CRC
        for (long i = 8; i + 12 <= data.Length;) {
            var chunk = data[(int)i..];
            long next = i + 12 + BinaryPrimitives.ReadUInt32BigEndian(chunk);
            if (next > data.Length) break;
            if (chunk[4..8].SequenceEqual("IEND"u8)) return true;
            i = next;
        }

        return false;
    }

    private static bool HasGifEnd(ReadOnlySpan<byte> data)
    {
        if (data.Length < 13) return false;

        int i = 13 + GifPaletteSize(data[10]);
        while (i < data.Length) {
            byte block = data[i++];
            if (block == 0x3B) return true;

            if (block == 0x21) {
                i++; // extension label
            }
            else if (block == 0x2C && i + 9 <= data.Length) {
                i += 10 + GifPaletteSize(data[i + 8]); // image descriptor and LZW code size
            }
            else {
                break;
            }

            // sub-blocks up to the empty one
            while (i < data.Length && data[i] != 0) i += data[i] + 1;
            i++;
        }

        return false;
    }

    private static int GifPaletteSize(byte flags) => (flags & 0x80) != 0 ? 3 << ((flags & 7) + 1) : 0;

    // the RIFF header holds the size of the rest of the file
    private static bool HasWebpEnd(ReadOnlySpan<byte> data) =>
        data.Length >= 8 && 8L + BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) <= data.Length;

    // the central square of the picture, box-averaged to size x size
    public byte[] ToThumbnailJpeg(int size, int quality)
    {
        var side = Math.Min(Width, Height);
        var left = (Width - side) / 2;
        var top = (Height - side) / 2;
        var rgb = new byte[size * size * 3];
        Parallel.For(0, size, dy => {
            int y0 = top + dy * side / size;
            int y1 = top + Math.Max(dy * side / size + 1, (dy + 1) * side / size);
            for (int dx = 0; dx < size; dx++) {
                int x0 = left + dx * side / size;
                int x1 = left + Math.Max(dx * side / size + 1, (dx + 1) * side / size);
                int b = 0, g = 0, r = 0;
                for (int sy = y0; sy < y1; sy++) {
                    var row = Row(sy);
                    for (int sx = x0; sx < x1; sx++) {
                        b += row[sx * 3];
                        g += row[sx * 3 + 1];
                        r += row[sx * 3 + 2];
                    }
                }

                int n = (y1 - y0) * (x1 - x0);
                int o = (dy * size + dx) * 3;
                rgb[o] = (byte)((r + n / 2) / n);
                rgb[o + 1] = (byte)((g + n / 2) / n);
                rgb[o + 2] = (byte)((b + n / 2) / n);
            }
        });

        using var image = new MagickImage();
        image.ReadPixels(rgb, new PixelReadSettings((uint)size, (uint)size, StorageType.Char, PixelMapping.RGB));
        image.Quality = (uint)quality;
        return image.ToByteArray(MagickFormat.Jpeg);
    }

    // pixels that differ from x are white, the rest is x dimmed; the result has the size of y
    public static AppPicture Composite(AppPicture x, AppPicture y)
    {
        var xb = Stretch(x, CompositeSize, CompositeSize);
        var yb = Stretch(y, CompositeSize, CompositeSize);
        var zb = new byte[xb.Length];
        Parallel.For(0, CompositeSize * CompositeSize, i => {
            int o = i * 3;
            int d0 = xb[o] - yb[o], d1 = xb[o + 1] - yb[o + 1], d2 = xb[o + 2] - yb[o + 2];
            bool differs = d0 * d0 + d1 * d1 + d2 * d2 >= DifferenceThreshold * DifferenceThreshold;
            for (int c = 0; c < 3; c++) {
                zb[o + c] = differs ? (byte)255 : (byte)(xb[o + c] * DimFactor);
            }
        });

        var result = Create(y.Width, y.Height);
        Enlarge(zb, CompositeSize, CompositeSize, result);
        return result;
    }

    private static byte[] Stretch(AppPicture picture, int width, int height)
    {
        var result = new byte[width * height * 3];
        Parallel.For(0, height, dy => {
            int top = dy * picture.Height / height;
            int bottom = Math.Max(top + 1, (dy + 1) * picture.Height / height);
            for (int dx = 0; dx < width; dx++) {
                int left = dx * picture.Width / width;
                int right = Math.Max(left + 1, (dx + 1) * picture.Width / width);
                int b = 0, g = 0, r = 0;
                for (int sy = top; sy < bottom; sy++) {
                    var row = picture.Row(sy);
                    for (int sx = left; sx < right; sx++) {
                        b += row[sx * 3];
                        g += row[sx * 3 + 1];
                        r += row[sx * 3 + 2];
                    }
                }

                int n = (bottom - top) * (right - left);
                int o = (dy * width + dx) * 3;
                result[o] = (byte)((b + n / 2) / n);
                result[o + 1] = (byte)((g + n / 2) / n);
                result[o + 2] = (byte)((r + n / 2) / n);
            }
        });

        return result;
    }

    private static void Enlarge(byte[] source, int width, int height, AppPicture target)
    {
        int stride = target.Stride;
        Parallel.For(0, target.Height, ty => {
            var pixels = target.WritablePixels;
            float fy = Math.Clamp((ty + 0.5f) * height / target.Height - 0.5f, 0, height - 1);
            int y0 = (int)fy, y1 = Math.Min(y0 + 1, height - 1);
            float wy = fy - y0;
            for (int tx = 0; tx < target.Width; tx++) {
                float fx = Math.Clamp((tx + 0.5f) * width / target.Width - 0.5f, 0, width - 1);
                int x0 = (int)fx, x1 = Math.Min(x0 + 1, width - 1);
                float wx = fx - x0;
                for (int c = 0; c < 3; c++) {
                    float top = source[(y0 * width + x0) * 3 + c] * (1 - wx) + source[(y0 * width + x1) * 3 + c] * wx;
                    float bottom = source[(y1 * width + x0) * 3 + c] * (1 - wx) + source[(y1 * width + x1) * 3 + c] * wx;
                    pixels[ty * stride + tx * 3 + c] = (byte)(top * (1 - wy) + bottom * wy + 0.5f);
                }
            }
        });
    }
}
