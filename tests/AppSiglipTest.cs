using System.Text.RegularExpressions;
using nadirgen;
using nadirgen.diffusion;

namespace tests;

[TestClass]
[DoNotParallelize]
[OSCondition(OperatingSystems.Windows)]
public class AppSiglipTest
{
    private static readonly string Models = Path.Combine(TestData.RepoRoot(), "models");
    private static readonly string Samples = Path.Combine(TestData.RepoRoot(), "tests", "images");

    private static AppSiglip Create()
    {
        if (!File.Exists(Path.Combine(Models, "siglip2-so400m-naflex-onnx", "model.onnx"))) {
            Assert.Inconclusive($"no model in {Models}");
        }

        return new AppSiglip(Models);
    }

    // gains of linear light, as if the lamp was changed
    private static AppPicture Relight(AppPicture picture, float red, float green, float blue)
    {
        byte[] Curve(float gain) => [.. Enumerable.Range(0, 256).Select(i => {
            var c = i / 255f;
            c = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
            c = MathF.Min(1f, c * gain);
            c = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;
            return (byte)(c * 255f + 0.5f);
        })];

        var (r, g, b) = (Curve(red), Curve(green), Curve(blue));
        var bgr = picture.Pixels;
        var rgb = new byte[bgr.Length];
        for (var i = 0; i < rgb.Length; i += 3) {
            rgb[i] = r[bgr[i + 2]];
            rgb[i + 1] = g[bgr[i + 1]];
            rgb[i + 2] = b[bgr[i]];
        }

        return AppPicture.Load(PngEncoder.EncodeRgb(rgb, picture.Width, picture.Height));
    }

    private static AppPicture ToGray(AppPicture picture)
    {
        var bgr = picture.Pixels;
        var rgb = new byte[bgr.Length];
        for (var i = 0; i < rgb.Length; i += 3) {
            rgb.AsSpan(i, 3).Fill((byte)(0.114f * bgr[i] + 0.587f * bgr[i + 1] + 0.299f * bgr[i + 2] + 0.5f));
        }

        return AppPicture.Load(PngEncoder.EncodeRgb(rgb, picture.Width, picture.Height));
    }

    [TestMethod]
    public void GetVector_DoesNotDependOnRotation()
    {
        using var siglip = Create();
        using var picture = AppPicture.Load(Path.Combine(Samples, "stones", "malachite_1.png"));
        var vector = siglip.GetVector(picture);
        Assert.HasCount(AppSiglip.Length, vector);
        foreach (var mode in new[] { RotateMode.Rotate90, RotateMode.Rotate180, RotateMode.Rotate270 }) {
            using var rotated = picture.Orient(mode, FlipMode.None);
            Assert.IsLessThan(0.001f, AppSiglip.Distance(vector, siglip.GetVector(rotated)));
        }
    }

    [TestMethod]
    public void Light_Report()
    {
        var folder = Path.Combine(Samples, "objects");
        string[] files = Directory.Exists(folder) ? [.. Directory.GetFiles(folder, "*.png").Order(StringComparer.Ordinal)] : [];
        if (files.Length < 2) {
            Assert.Inconclusive($"no samples in {folder}");
        }

        using var siglip = Create();
        var pictures = files.Select(file => AppPicture.Load(file)).ToArray();
        var minerals = files.Select(file => Regex.Replace(Path.GetFileNameWithoutExtension(file), @"_way\d+_\d+$", string.Empty)).ToArray();
        (string Title, Func<AppPicture, AppPicture> Change)[] lights = [
            ("gray", ToGray),
            ("-1 stop", picture => Relight(picture, 0.5f, 0.5f, 0.5f)),
            ("+1 stop", picture => Relight(picture, 2f, 2f, 2f)),
            ("slightly warm", picture => Relight(picture, 1.15f, 1f, 0.8f)),
            ("warm", picture => Relight(picture, 1.4f, 1f, 0.55f)),
            ("cold", picture => Relight(picture, 0.7f, 1f, 1.4f))
        ];

        var originals = pictures.Select(siglip.GetVector).ToArray();
        var all = Enumerable.Range(0, pictures.Length);
        var nearest = all.Select(i => all.Where(j => j != i).Min(j => AppSiglip.Distance(originals[i], originals[j]))).Order().ToArray();
        Console.WriteLine($"another picture is not closer than {nearest[0]:0.000}, median {nearest[nearest.Length / 2]:0.000}");
        foreach (var (name, change) in lights) {
            var relit = pictures.Select(picture => {
                using var changed = change(picture);
                return siglip.GetVector(changed);
            }).ToArray();
            var own = all.Select(i => AppSiglip.Distance(relit[i], originals[i])).Order().ToArray();
            var found = all.Count(i => all.MinBy(j => AppSiglip.Distance(relit[i], originals[j])) == i);
            var same = all.Count(i => minerals[all.Where(j => j != i).MinBy(j => AppSiglip.Distance(relit[i], originals[j]))] == minerals[i]);
            if (name == "gray") {
                foreach (var i in all) {
                    var closer = all.Where(j => AppSiglip.Distance(relit[i], originals[j]) < AppSiglip.Distance(relit[i], originals[i])).ToArray();
                    if (closer.Length > 0) {
                        var first = closer.MinBy(j => AppSiglip.Distance(relit[i], originals[j]));
                        Console.WriteLine($"    lost {Path.GetFileNameWithoutExtension(files[i])} {AppSiglip.Distance(relit[i], originals[i]):0.000}, place {closer.Length + 1}, first {Path.GetFileNameWithoutExtension(files[first])} {AppSiglip.Distance(relit[i], originals[first]):0.000}");
                    }
                }
            }

            Console.WriteLine($"  {name,-14} own median {own[own.Length / 2]:0.000} worst {own[^1]:0.000}, finds itself {found} of {files.Length}, nearest other is the same mineral {same}");
        }
    }

    [TestMethod]
    public void GetSize_FitsTheModel()
    {
        for (var width = 1; width <= 8000; width += 37) {
            for (var height = 1; height <= 8000; height += 41) {
                var (w, h) = AppSiglip.GetSize(width, height);
                Assert.IsTrue(w % 16 == 0 && h % 16 == 0 && w is >= 256 and <= 2048 && h is >= 256 and <= 2048,
                    $"{width}x{height} gives {w}x{h}");
            }
        }

        Assert.AreEqual((624, 416), AppSiglip.GetSize(6000, 4000));
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(60, 40)]
    [DataRow(3000, 60)]
    [DataRow(6000, 4000)]
    public void GetVector_TakesAnySize(int width, int height)
    {
        using var siglip = Create();
        using var picture = AppPicture.Load(PngEncoder.EncodeRgb(new byte[width * height * 3], width, height));
        Assert.IsTrue(siglip.GetVector(picture).All(float.IsFinite));
    }

    private static Dictionary<string, float[]> Encode(IEnumerable<string> files)
    {
        using var siglip = Create();
        return files.ToDictionary(file => Path.GetFileName(file), file => {
            using var picture = AppPicture.Load(file);
            return siglip.GetVector(picture);
        });
    }

    [TestMethod]
    [DataRow("objects")]
    public void ClosestPairs_Report(string folder)
    {
        var path = Path.Combine(Samples, folder);
        string[] files = Directory.Exists(path) ? [.. Directory.GetFiles(path, "*.png").Order(StringComparer.Ordinal)] : [];
        if (files.Length < 2) {
            Assert.Inconclusive($"no samples in {path}");
        }

        // "albite in slate_way1_3.png" is a picture of "albite in slate"
        static string GetMineral(string name) => Regex.Replace(name, @"(_way\d+)?_\d+\.png$", string.Empty);

        static string GetForm(string name) => Regex.Match(name, @"_way\d+").Value;

        var vectors = Encode(files);
        string[] names = [.. vectors.Keys];
        float Distance(string x, string y) => AppSiglip.Distance(vectors[x], vectors[y]);
        var pairs = names.SelectMany((name, i) => names.Skip(i + 1).Select(other => (Distance: Distance(name, other), First: name, Second: other)))
            .OrderBy(pair => pair.Distance)
            .ToArray();
        int CountSame(int count) => pairs.Take(count).Count(pair => GetMineral(pair.First) == GetMineral(pair.Second));
        var nearest = names.Count(name => GetMineral(names.Where(other => other != name).MinBy(other => Distance(name, other))!) == GetMineral(name));
        Console.WriteLine($"same mineral in {CountSame(10)} of 10, {CountSame(20)} of 20, {CountSame(50)} of 50 closest pairs, nearest is the same for {nearest} of {names.Length}");

        // the same mineral in another form against another mineral in the same form
        var triples = names.SelectMany(name => names.Where(other => other != name && GetMineral(other) == GetMineral(name))
            .SelectMany(same => names.Where(other => GetMineral(other) != GetMineral(name) && GetForm(other).Length > 0 && GetForm(other) == GetForm(name))
                .Select(form => Distance(name, same) < Distance(name, form)))).ToArray();
        if (triples.Length > 0) {
            Console.WriteLine($"mineral is closer than form in {100.0 * triples.Count(closer => closer) / triples.Length:0}% of {triples.Length}");
        }

        foreach (var pair in pairs.Take(20)) {
            Console.WriteLine($"  {pair.Distance:0.000} {(GetMineral(pair.First) == GetMineral(pair.Second) ? ' ' : 'x')} {pair.First} | {pair.Second}");
        }
    }

    [TestMethod]
    public void Distance_Report()
    {
        var folder = Path.Combine(Samples, "vectors");
        if (!File.Exists(Path.Combine(folder, "gab.jpg")) || !File.Exists(Path.Combine(folder, "pb01.png"))) {
            Assert.Inconclusive($"no samples in {folder}");
        }

        string[] Names(string pattern) =>
            [.. Directory.GetFiles(folder, pattern).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

        string[] gab = ["gab.jpg", .. Names("gab_*.jpg")];
        string[] pb = Names("pb*.png");
        var vectors = Encode(gab.Concat(pb).Select(name => Path.Combine(folder, name)));
        float Distance(string x, string y) => AppSiglip.Distance(vectors[x], vectors[y]);

        // how often a stranger is closer to the query than a relative
        void PrintErrors(string title, string[] relatives, string[] strangers)
        {
            var errors = relatives.Sum(query => relatives.Where(name => name != query)
                .Sum(relative => strangers.Count(stranger => Distance(query, stranger) <= Distance(query, relative))));
            Console.WriteLine($"{title}: {errors} errors of {relatives.Length * (relatives.Length - 1) * strangers.Length}");
        }

        PrintErrors("gab", gab, pb);
        PrintErrors("pb01..pb09", pb[..9], pb[9..]);

        void Print(string query, IEnumerable<string> others)
        {
            Console.WriteLine($"distances from {query}");
            foreach (var name in others.Where(n => n != query)) {
                Console.WriteLine($"  {name,-22} {Distance(query, name):0.000}");
            }
        }

        Print("gab.jpg", gab.Concat(pb));
        Print("pb01.png", pb.Concat(gab));
    }
}
