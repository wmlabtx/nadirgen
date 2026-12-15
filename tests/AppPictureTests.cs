using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using ImageMagick;
using nadirgen;

namespace tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AppPictureTests
{
    private static string SourceDir([CallerFilePath] string sourceFile = "") => Path.GetDirectoryName(sourceFile)!;

    private static string Sample(string folder, string file)
    {
        var path = Path.Combine(SourceDir(), "images", folder, file);
        if (!File.Exists(path)) {
            Assert.Inconclusive($"no sample {path}");
        }

        return path;
    }

    private static byte[] SampleBytes(string folder, string file) => File.ReadAllBytes(Sample(folder, file));

    private static void AssertPicture(AppPicture picture, MagickFormat format, int width, int height)
    {
        Assert.AreEqual(format, picture.Format);
        Assert.AreEqual(width, picture.Width);
        Assert.AreEqual(height, picture.Height);
        Assert.AreEqual(width * 3, picture.Stride);
        Assert.AreEqual(width * height * 3, picture.Pixels.Length);
        Assert.AreEqual(width * 3, picture.Row(height - 1).Length);
    }

    private static void AssertRejected(byte[] data) =>
        Assert.ThrowsExactly<InvalidDataException>(() => AppPicture.Load(data).Dispose());

    [TestMethod]
    [DataRow("comix1.jpg", MagickFormat.Jpeg, 1280, 1772)]
    [DataRow("jpeg_baseline.jpg", MagickFormat.Jpeg, 227, 149)]
    [DataRow("jpeg_hopper.jpg", MagickFormat.Jpeg, 128, 128)]
    [DataRow("jpeg_grayscale.jpg", MagickFormat.Jpeg, 128, 128)]
    [DataRow("jpeg_cmyk.jpg", MagickFormat.Jpeg, 100, 100)]
    [DataRow("jpeg_16bit_qtables.jpg", MagickFormat.Jpeg, 128, 128)]
    [DataRow("jpeg_icc_big.jpg", MagickFormat.Jpeg, 425, 250)]
    [DataRow("jpeg_exif_gps.jpg", MagickFormat.Jpeg, 8, 8)]
    [DataRow("jpeg_exif_orientation6.jpg", MagickFormat.Jpeg, 128, 128)]
    [DataRow("jpeg_12bit.jpg", MagickFormat.Jpeg, 149, 227)]
    [DataRow("jpeg_arithmetic.jpg", MagickFormat.Jpeg, 227, 149)]

    [DataRow("png_gray_1bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_gray_16bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_gray_alpha_16bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_rgb_8bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_rgb_8bit_interlaced.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_rgb_16bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_rgba_8bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_rgba_16bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_palette_8bit.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_palette_trns.png", MagickFormat.Png, 32, 32)]
    [DataRow("png_photo_gray.png", MagickFormat.Png, 227, 149)]
    [DataRow("png_icc_profile.png", MagickFormat.Png, 57, 57)]
    [DataRow("png_animated_apng.png", MagickFormat.Png, 128, 64)]

    [DataRow("gif_photo.gif", MagickFormat.Gif, 128, 128)]
    [DataRow("gif_transparent.gif", MagickFormat.Gif, 200, 150)]
    [DataRow("gif_animated.gif", MagickFormat.Gif, 245, 245)]
    [DataRow("gif_animated_chi.gif", MagickFormat.Gif, 320, 240)]
    [DataRow("gif_animated_dispose_bg.gif", MagickFormat.Gif, 38, 32)]

    [DataRow("webp_lossy_photo.webp", MagickFormat.WebP, 550, 368)]
    [DataRow("webp_lossy_odd_31x13.webp", MagickFormat.WebP, 31, 13)]
    [DataRow("webp_lossy_alpha.webp", MagickFormat.WebP, 400, 301)]
    [DataRow("webp_lossy_alpha_filtered.webp", MagickFormat.WebP, 128, 128)]
    [DataRow("webp_lossless_alpha.webp", MagickFormat.WebP, 400, 301)]
    [DataRow("webp_lossless_vector.webp", MagickFormat.WebP, 128, 128)]
    [DataRow("webp_lossless_color_transform.webp", MagickFormat.WebP, 512, 512)]
    [DataRow("webp_near_lossless.webp", MagickFormat.WebP, 256, 256)]
    [DataRow("webp_animated.webp", MagickFormat.WebP, 245, 245)]
    [DataRow("webp_exif_orientation6.webp", MagickFormat.WebP, 128, 128)]

    [DataRow("heic.heic", MagickFormat.Heic, 4032, 3024)]
    [DataRow("heic_example.heic", MagickFormat.Heic, 1280, 854)]
    [DataRow("heic_odd_451x461.heic", MagickFormat.Heic, 451, 461)]
    [DataRow("heic_clap_cropped.heic", MagickFormat.Heic, 64, 64)]
    [DataRow("heic_rgb_8bit.heif", MagickFormat.Heic, 128, 128)]
    [DataRow("heic_rgba_8bit.heif", MagickFormat.Heic, 128, 128)]
    [DataRow("heic_chroma444.heif", MagickFormat.Heic, 29, 100)]
    [DataRow("heic_gray_8bit.heif", MagickFormat.Heic, 128, 128)]
    [DataRow("heic_exif_xmp_iptc.heic", MagickFormat.Heic, 64, 64)]
    [DataRow("heic_multi_image.heif", MagickFormat.Heic, 64, 64)]
    [DataRow("heic_rgb_10bit.heif", MagickFormat.Heic, 128, 128)]
    [DataRow("heic_rgb_12bit.heif", MagickFormat.Heic, 128, 128)]
    [DataRow("heic_rgba_10bit_29x100.heif", MagickFormat.Heic, 29, 100)]
    public void Load_Formats(string file, MagickFormat format, int width, int height)
    {
        var data = SampleBytes("formats", file);
        using var picture = AppPicture.Load(data);
        AssertPicture(picture, format, width, height);
        Assert.IsFalse(picture.IsTruncated);
    }

    [TestMethod]
    [DataRow("comix1.jpg")]
    [DataRow("jpeg_baseline.jpg")]
    [DataRow("jpeg_icc_big.jpg")] // progressive
    public void Load_JpegWithoutEnd(string file)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        using var full = AppPicture.Load(data);

        foreach (var cut in new[] { 1, 2 }) {
            using var picture = AppPicture.Load(data.AsSpan(0, data.Length - cut));
            Assert.IsTrue(picture.IsTruncated);
            CollectionAssert.AreEqual(full.Pixels.ToArray(), picture.Pixels.ToArray(), $"cut {cut}");
        }
    }

    [TestMethod]
    [DataRow("jpeg_baseline.jpg")]
    [DataRow("jpeg_icc_big.jpg")]
    public void Load_JpegPartlyLost(string file)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        using var picture = AppPicture.Load(data.AsSpan(0, data.Length * 9 / 10));
        Assert.IsTrue(picture.IsTruncated);
    }

    [TestMethod]
    [DataRow("jpeg_baseline.jpg")]
    [DataRow("jpeg_icc_big.jpg")]
    public void Load_JpegWithTrailingData(string file)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        using var full = AppPicture.Load(data);

        byte[][] tails = [new byte[4096], "some trailer"u8.ToArray(), data[..100]];
        foreach (var tail in tails) {
            using var picture = AppPicture.Load([.. data, .. tail]);
            Assert.IsFalse(picture.IsTruncated);
            CollectionAssert.AreEqual(full.Pixels.ToArray(), picture.Pixels.ToArray(), $"tail {tail.Length}");
        }
    }

    [TestMethod]
    [DataRow("png_icc_profile.png")]
    [DataRow("png_animated_apng.png")]
    [DataRow("gif_photo.gif")]
    [DataRow("gif_animated.gif")]
    [DataRow("webp_lossy_photo.webp")]
    [DataRow("webp_lossless_alpha.webp")]
    [DataRow("webp_animated.webp")]
    public void Load_TrailingData(string file)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        using var full = AppPicture.Load(data);

        byte[][] tails = [new byte[1], new byte[4096], "some appended garbage"u8.ToArray()];
        foreach (var tail in tails) {
            using var picture = AppPicture.Load([.. data, .. tail]);
            Assert.IsFalse(picture.IsTruncated, $"tail {tail.Length}");
            CollectionAssert.AreEqual(full.Pixels.ToArray(), picture.Pixels.ToArray());
        }
    }

    [TestMethod]
    [DataRow("png_photo_gray.png", 12)] // the whole IEND chunk
    [DataRow("png_animated_apng.png", 12)]
    [DataRow("gif_photo.gif", 1)] // the trailer byte
    [DataRow("gif_transparent.gif", 2)]
    [DataRow("gif_animated.gif", 100_000)] // the first frame is intact, others are lost
    public void Load_Truncated(string file, int cut)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        using var picture = AppPicture.Load(data.AsSpan(0, data.Length - cut));
        Assert.IsTrue(picture.IsTruncated);
    }

    [TestMethod]
    [DataRow("png_photo_gray.png")]
    [DataRow("png_rgb_8bit_interlaced.png")]
    [DataRow("png_palette_trns.png")]
    [DataRow("png_rgba_16bit.png")]
    [DataRow("png_animated_apng.png")]
    public void Load_PngWithoutEnd(string file)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        using var full = AppPicture.Load(data);

        for (int cut = 1; cut <= 12; cut++) {
            using var picture = AppPicture.Load(data.AsSpan(0, data.Length - cut));
            Assert.IsTrue(picture.IsTruncated, $"cut {cut}");
            CollectionAssert.AreEqual(full.Pixels.ToArray(), picture.Pixels.ToArray(), $"cut {cut}");
        }
    }

    // ImageMagick gives no partial picture for a cut frame
    [TestMethod]
    public void Load_GifFramePartlyLost()
    {
        var data = SampleBytes("formats", "gif_photo.gif");
        AssertRejected(data[..^12]);
    }

    [TestMethod]
    public void Load_Bytes_PngPartlyLost()
    {
        var random = new Random(1);
        var rgb = new byte[64 * 64 * 3];
        random.NextBytes(rgb);

        var data = Png(64, 64, rgb);
        var packed = data.AsSpan(41, data.Length - 41 - 16).ToArray(); // the body of the only IDAT
        var header = data[..33];
        byte[] first = PngChunk("IDAT", packed[..(packed.Length / 2)]);

        AssertRejected([.. header, .. first]);
        AssertRejected([.. header, .. first, 0, 0]);
        AssertRejected([.. header, .. first[..^100]]);
    }

    [TestMethod]
    [DataRow("corrupt_header_webp.webp")]
    [DataRow("corrupt_body_webp.webp")]
    [DataRow("empty.gif")]
    [DataRow("truncated_header.gif")]
    [DataRow("huge_tag_exif.jpg")]
    [DataRow("QuickTime.heic")]
    [DataRow("IllegalArgumentException.HeifReader.processBoxes.heif")]
    [DataRow("NegativeArraySizeException.HeifReader.processBoxes.heif")]
    [DataRow("NegativeArraySizeException.ItemInfoBox.init.heif")]
    [DataRow("NullPointerException.HeifPictureHandler.processBox.heif")]
    [DataRow("xc1n0g08.png")]
    [DataRow("xc9n2c08.png")]
    [DataRow("xcrn0g04.png")]
    [DataRow("xcsn0g01.png")]
    [DataRow("xd0n2c08.png")]
    [DataRow("xd3n2c08.png")]
    [DataRow("xd9n2c08.png")]
    [DataRow("xdtn0g01.png")]
    [DataRow("xhdn0g08.png")]
    [DataRow("xlfn0g04.png")]
    [DataRow("xs1n0g01.png")]
    [DataRow("xs2n0g01.png")]
    [DataRow("xs4n0g01.png")]
    [DataRow("xs7n0g01.png")]
    public void TryLoad_Broken(string file)
    {
        var data = SampleBytes("metadata", file);
        Assert.IsFalse(AppPicture.TryLoad(data, out var picture));
        Assert.IsNull(picture);
    }

    [TestMethod]
    [DataRow("infinite_loop_exif.jpg", MagickFormat.Jpeg, 8, 8)]
    public void Load_Tolerated(string file, MagickFormat format, int width, int height)
    {
        var data = SampleBytes("metadata", file);
        using var picture = AppPicture.Load(data);
        AssertPicture(picture, format, width, height);
    }

    [TestMethod]
    public void Load_RotatedHeic()
    {
        var data = SampleBytes("metadata", "IMG_2927.HEIC");
        using var picture = AppPicture.Load(data);
        AssertPicture(picture, MagickFormat.Heic, 3024, 4032);
    }

    [TestMethod]
    public void Load_InterlacedSamePixels()
    {
        var plainData = SampleBytes("formats", "png_rgb_8bit.png");
        var interlacedData = SampleBytes("formats", "png_rgb_8bit_interlaced.png");
        using var plain = AppPicture.Load(plainData);
        using var interlaced = AppPicture.Load(interlacedData);
        CollectionAssert.AreEqual(plain.Pixels.ToArray(), interlaced.Pixels.ToArray());
    }

    [TestMethod]
    public void Load_Bytes_GeneratedPng()
    {
        // red, green / blue, orange
        using var picture = AppPicture.Load(Png(2, 2, [255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 128, 0]));
        AssertPicture(picture, MagickFormat.Png, 2, 2);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255, 0, 255, 0 }, picture.Row(0).ToArray());
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 0, 128, 255 }, picture.Row(1).ToArray());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => picture.Row(2).Length);
    }

    [TestMethod]
    [DataRow("jpeg_baseline.jpg")]
    [DataRow("heic_example.heic")]
    public void Load_FileSameAsBytes(string file)
    {
        using var fromBytes = AppPicture.Load(SampleBytes("formats", file));
        using var fromFile = AppPicture.Load(Sample("formats", file));
        CollectionAssert.AreEqual(fromBytes.Pixels.ToArray(), fromFile.Pixels.ToArray());
    }

    [TestMethod]
    public void Load_Bytes_GeneratedAvif()
    {
        using var source = new MagickImage(MagickColors.Red, 16, 8);
        var data = source.ToByteArray(MagickFormat.Avif);
        using var picture = AppPicture.Load(data);
        AssertPicture(picture, MagickFormat.Avif, 16, 8);
        Assert.AreEqual("avif", picture.Extension);
    }

    [TestMethod]
    [DataRow(MagickFormat.Jp2, "jp2")]
    [DataRow(MagickFormat.Jxl, "jxl")]
    [DataRow(MagickFormat.Ico, "ico")]
    [DataRow(MagickFormat.Tga, "tga")]
    [DataRow(MagickFormat.Qoi, "qoi")]
    [DataRow(MagickFormat.Ppm, "ppm")]
    [DataRow(MagickFormat.Psd, "psd")]
    [DataRow(MagickFormat.Dds, "dds")]
    [DataRow(MagickFormat.Exr, "exr")]
    [DataRow(MagickFormat.Pcx, "pcx")]
    public void Load_Bytes_OtherFormats(MagickFormat format, string extension)
    {
        using var source = new MagickImage(MagickColors.Red, 16, 8);
        var data = source.ToByteArray(format);
        // a TGA is recognized by its footer only
        if (format == MagickFormat.Tga) data = [.. data, .. new byte[8], .. "TRUEVISION-XFILE.\0"u8];
        using var picture = AppPicture.Load(data);
        Assert.AreEqual(16, picture.Width);
        Assert.AreEqual(8, picture.Height);
        Assert.AreEqual(extension, picture.Extension);
        Assert.AreEqual(extension, AppPicture.GetExtension(data));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(16)]
    [DataRow(4096)]
    [DataRow(1 << 20)]
    public void Load_Bytes_Zeros(int length) => AssertRejected(new byte[length]);

    [TestMethod]
    [DataRow("FFD8FFE0")] // JPEG
    [DataRow("89504E470D0A1A0A")] // PNG
    [DataRow("474946383961")] // GIF
    [DataRow("524946460010000057454250")] // WebP
    [DataRow("000000186674797068656963000000006D69663168656963")] // HEIC
    public void Load_Bytes_SignatureThenZeros(string signature)
    {
        byte[] data = [.. Convert.FromHexString(signature), .. new byte[4096]];
        AssertRejected(data);
    }

    [TestMethod]
    [DataRow("just a text file, not an image")]
    [DataRow("<!DOCTYPE html><html><body>404 Not Found</body></html>")]
    [DataRow("<svg xmlns=\"http://www.w3.org/2000/svg\"/>")]
    [DataRow("push graphic-context\nviewbox 0 0 8 8\nfill red\nrectangle 0,0 7,7\npop graphic-context")]
    [DataRow("<?xml version=\"1.0\"?><image><read filename=\"logo:\"/></image>")]
    [DataRow("<?xml version=\"1.0\"?><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"8\" height=\"8\"><rect width=\"8\" height=\"8\"/></svg>")]
    [DataRow("%!PS-Adobe-3.0 EPSF-3.0\n%%BoundingBox: 0 0 8 8\nshowpage")]
    [DataRow("%PDF-1.7\n1 0 obj\n<< >>\nendobj\n%%EOF")]
    [DataRow("PK\u0003\u0004 zip archive")]
    public void Load_Bytes_NotAnImage(string content) => AssertRejected(Encoding.UTF8.GetBytes(content));

    [TestMethod]
    public void Load_Bytes_Noise()
    {
        var data = new byte[64 * 1024];
        new Random(1).NextBytes(data);
        AssertRejected(data);
    }

    [TestMethod]
    [DataRow(".jpg")]
    [DataRow(".png")]
    [DataRow(".gif")]
    [DataRow(".webp")]
    [DataRow(".heic")]
    public void TryLoad_FakeFiles(string extension)
    {
        byte[][] contents = [[], new byte[1024], "not an image"u8.ToArray()];
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        try {
            foreach (var content in contents) {
                File.WriteAllBytes(path, content);
                Assert.IsFalse(AppPicture.TryLoad(path, out _), $"{content.Length} bytes");
            }
        }
        finally {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void TryLoad_WrongExtension()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg");
        try {
            File.WriteAllBytes(path, Png(1, 1, [1, 2, 3]));
            Assert.IsTrue(AppPicture.TryLoad(path, out var picture));
            using (picture) {
                AssertPicture(picture, MagickFormat.Png, 1, 1);
            }
        }
        finally {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void TryLoad_MissingFile()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        Assert.ThrowsExactly<FileNotFoundException>(() => AppPicture.TryLoad(path, out _));
    }

    // a cut file may still decode, but must not fail with anything except InvalidDataException
    [TestMethod]
    [DataRow("jpeg_baseline.jpg")]
    [DataRow("jpeg_icc_big.jpg")]
    [DataRow("png_rgba_8bit.png")]
    [DataRow("png_animated_apng.png")]
    [DataRow("gif_animated.gif")]
    [DataRow("webp_lossy_alpha.webp")]
    [DataRow("webp_lossless_alpha.webp")]
    [DataRow("webp_animated.webp")]
    [DataRow("heic_example.heic")]
    public void Load_Bytes_Damaged(string file)
    {
        var data = File.ReadAllBytes(Sample("formats", file));
        for (int part = 0; part < 16; part++) {
            DecodeOrReject(data[..(data.Length * part / 16)]);
        }

        var random = new Random(1);
        for (int i = 0; i < 50; i++) {
            var damaged = (byte[])data.Clone();
            for (int j = 0; j < 8; j++) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            DecodeOrReject(damaged);
        }

        static void DecodeOrReject(byte[] content)
        {
            try {
                using var picture = AppPicture.Load(content);
                Assert.AreEqual(picture.Width * picture.Height * 3, picture.Pixels.Length);
            }
            catch (InvalidDataException) {
            }
        }
    }

    [TestMethod]
    public void Load_Bytes_TooLarge()
    {
        var data = Png(20_000, 20_000, [0]);
        var error = Assert.ThrowsExactly<InvalidDataException>(() => AppPicture.Load(data).Dispose());
        StringAssert.Contains(error.Message, "too large");
    }

    // 8-bit RGB, one scanline filter byte per row
    private static byte[] Png(int width, int height, byte[] rgb)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 2;

        var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) {
            foreach (var row in rgb.Chunk(width * 3)) {
                zlib.WriteByte(0);
                zlib.Write(row);
            }
        }

        return [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            .. PngChunk("IHDR", header),
            .. PngChunk("IDAT", packed.ToArray()),
            .. PngChunk("IEND", [])
        ];
    }

    private static byte[] PngChunk(string type, byte[] body)
    {
        var chunk = new byte[body.Length + 12];
        BinaryPrimitives.WriteInt32BigEndian(chunk, body.Length);
        Encoding.ASCII.GetBytes(type, chunk.AsSpan(4));
        body.CopyTo(chunk, 8);

        uint crc = uint.MaxValue;
        foreach (var value in chunk.AsSpan(4, body.Length + 4)) {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
        }

        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(body.Length + 8), ~crc);
        return chunk;
    }

    private static AppPicture Grid(int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (int i = 0; i < width * height; i++) {
            rgb[i * 3] = (byte)(i * 20);
            rgb[i * 3 + 1] = (byte)(255 - i * 20);
            rgb[i * 3 + 2] = (byte)(i * 7);
        }

        return AppPicture.Load(nadirgen.diffusion.PngEncoder.EncodeRgb(rgb, width, height));
    }

    private static (int B, int G, int R) Pixel(AppPicture picture, int x, int y)
    {
        var row = picture.Row(y);
        return (row[x * 3], row[x * 3 + 1], row[x * 3 + 2]);
    }

    [TestMethod]
    [DataRow(RotateMode.None, FlipMode.None)]
    [DataRow(RotateMode.Rotate90, FlipMode.None)]
    [DataRow(RotateMode.Rotate180, FlipMode.None)]
    [DataRow(RotateMode.Rotate270, FlipMode.None)]
    [DataRow(RotateMode.None, FlipMode.Horizontal)]
    [DataRow(RotateMode.Rotate90, FlipMode.Horizontal)]
    [DataRow(RotateMode.Rotate180, FlipMode.Horizontal)]
    [DataRow(RotateMode.Rotate270, FlipMode.Horizontal)]
    [DataRow(RotateMode.None, FlipMode.Vertical)]
    [DataRow(RotateMode.Rotate90, FlipMode.Vertical)]
    [DataRow(RotateMode.Rotate180, FlipMode.Vertical)]
    [DataRow(RotateMode.Rotate270, FlipMode.Vertical)]
    public void Orient_FlipsThenRotatesClockwise(RotateMode rotateMode, FlipMode flipMode)
    {
        const int w = 3, h = 2;
        using var source = Grid(w, h);
        using var result = source.Orient(rotateMode, flipMode);

        bool swapped = rotateMode is RotateMode.Rotate90 or RotateMode.Rotate270;
        Assert.AreEqual(swapped ? h : w, result.Width);
        Assert.AreEqual(swapped ? w : h, result.Height);

        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                int fx = flipMode == FlipMode.Horizontal ? w - 1 - x : x;
                int fy = flipMode == FlipMode.Vertical ? h - 1 - y : y;
                var (tx, ty) = rotateMode switch {
                    RotateMode.Rotate90 => (h - 1 - fy, fx),
                    RotateMode.Rotate180 => (w - 1 - fx, h - 1 - fy),
                    RotateMode.Rotate270 => (fy, w - 1 - fx),
                    _ => (fx, fy)
                };
                Assert.AreEqual(Pixel(source, x, y), Pixel(result, tx, ty), $"pixel {x},{y}");
            }
        }
    }

    [TestMethod]
    public void Composite_HasSizeOfSecondPicture()
    {
        using var x = Grid(30, 20);
        using var y = Grid(12, 18);
        using var composite = AppPicture.Composite(x, y);
        Assert.AreEqual(12, composite.Width);
        Assert.AreEqual(18, composite.Height);

        using var same = AppPicture.Composite(x, x);
        Assert.IsTrue(same.Pixels.ToArray().All(v => v < 255));
    }
}
