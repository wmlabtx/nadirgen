using System.IO;
using nadirgen.diffusion;

namespace nadirgen;

public sealed class AppTexture : IDisposable
{
    private static readonly SdxlOptions DefaultOptions = new() {
        Width = SdxlOptions.DefaultWidth,
        Height = SdxlOptions.DefaultHeight,
        Steps = 4
    };

    private readonly SdxlGenerator _generator;

    public AppTexture(string sdxlPath, string? tinyVaeDir = null, int deviceId = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sdxlPath);

        string baseDir;
        var nestedSdxl = Path.Combine(sdxlPath, "sdxl-lightning-onnx");
        if (Directory.Exists(nestedSdxl)) {
            baseDir = nestedSdxl;
            tinyVaeDir ??= ExistingDirOrNull(Path.Combine(sdxlPath, "taesdxl-onnx"));
        }
        else {
            baseDir = sdxlPath;
            var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(sdxlPath));
            if (tinyVaeDir is null && !string.IsNullOrEmpty(parent)) {
                tinyVaeDir = ExistingDirOrNull(Path.Combine(parent, "taesdxl-onnx"));
            }
        }

        _generator = new SdxlGenerator(baseDir, tinyVaeDir: tinyVaeDir, deviceId: deviceId);
    }

    public void WarmUp(SdxlOptions? options = null)
    {
        var opts = (options ?? DefaultOptions) with { Seed = 1 };
        _generator.Generate("stone", opts);
    }

    public (byte[] Png, string Mineral, string Fingerprint) Generate(
        SdxlOptions? options = null,
        Random? random = null,
        CancellationToken ct = default)
    {
        random ??= Random.Shared;
        var opts = options ?? DefaultOptions;
        var prompt = StonePrompts.Random(random, _generator.Fits, out var mineral, out var fingerprint);
        var result = _generator.Generate(prompt, opts, ct);
        var rotation = PaletteRemap.RandomRotation(random);
        var png = PngEncoder.EncodeRgb(PaletteRemap.Apply(result.Rgb, rotation), result.Width, result.Height);
        return (png, mineral, fingerprint);
    }

    // the same prompt and seed give the same picture: no random prompt and no hue rotation
    public byte[] Generate(string prompt, int seed, CancellationToken ct = default)
    {
        var result = _generator.Generate(prompt, DefaultOptions with { Seed = seed }, ct);
        return PngEncoder.EncodeRgb(result.Rgb, result.Width, result.Height);
    }

    public void Dispose() => _generator.Dispose();

    private static string? ExistingDirOrNull(string path) => Directory.Exists(path) ? path : null;
}
