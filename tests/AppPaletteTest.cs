using System.Runtime.CompilerServices;
using nadirgen;
using nadirgen.diffusion;
using nadirgen.palette;

namespace tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AppPaletteTest
{
    public TestContext TestContext { get; set; } = null!;

    private static string SourceDir([CallerFilePath] string sourceFile = "") => Path.GetDirectoryName(sourceFile)!;

    // pb01..pb09 share a scene, pb10..pb14 have other palettes
    private static string Frame(int number)
    {
        var path = Path.Combine(SourceDir(), "images", "vectors", $"pb{number:00}.png");
        if (!File.Exists(path)) {
            Assert.Inconclusive($"no sample {path}");
        }

        return path;
    }

    private static float[] Vector(string path)
    {
        using var picture = AppPicture.Load(path);
        return AppPalette.GetVector(picture);
    }

    private static float[] Relit(string path, float stops)
    {
        using var picture = AppPicture.Load(path);
        var rgb = new byte[picture.Width * picture.Height * 3];
        float gain = MathF.Pow(2f, stops);
        for (int y = 0; y < picture.Height; y++) {
            var row = picture.Row(y);
            for (int x = 0; x < picture.Width * 3; x++) {
                float c = row[x] / 255f;
                c = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
                c = MathF.Min(1f, c * gain);
                c = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;
                // BGR to RGB
                rgb[y * picture.Width * 3 + x - x % 3 + 2 - x % 3] = (byte)(c * 255f + 0.5f);
            }
        }

        using var relit = AppPicture.Load(PngEncoder.EncodeRgb(rgb, picture.Width, picture.Height));
        return AppPalette.GetVector(relit);
    }

    [TestMethod]
    public void Distance_Report()
    {
        var folder = Path.Combine(SourceDir(), "images", "vectors");
        if (!File.Exists(Path.Combine(folder, "gab.jpg")) || !File.Exists(Path.Combine(folder, "pb01.png"))) {
            Assert.Inconclusive($"no samples in {folder}");
        }

        string[] Names(string pattern) =>
            [.. Directory.GetFiles(folder, pattern).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

        string[] gab = ["gab.jpg", .. Names("gab_*.jpg")];
        string[] pb = Names("pb*.png");
        var vectors = gab.Concat(pb).ToDictionary(name => name, name => Vector(Path.Combine(folder, name)));

        void Print(string query, IEnumerable<string> others)
        {
            Console.WriteLine($"distances from {query}");
            foreach (var name in others.Where(n => n != query)) {
                Console.WriteLine($"  {name,-20} {AppPalette.Distance(vectors[query], vectors[name]):0.000}");
            }
        }

        Print("gab.jpg", gab.Concat(pb));
        Print("pb01.png", pb.Concat(gab));
    }

    [TestMethod]
    public void GetVector_IsNormalizedAndRepeatable()
    {
        var vector = Vector(Frame(1));
        Assert.HasCount(AppPalette.Length, vector);
        Assert.AreEqual(1.0, vector.Sum(v => (double)v * v), 1e-5);
        Assert.IsTrue(vector.All(v => v >= 0));
        CollectionAssert.AreEqual(vector, Vector(Frame(1)));
        Assert.AreEqual(0f, AppPalette.Distance(vector, vector), 1e-5f);
    }

    [TestMethod]
    public void Distance_OfVectorsWithoutCommonColours_IsOne()
    {
        var first = new float[AppPalette.Length];
        var second = new float[AppPalette.Length];
        first[0] = 1;
        second[1] = 1;
        Assert.AreEqual(1f, AppPalette.Distance(first, second));
        Assert.ThrowsExactly<ArgumentException>(() => AppPalette.Distance(first, new float[3]));
    }

    [TestMethod]
    public void Distance_SameSceneIsCloserThanOtherPalettes()
    {
        var vectors = Enumerable.Range(1, 16).Select(i => Vector(Frame(i))).ToArray();
        var gaps = new List<float>();
        for (int q = 0; q < 9; q++) {
            float farthestSame = Enumerable.Range(0, 9).Where(i => i != q).Max(i => AppPalette.Distance(vectors[q], vectors[i]));
            float nearestOther = Enumerable.Range(9, 5).Min(i => AppPalette.Distance(vectors[q], vectors[i]));
            gaps.Add(nearestOther - farthestSame);
        }

        TestContext.WriteLine($"gap of pb01 {gaps[0]:0.000}, worst gap {gaps.Min():0.000}");
        TestContext.WriteLine("pb01: " + string.Join(" ", vectors.Select((v, i) => $"{i + 1:00}={AppPalette.Distance(vectors[0], v):0.000}")));
        Assert.IsGreaterThan(0f, gaps.Min());
    }

    [TestMethod]
    [DataRow(-1f)]
    [DataRow(-0.5f)]
    [DataRow(0.5f)]
    [DataRow(1f)]
    public void Distance_IsSmallAfterExposureChange(float stops)
    {
        float worst = Enumerable.Range(1, 9).Max(i => AppPalette.Distance(Vector(Frame(i)), Relit(Frame(i), stops)));
        TestContext.WriteLine($"{stops:+0.0;-0.0} stops: largest distance {worst:0.000}");
        Assert.IsLessThan(0.1f, worst);
    }
}
