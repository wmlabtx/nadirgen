using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using nadirgen;

namespace tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AppMetadataTest
{
    public TestContext TestContext { get; set; } = null!;
    private static string SourceDir([CallerFilePath] string sourceFile = "") => Path.GetDirectoryName(sourceFile)!;

    // sample images from exiftool/t/images, not stored in git
    private static string ImagesDir => Path.Combine(SourceDir(), "images", "metadata");

    private static string? Text(DateTime? date) => date?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    [TestMethod]
    [DataRow("ExifTool.jpg", "2005-12-23 00:00:00")] // IPTC in a trailer; not the Media Jukebox catalogue date
    [DataRow("MWG.jpg", "2003-03-03 00:33:33")]
    [DataRow("GPS.jpg", "2002-07-19 13:28:10")]
    [DataRow("GE.jpg", "2009-07-05 23:58:52")]
    [DataRow("Sigma.jpg", "2004-03-19 17:48:51")]
    [DataRow("Google.jpg", "2023-10-06 20:53:51")]
    [DataRow("PhotoMechanic.jpg", "2006-10-29 11:27:51")]
    [DataRow("IPTC.jpg", "2004-02-26 00:00:00")]
    [DataRow("ExtendedXMP.jpg", "2008-10-20 19:54:15")]
    [DataRow("CasioQVCI.jpg", "1998-10-24 12:08:57")]
    [DataRow("Writer.jpg", null)]
    [DataRow("PNG.png", null)]
    [DataRow("GIF.gif", null)]
    [DataRow("RIFF.webp", null)]
    [DataRow("photoshop-8x12-rgb24-all-metadata.png", "2013-01-01 02:13:24")]
    [DataRow("gimp-8x12-greyscale-alpha-time-background.png", "2013-01-01 04:08:30")]
    [DataRow("sampleWithExifData.png", "2020-05-20 19:37:26")]
    [DataRow("Nikon D1X.webp", "2003-08-06 18:04:34")]
    [DataRow("HTC Desire.webp", "2011-05-06 07:59:48")] // zone +02:00 from GPS; the ICC profile date (1998) is ignored
    [DataRow("cm0n0g04.png", "2000-01-01 12:34:56")]
    [DataRow("cm9n0g04.png", "1999-12-31 23:59:59")]
    [DataRow("cm7n0g04.png", null)] // 1970 is before the 1990 limit
    [DataRow("photoshop-8x12-32colors-alpha.gif", null)]
    [DataRow("GoPro.jpg", "2017-10-03 14:58:29")]
    [DataRow("Apple.jpg", "2016-09-28 17:18:05")]
    [DataRow("Ricoh2.jpg", "2006-05-26 10:48:48")]
    [DataRow("IMG_2927.HEIC", "2020-05-04 22:39:11")]
    [DataRow("IMG_2928.HEIC", "2020-05-04 22:43:31")]
    [DataRow("IMG_2929.HEIC", "2020-05-04 22:44:06")]
    [DataRow("exif-at-eof.heic", "2020-05-04 22:39:11")]
    [DataRow("IMG_1034.heic", "2018-02-05 07:11:44")]
    [DataRow("Issue 263 dotnet.heic", "2019-08-21 11:21:36")] // zone unknown: GPS has only the date
    [DataRow("Issue 437 (dotnet).heic", "2025-05-09 09:38:44")]
    [DataRow("Issue 487.heic", "2020-06-30 11:27:59")] // zone unknown: only the Samsung maker note has it
    [DataRow("Sony ILCE-7M4 (A7M4).HIF", "2022-06-10 10:17:40")]
    [DataRow("Sony ILCE-7M4 (A7M4).heif", "2022-06-10 10:17:40")]
    [DataRow("cheers_1440x960.heic", null)]
    [DataRow("QuickTime.heic", null)]
    [DataRow("IllegalArgumentException.HeifReader.processBoxes.heif", null)]
    [DataRow("NegativeArraySizeException.HeifReader.processBoxes.heif", null)]
    [DataRow("NegativeArraySizeException.ItemInfoBox.init.heif", null)]
    [DataRow("NullPointerException.HeifPictureHandler.processBox.heif", null)]
    [DataRow("Reconyx HC500 firmware 3.3.0.jpg", "2015-05-07 08:08:31")]
    [DataRow("Samsung NV10.jpg", "2008-07-10 15:16:55")]
    [DataRow("Nikon Coolpix AW120.jpg", "2014-06-04 02:28:29")]
    [DataRow("Sony ILCE-7M4 (A7M4).JPG", "2020-12-31 17:41:13")]
    [DataRow("huge_tag_exif.jpg", "2012-07-20 18:53:43")] // damaged EXIF: what is intact is still read
    [DataRow("infinite_loop_exif.jpg", "2007-05-10 19:04:16")]
    public void DateLatest_Samples(string file, string? expected)
    {
        var path = Path.Combine(ImagesDir, file);
        if (!File.Exists(path)) {
            Assert.Inconclusive($"no sample {path}");
        }

        AppMetadata.GetMetadata(File.ReadAllBytes(path), out var date, out _);
        Assert.AreEqual(expected, Text(date));
    }

    [TestMethod]
    [DataRow("Canon.jpg")]
    [DataRow("Nikon.jpg")]
    [DataRow("NikonD70.jpg")]
    [DataRow("OlympusE1.jpg")]
    [DataRow("Olympus2.jpg")]
    [DataRow("Pentax.jpg")]
    [DataRow("FujiFilm.jpg")]
    [DataRow("Panasonic.jpg")]
    [DataRow("Apple.jpg")]
    public void Meta_CountsMakerNotes(string file)
    {
        var path = Path.Combine(ImagesDir, file);
        if (!File.Exists(path)) {
            Assert.Inconclusive($"no sample {path}");
        }

        AppMetadata.GetMetadata(File.ReadAllBytes(path), out _, out var meta);
        var match = Regex.Match(meta ?? string.Empty, @"M:(\d+)");
        Assert.IsTrue(match.Success, meta);
        Assert.IsGreaterThan(5, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), meta);
    }

    [TestMethod]
    public void Samples_PrintAll()
    {
        if (!Directory.Exists(ImagesDir)) {
            Assert.Inconclusive($"no samples in {ImagesDir}");
        }

        foreach (var path in Directory.GetFiles(ImagesDir).Order()) {
            AppMetadata.GetMetadata(File.ReadAllBytes(path), out var date, out var meta);
            TestContext.WriteLine($"{Path.GetFileName(path)}|{Text(date)}|{meta}");
        }
    }

    [TestMethod]
    public void DamagedFiles_DoNotThrow()
    {
        if (!Directory.Exists(ImagesDir)) {
            Assert.Inconclusive($"no samples in {ImagesDir}");
        }

        string[] damaged = [
            .. Directory.GetFiles(ImagesDir, "x*.png"),
            .. Directory.GetFiles(ImagesDir, "*Exception*.heif"),
            .. new[] {
                "empty.gif", "truncated_header.gif",
                "corrupt_header_webp.webp", "corrupt_body_webp.webp"
            }.Select(name => Path.Combine(ImagesDir, name)).Where(File.Exists)
        ];
        if (damaged.Length == 0) {
            Assert.Inconclusive($"no damaged samples in {ImagesDir}");
        }

        foreach (var path in damaged) {
            AppMetadata.GetMetadata(File.ReadAllBytes(path), out var date, out _);
            Assert.IsNull(date, Path.GetFileName(path));
        }
    }

    [TestMethod]
    public void UnknownData_ReturnsNothing()
    {
        AppMetadata.GetMetadata("not an image"u8, out var date, out var meta);
        Assert.IsNull(date);
        Assert.IsNull(meta);
    }

    [TestMethod]
    public void Png_TextChunks()
    {
        AppMetadata.GetMetadata(Png(), out var date, out var meta);
        Assert.AreEqual("2021-01-02 03:04:05", Text(date));
        Assert.AreEqual("T:1", meta);
    }

    [TestMethod]
    public void Webp_ExifChunk()
    {
        AppMetadata.GetMetadata(Webp(), out var date, out var meta);
        Assert.AreEqual("2019-07-08 09:10:11", Text(date));
        Assert.AreEqual("E:1", meta);
    }

    [TestMethod]
    public void Gif_XmpExtension()
    {
        AppMetadata.GetMetadata(Gif(), out var date, out var meta);
        Assert.AreEqual("2018-03-04 02:06:07", Text(date));
        Assert.AreEqual(DateTimeKind.Utc, date!.Value.Kind);
        StringAssert.StartsWith(meta, "X:");
    }

    [TestMethod]
    [DataRow("xmp:CreateDate='1970-01-01T00:00:00Z'", null)]
    [DataRow("xmp:CreateDate='1989-12-31T23:00:00Z'", null)]
    [DataRow("xmp:CreateDate='2010-05-05T10:00:00Z' xmp:MetadataDate='2015-01-01T00:00:00Z'", "2010-05-05 10:00:00")]
    [DataRow("xmp:CreateDate='2010-05-05T12:00:00+02:00' photoshop:DateCreated='2010-05-05T12:00:00'", "2010-05-05 10:00:00")]
    [DataRow("xmp:CreateDate='2010-05-05T10:00:00-05:00' xmp:ModifyDate='2010-05-05T14:00:00Z'", "2010-05-05 15:00:00")]
    public void DateLatest_Rules(string attributes, string? expected)
    {
        AppMetadata.GetMetadata(WebpXmp(attributes, string.Empty), out var date, out _);
        Assert.AreEqual(expected, Text(date));
    }

    [TestMethod]
    [DataRow("/", "2020-06-07 08:00:00")]
    [DataRow("/metadata", "2010-05-05 10:00:00")]
    public void DateLatest_History(string changed, string expected)
    {
        var history = "<xmpMM:History><rdf:Seq><rdf:li stEvt:action='saved' stEvt:when='2020-06-07T08:00:00Z' " +
            $"stEvt:changed='{changed}'/></rdf:Seq></xmpMM:History>";
        AppMetadata.GetMetadata(WebpXmp("xmp:CreateDate='2010-05-05T10:00:00Z'", history), out var date, out _);
        Assert.AreEqual(expected, Text(date));
    }

    [TestMethod]
    [DataRow("2020:03:04 15:30:10", "10:00:00", "2020-03-04 10:00:10")]
    [DataRow("2020:03:04 05:00:00", "10:00:00", "2020-03-04 10:00:00")]
    [DataRow("2020:03:04 12:07:00", "10:00:00", "2020-03-04 12:07:00")]
    public void DateLatest_ZoneFromGps(string shot, string gpsTime, string expected)
    {
        AppMetadata.GetMetadata(WebpGps(shot, TimeSpan.Parse(gpsTime, CultureInfo.InvariantCulture)), out var date, out _);
        Assert.AreEqual(expected, Text(date));
    }

    private static byte[] WebpGps(string shot, TimeSpan gps)
    {
        var tiff = new MemoryStream();
        var writer = new BinaryWriter(tiff);
        void Entry(ushort tag, ushort type, int count, int value)
        {
            writer.Write(tag);
            writer.Write(type);
            writer.Write(count);
            writer.Write(value);
        }

        writer.Write("II"u8);
        writer.Write((ushort)42);
        writer.Write(8);
        writer.Write((ushort)2);
        Entry(0x8825, 4, 1, 38);
        Entry(0x9003, 2, 20, 68);
        writer.Write(0);
        writer.Write((ushort)2);
        Entry(0x001D, 2, 11, 88);
        Entry(0x0007, 5, 3, 99);
        writer.Write(0);
        writer.Write(Encoding.ASCII.GetBytes(shot + "\0"));
        writer.Write("2020:03:04\0"u8);
        foreach (int part in new[] { gps.Hours, gps.Minutes, gps.Seconds }) {
            writer.Write(part);
            writer.Write(1);
        }

        var exif = tiff.ToArray();
        var size = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(size, exif.Length);
        return [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, .. "EXIF"u8, .. size, .. exif];
    }

    [TestMethod]
    public void Heic_ExifItem()
    {
        AppMetadata.GetMetadata(Heic(), out var date, out var meta);
        Assert.AreEqual("2019-07-08 09:10:11", Text(date));
        Assert.AreEqual("E:1", meta);
    }

    private static byte[] Heic()
    {
        static byte[] Box(string type, params byte[] content)
        {
            var box = new byte[8 + content.Length];
            BinaryPrimitives.WriteInt32BigEndian(box, box.Length);
            Encoding.ASCII.GetBytes(type, box.AsSpan(4));
            content.CopyTo(box, 8);
            return box;
        }

        byte[] ftyp = Box("ftyp", [.. "heic"u8, 0, 0, 0, 0, .. "mif1"u8]);
        byte[] tiff = Webp()[20..];
        byte[] item = [0, 0, 0, 6, .. "Exif\0\0"u8, .. tiff];
        int offset = ftyp.Length + 8;

        byte[] infe = Box("infe", [2, 0, 0, 0, 0, 1, 0, 0, .. "Exif"u8, 0]);
        byte[] iinf = Box("iinf", [0, 0, 0, 0, 0, 1, .. infe]);
        byte[] iloc = Box("iloc", [0, 0, 0, 0, 0x44, 0, 0, 1, 0, 1, 0, 0, 0, 1,
            0, 0, 0, (byte)offset, 0, 0, 0, (byte)item.Length]);
        return [.. ftyp, .. Box("mdat", item), .. Box("meta", [0, 0, 0, 0, .. iinf, .. iloc])];
    }

    [TestMethod]
    public void Png_ZlibStreamWithDictionary_DoesNotThrow()
    {
        // a valid zlib header which asks for a preset dictionary makes zlib fail in an unusual way
        byte[] chunk = [.. "Comment"u8, 0, 0, 0x78, 0xBB, 0, 0, 0, 1, 1, 2, 3];
        byte[] png = [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0, 0, 0, (byte)chunk.Length, .. "zTXt"u8, .. chunk, 0, 0, 0, 0
        ];
        AppMetadata.GetMetadata(png, out var date, out _);
        Assert.IsNull(date);
    }

    private static byte[] WebpXmp(string attributes, string content)
    {
        var xmp = Encoding.UTF8.GetBytes(
            "<x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'>" +
            "<rdf:Description xmlns:xmp='http://ns.adobe.com/xap/1.0/' xmlns:photoshop='http://ns.adobe.com/photoshop/1.0/' " +
            "xmlns:xmpMM='http://ns.adobe.com/xap/1.0/mm/' xmlns:stEvt='http://ns.adobe.com/xap/1.0/sType/ResourceEvent#' " +
            $"{attributes}>{content}</rdf:Description></rdf:RDF></x:xmpmeta>");
        var size = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(size, xmp.Length);
        return [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, .. "XMP "u8, .. size, .. xmp];
    }

    private static byte[] Png()
    {
        static byte[] Chunk(string type, byte[] data)
        {
            var chunk = new byte[12 + data.Length]; // CRC is left zero, the reader does not check it
            BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
            Encoding.ASCII.GetBytes(type, chunk.AsSpan(4));
            data.CopyTo(chunk, 8);
            return chunk;
        }

        return [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            .. Chunk("tIME", [0x07, 0xE5, 1, 2, 3, 4, 5]),
            .. Chunk("tEXt", Encoding.ASCII.GetBytes("Creation Time\0Sat, 01 Feb 2020 10:11:12 GMT")),
            .. Chunk("IEND", [])
        ];
    }

    private static byte[] Webp()
    {
        byte[] tiff = [
            (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0,
            1, 0,
            0x03, 0x90, 2, 0, 20, 0, 0, 0, 26, 0, 0, 0,
            0, 0, 0, 0,
            .. "2019:07:08 09:10:11\0"u8
        ];
        return [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, .. "EXIF"u8, (byte)tiff.Length, 0, 0, 0, .. tiff];
    }

    private static byte[] Gif()
    {
        var xmp = Encoding.UTF8.GetBytes(
            "<x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'>" +
            "<rdf:Description xmlns:xmp='http://ns.adobe.com/xap/1.0/' xmp:CreateDate='2018-03-04T05:06:07+03:00'/>" +
            "</rdf:RDF></x:xmpmeta>");
        var magic = new byte[258];
        magic[0] = 1;
        for (int i = 1; i <= 256; i++) {
            magic[i] = (byte)(256 - i);
        }

        return [
            .. "GIF89a"u8, 1, 0, 1, 0, 0, 0, 0,
            0x21, 0xFF, 11, .. "XMP DataXMP"u8, .. xmp, .. magic,
            0x3B
        ];
    }
}
