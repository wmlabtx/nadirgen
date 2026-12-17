using nadirgen;
using nadirgen.diffusion;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Runtime.CompilerServices;
using System.Text;

namespace tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AppFileTest
{
    private const int W = 16, H = 8;
    private static readonly DateTime Created = new(2026, 11, 28, 10, 20, 30, 456, DateTimeKind.Utc);
    private static byte[] Cover() => PngEncoder.EncodeRgb(new byte[W * H * 3], W, H);

    private static string RepoRoot([CallerFilePath] string sourceFile = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(sourceFile))!;

    private static byte[] RandomBytes(int length)
    {
        var data = new byte[length];
        new Random(length).NextBytes(data);
        return data;
    }

    private static byte[] Pack(byte[] container)
    {
        using var stream = new MemoryStream();
        AppFile.Write(stream, Cover(), container, "ruby + jade", Created);
        return stream.ToArray();
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(1 << 20)]
    [DataRow(3_500_000)]
    public void WriteRead_RoundTrip(int length)
    {
        var container = RandomBytes(length);

        var content = AppFile.Read(new MemoryStream(Pack(container)));

        CollectionAssert.AreEqual(container, content.Container);
        Assert.AreEqual("ruby + jade", content.Mineral);
        Assert.AreEqual(Created, content.Created);
        Assert.AreEqual(DateTimeKind.Utc, content.Created.Kind);
    }

    private static List<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        var chunks = new List<(string, byte[])>();
        for (int i = 8; i < png.Length;) {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(i));
            var crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(i + 8 + length));
            Assert.AreEqual(Crc32.HashToUInt32(png.AsSpan(i + 4, length + 4)), crc);
            chunks.Add((Encoding.ASCII.GetString(png, i + 4, 4), png[(i + 8)..(i + 8 + length)]));
            i += 12 + length;
        }

        return chunks;
    }

    [TestMethod]
    public void Write_AddsStandardMetadataAfterHeader()
    {
        using var stream = new MemoryStream();
        AppFile.Write(stream, Cover(), RandomBytes(1000), "малахит", Created);

        var chunks = Chunks(stream.ToArray());

        CollectionAssert.AreEqual(
            new[] { "IHDR", "iTXt", "iTXt", "iTXt", "tIME", "IDAT", "pxHD", "pxDT", "IEND" },
            chunks.Select(c => c.Type).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Title\0\0\0\0\0малахит", "Creation Time\0\0\0\0\02026-11-28T10:20:30Z", "Software\0\0\0\0\0nadirgen" },
            chunks.Where(c => c.Type == "iTXt").Select(c => Encoding.UTF8.GetString(c.Data)).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x07, 0xEA, 11, 28, 10, 20, 30 }, chunks.Single(c => c.Type == "tIME").Data);
    }

    [TestMethod]
    public void Write_PutsFingerprintIntoTitleOnly()
    {
        using var stream = new MemoryStream();
        AppFile.Write(stream, Cover(), RandomBytes(1000), "ruby + jade", Created, "0123abcd");

        var title = Chunks(stream.ToArray()).First(c => c.Type == "iTXt").Data;
        Assert.AreEqual("Title\0\0\0\0\0ruby + jade [0123abcd]", Encoding.UTF8.GetString(title));
        stream.Position = 0;
        Assert.AreEqual("ruby + jade", AppFile.Read(stream).Mineral);
    }

    [TestMethod]
    [DataRow(700_000, 1)]
    [DataRow(1_700_000, 2)]
    [DataRow(2_700_000, 3)]
    public void WriteRead_EncryptedContainerInChunks(int length, int chunks)
    {
        var container = new byte[length];
        Random.Shared.NextBytes(container);
        var hash = AppHash.GetHash(container);
        var directory = Directory.CreateDirectory(Path.Combine(RepoRoot(), "tests", "images", "chunk")).FullName;
        var path = Path.Combine(directory, hash + AppFile.Extension);
        try {
            using (var stream = File.Create(path)) {
                AppFile.Write(stream, Cover(), AppCrypto.Encrypt(container, hash), "ruby", Created);
            }

            var content = AppFile.Read(path);
            var decrypted = AppCrypto.Decrypt(content.Container, hash);

            Assert.AreEqual(chunks, Chunks(File.ReadAllBytes(path)).Count(c => c.Type == "pxDT"));
            Assert.IsNotNull(decrypted);
            CollectionAssert.AreEqual(container, decrypted);
        }
        finally {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Write_KeepsCoverReadable()
    {
        using var picture = AppPicture.Load(Pack(RandomBytes(3_500_000)));

        Assert.AreEqual(W, picture.Width);
        Assert.AreEqual(H, picture.Height);
        Assert.IsFalse(picture.IsTruncated);
    }

    [TestMethod]
    public void Read_RejectsDamagedFiles()
    {
        var packed = Pack(RandomBytes(1000));
        var corrupted = (byte[])packed.Clone();
        corrupted[^100] ^= 1;

        Assert.ThrowsExactly<InvalidDataException>(() => AppFile.Read(new MemoryStream(corrupted)));
        Assert.ThrowsExactly<InvalidDataException>(() => AppFile.Read(new MemoryStream(packed[..^100])));
        Assert.ThrowsExactly<InvalidDataException>(() => AppFile.Read(new MemoryStream(Cover())));
        Assert.ThrowsExactly<InvalidDataException>(() => AppFile.Read(new MemoryStream([1, 2, 3])));
    }

    [TestMethod]
    [TestCategory("Generation")]
    [DoNotParallelize]
    public void Save_GeneratesStoneNamedByHash()
    {
        var models = Path.Combine(RepoRoot(), "models");
        using var generator = new SdxlGenerator(Path.Combine(models, "sdxl-lightning-onnx"),
            tinyVaeDir: Path.Combine(models, "taesdxl-onnx"));
        var directory = Directory.CreateTempSubdirectory("nadirgen").FullName;
        try {
            var container = RandomBytes(3_500_000);

            var path = AppFile.Save(container, generator, directory);

            Assert.AreEqual(AppHash.GetHash(container) + ".png", Path.GetFileName(path));
            var content = AppFile.Read(path);
            CollectionAssert.AreEqual(container, content.Container);
            Assert.IsFalse(string.IsNullOrEmpty(content.Mineral));
            using var picture = AppPicture.Load(path);
            Assert.AreEqual(SdxlOptions.DefaultWidth, picture.Width);
            Assert.HasCount(1, Directory.GetFiles(directory));
        }
        finally {
            Directory.Delete(directory, recursive: true);
        }
    }
}
