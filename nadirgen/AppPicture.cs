using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows.Media.Imaging;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdCodecs.Heif;
using Sdcb.SimdCodecs.Jpeg;

namespace nadirgen;

public sealed class AppPicture : IDisposable
{
    public const long MaxPixels = 256_000_000;

    private const int CompositeSize = 512;
    private const int DifferenceThreshold = 50;
    private const float DimFactor = 0.2f;

    private readonly PixelBuffer buffer;

    static AppPicture() => ImageCodecs.Register(HeifImageDecoder.Registration);

    private AppPicture(PixelBuffer buffer, ImageFormat format, bool isTruncated)
    {
        this.buffer = buffer;
        Format = format;
        IsTruncated = isTruncated;
    }

    public ImageFormat Format { get; }
    public bool IsTruncated { get; }
    public int Width => buffer.Width;
    public int Height => buffer.Height;
    public int Stride => buffer.Stride;
    public ReadOnlySpan<byte> Pixels => buffer.Pixels;
    public ReadOnlySpan<byte> Row(int y) => Pixels.Slice(y * Stride, Stride);

    internal Span<byte> WritablePixels => buffer.WritablePixels;

    internal static AppPicture Create(int width, int height) =>
        new(PixelBuffer.Create(width, height, PixelFormat.Bgr24, null), ImageFormat.Unknown, isTruncated: false);

    public AppPicture Orient(RotateMode rotateMode, FlipMode flipMode) =>
        new(PixelTransform.Orient(buffer, ToOrientation(rotateMode, flipMode), null), Format, IsTruncated);

    // the flip is applied first, then the clockwise rotation
    private static ImageOrientation ToOrientation(RotateMode rotateMode, FlipMode flipMode) => (flipMode, rotateMode) switch {
        (FlipMode.None, RotateMode.None) => ImageOrientation.Normal,
        (FlipMode.None, RotateMode.Rotate90) => ImageOrientation.Rotate90,
        (FlipMode.None, RotateMode.Rotate180) => ImageOrientation.Rotate180,
        (FlipMode.None, RotateMode.Rotate270) => ImageOrientation.Rotate270,
        (FlipMode.Horizontal, RotateMode.None) => ImageOrientation.FlipHorizontal,
        (FlipMode.Horizontal, RotateMode.Rotate90) => ImageOrientation.Transverse,
        (FlipMode.Horizontal, RotateMode.Rotate180) => ImageOrientation.FlipVertical,
        (FlipMode.Horizontal, RotateMode.Rotate270) => ImageOrientation.Transpose,
        (FlipMode.Vertical, RotateMode.None) => ImageOrientation.FlipVertical,
        (FlipMode.Vertical, RotateMode.Rotate90) => ImageOrientation.Transpose,
        (FlipMode.Vertical, RotateMode.Rotate180) => ImageOrientation.FlipHorizontal,
        (FlipMode.Vertical, RotateMode.Rotate270) => ImageOrientation.Transverse,
        _ => throw new ArgumentOutOfRangeException(nameof(rotateMode))
    };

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

    public static string GetExtension(ReadOnlySpan<byte> data) => GetExtension(ImageCodecs.DetectFormat(data));

    public static string GetExtension(ImageFormat format) => format switch {
        ImageFormat.Png => "png",
        ImageFormat.Jpeg => "jpg",
        ImageFormat.Webp => "webp",
        ImageFormat.Gif => "gif",
        ImageFormat.Bmp => "bmp",
        ImageFormat.Tiff => "tiff",
        ImageFormat.Heif => "heic",
        ImageFormat.Avif => "avif",
        ImageFormat.Jpeg2000 => "jp2",
        ImageFormat.JpegXl => "jxl",
        ImageFormat.JpegXr => "jxr",
        ImageFormat.Jbig2 => "jb2",
        ImageFormat.Ico => "ico",
        ImageFormat.Cur => "cur",
        ImageFormat.Qoi => "qoi",
        ImageFormat.Pnm => "pnm",
        ImageFormat.Pfm => "pfm",
        ImageFormat.Psd => "psd",
        ImageFormat.OpenExr => "exr",
        _ => "xxx"
    };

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
            if (ImageCodecs.TryReadInfo(data, out var info) && (long)info.Width * info.Height > MaxPixels)
                throw new InvalidDataException($"Image {info.Width}x{info.Height} is too large");

            var format = ImageCodecs.DetectFormat(data);
            bool isTruncated = !HasEnd(data, format);

            var buffer = ImageCodecs.Decode(isTruncated ? Repair(data, format) : data, PixelFormat.Bgr24, new DecodeOptions { ApplyOrientation = true });
            return new AppPicture(buffer, format, isTruncated);
        }
        catch (Exception e) when (e is not (InvalidDataException or OutOfMemoryException)) {
            throw new InvalidDataException(e.Message, e);
        }
    }

    public void Dispose() => buffer.Dispose();

    private static bool HasEnd(ReadOnlySpan<byte> data, ImageFormat format) => format switch {
        ImageFormat.Jpeg => HasJpegEnd(data),
        ImageFormat.Png => HasPngEnd(data),
        ImageFormat.Gif => HasGifEnd(data),
        ImageFormat.Webp => HasWebpEnd(data),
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

    private static ReadOnlySpan<byte> Repair(ReadOnlySpan<byte> data, ImageFormat format)
    {
        // without the marker the decoder silently returns a solid color for some progressive files
        if (format == ImageFormat.Jpeg) return (byte[])[.. data, 0xFF, 0xD9];

        if (format == ImageFormat.Png) {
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

        return JpegEncoder.Encode(rgb, size, size, 3, new JpegEncodeOptions { Quality = quality });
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
