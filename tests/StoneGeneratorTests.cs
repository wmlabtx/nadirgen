using nadirgen.diffusion;
using System.Runtime.CompilerServices;

namespace tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class StoneGeneratorTests
{
    public TestContext TestContext { get; set; } = null!;
    private static string SourceDir([CallerFilePath] string sourceFile = "") => Path.GetDirectoryName(sourceFile)!;
    private static string RepoRoot() => Path.GetDirectoryName(SourceDir())!;
    private static string Models => Path.Combine(RepoRoot(), "models");
    private static SdxlGenerator Load() => new(
        Path.Combine(Models, "sdxl-lightning-onnx"),
        tinyVaeDir: Path.Combine(Models, "taesdxl-onnx"));
    private static string ImagesDir() => Directory.CreateDirectory(Path.Combine(SourceDir(), "images", "sdxl")).FullName;
    private const int W = SdxlOptions.DefaultWidth, H = SdxlOptions.DefaultHeight;

    [TestMethod]
    public void StonePrompts_PartsOfAUnitDoNotOverlap()
    {
        CollectionAssert.AreEqual(Array.Empty<string>(), StonePrompts.Bases.Intersect(StonePrompts.SurfaceColors).ToArray());
        CollectionAssert.AreEqual(Array.Empty<string>(), StonePrompts.Bases.Intersect(StonePrompts.SurfaceProperties).ToArray());
        CollectionAssert.AreEqual(Array.Empty<string>(), StonePrompts.SurfaceColors.Intersect(StonePrompts.SurfaceProperties).ToArray());
        Assert.HasCount(StonePrompts.Bases.Length, StonePrompts.Bases.Distinct());
    }

    [TestMethod]
    public void StonePrompts_CoreEffectsAreEffects()
    {
        CollectionAssert.AreEqual(Array.Empty<string>(), StonePrompts.CoreEffects.Except(StonePrompts.Effects).ToArray());
    }

    [TestMethod]
    public void StonePrompts_AreRestoredFromTheCode()
    {
        var random = new Random(3);
        for (int i = 0; i < 100_000; i++) {
            var prompt = StonePrompts.Random(random, out _, out var code);
            Assert.AreEqual(prompt, StonePrompts.Restore(code));
        }
    }

    [TestMethod]
    public void StonePrompts_AreVaried()
    {
        Assert.IsGreaterThan(200, StonePrompts.Bases.Distinct().Count());
        var rnd = new Random(1);
        var tokenizer = ClipTokenizer.Load(Path.Combine(Models, "sdxl-lightning-onnx", "tokenizer"));
        var prompts = new List<string>(200);
        for (int i = 0; i < 200; i++) {
            string p = StonePrompts.Random(rnd, tokenizer.Fits, out _, out string code);
            Assert.IsTrue(code.Length % 4 == 0 && code.Length <= 52, $"unexpected code '{code}'");
            prompts.Add(p);
        }
        Assert.IsGreaterThan(100, prompts.Distinct().Count());
        foreach (var p in prompts) {
            Assert.EndsWith(StonePrompts.Tail, p);
            Assert.IsTrue(tokenizer.Fits(p), $"prompt exceeded 77 CLIP tokens: {p}");
        }
    }

    [TestMethod]
    public void StonePrompts_TooLongIsMadeAgain()
    {
        var rejected = new List<string>();
        var prompt = StonePrompts.Random(new Random(1), p => {
            if (rejected.Count == 3) return true;
            rejected.Add(p);
            return false;
        }, out _, out var code);
        Assert.HasCount(3, rejected);
        CollectionAssert.DoesNotContain(rejected, prompt);
        Assert.AreEqual(prompt, StonePrompts.Restore(code));

        var tokenizer = ClipTokenizer.Load(Path.Combine(Models, "sdxl-lightning-onnx", "tokenizer"));
        Assert.IsTrue(tokenizer.Fits(string.Join(' ', Enumerable.Repeat("stone", ClipTokenizer.MaxLength - 2))));
        Assert.IsFalse(tokenizer.Fits(string.Join(' ', Enumerable.Repeat("stone", ClipTokenizer.MaxLength - 1))));
    }

    [TestMethod]
    [TestCategory("Generation")]
    public void SavesBokehTextures()
    {
        const string material = "malachite";
        var random = new Random();
        using var texture = new nadirgen.AppTexture(Models);
        var dir = Directory.CreateDirectory(Path.Combine(SourceDir(), "images", "boke")).FullName;
        for (int i = 0; i < 10; i++) {
            int seed = random.Next();
            File.WriteAllBytes(Path.Combine(dir, $"{material}_{seed}.png"),
                texture.Generate(StonePrompts.SideView(material), seed));
        }
    }

    [TestMethod]
    [TestCategory("Generation")]
    public void SavesReliefTextures()
    {
        var random = new Random();
        using var texture = new nadirgen.AppTexture(Models);
        var dir = Directory.CreateDirectory(Path.Combine(SourceDir(), "images", "relief")).FullName;
        foreach (var material in StonePrompts.Bases.OrderBy(_ => random.Next()).Take(32)) {
            int seed = random.Next();
            File.WriteAllBytes(Path.Combine(dir, $"{material}_{seed}.png"),
                texture.Generate(StonePrompts.Relief(material), seed));
        }
    }

    [TestMethod]
    [TestCategory("Generation")]
    public void SavesRandomStoneTextures()
    {
        using var gen = Load();
        var opts = new SdxlOptions { Width = W, Height = H, Steps = 4 };
        gen.Generate("stone", opts with { Seed = 1 }); // cuDNN warm-up for this size

        var dir = ImagesDir();
        var rnd = new Random();
        var times = new List<double>();
        for (int i = 0; i < 32; i++) {
            var (r, _, code) = gen.GenerateCover(rnd, opts);
            var prompt = StonePrompts.Restore(code);
            times.Add(r.Total.TotalMilliseconds);
            string name = $"sdxl_{code}_{r.Seed}";
            float rotation = PaletteRemap.RandomRotation(rnd);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"),
                PngEncoder.EncodeRgb(PaletteRemap.Apply(r.Rgb, rotation), W, H));
            TestContext.WriteLine($"{r.Total.TotalMilliseconds:F0} ms (text {r.TextEncode.TotalMilliseconds:F0}, " +
                $"unet {r.Denoise.TotalMilliseconds:F0}, vae {r.Decode.TotalMilliseconds:F0}); recolor hue {float.RadiansToDegrees(rotation):+0;-0}° [{code}]\n  {prompt}");
        }
        TestContext.WriteLine($"median {times.Order().ElementAt(times.Count / 2):F0} ms");
        Assert.IsLessThan(3_000, times.Order().ElementAt(times.Count / 2), $"a {W}x{H} frame should take under 3 s");
    }
}
