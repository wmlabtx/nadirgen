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
    public void StonePrompts_AreVaried()
    {
        Assert.IsGreaterThan(300, StonePrompts.Stones.Distinct().Count());
        var rnd = new Random(1);
        var prompts = new List<string>(200);
        for (int i = 0; i < 200; i++) {
            string p = StonePrompts.Random(rnd, out _, out string code);
            Assert.IsTrue(code.Length >= 5 && code[0] is 'C' or 'E' or 'L' or 'F', $"unexpected code '{code}'");
            prompts.Add(p);
        }
        Assert.IsGreaterThan(190, prompts.Distinct().Count());
        var tokenizer = ClipTokenizer.Load(Path.Combine(Models, "sdxl-lightning-onnx", "tokenizer"));
        foreach (var p in prompts) {
            Assert.EndsWith(StonePrompts.Tail, p);
            var tokens = tokenizer.Encode(p);
            // If index 75 is already EOS, the prompt (including BOS + EOS) fit without truncation.
            Assert.AreEqual(ClipTokenizer.EosTokenId, tokens[ClipTokenizer.MaxLength - 2], $"prompt exceeded 77 CLIP tokens: {p}");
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
            string prompt = StonePrompts.Random(rnd, out _, out string code);
            var r = gen.Generate(prompt, opts);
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
