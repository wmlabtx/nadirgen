using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Diagnostics;
using System.IO;
using System.Windows.Documents;

namespace nadirgen.diffusion;

public sealed record SdxlOptions
{
    public const int DefaultWidth = 1344, DefaultHeight = 768;
    public int Width { get; init; } = DefaultWidth;
    public int Height { get; init; } = DefaultHeight;
    public int Steps { get; init; } = 4;
    public int? Seed { get; init; }
    public bool FastDecode { get; init; } = true;
}

public sealed class SdxlGenerator : IDisposable
{
    private const float VaeScalingFactor = 0.13025f;
    private const int LatentChannels = 4;
    private const int TrainSteps = 1000;

    private readonly ClipTokenizer _tokenizer;
    private readonly InferenceSession _textEncoder1, _textEncoder2, _unet, _vaeDecoder;
    private readonly InferenceSession? _vaeEncoder, _taeEncoder, _taeDecoder;
    private readonly bool _te1Int32, _unetHalf;
    private readonly double[] _alphasCumprod = new double[TrainSteps];
    private readonly Lock _gate = new();

    public bool Fits(string prompt) => _tokenizer.Fits(prompt);

    // a picture which fails the check is thrown away together with its prompt
    public (GenerationResult Image, string Mineral, string Fingerprint) GenerateCover(Random random,
        SdxlOptions? options = null, CancellationToken ct = default) =>
        CoverCheck.FirstAccepted(() => {
            var prompt = StonePrompts.Random(random, Fits, out var mineral, out var fingerprint);
            return (Image: Generate(prompt, options, ct), Mineral: mineral, Fingerprint: fingerprint);
        }, cover => CoverCheck.IsAccepted(cover.Image.Rgb, cover.Image.Width, cover.Image.Height));

    public SdxlGenerator(string baseDir, string? unetPath = null, string? vaeEncoderPath = null, string? tinyVaeDir = null,
        int deviceId = 0)
    {
        _tokenizer = ClipTokenizer.Load(Path.Combine(baseDir, "tokenizer"));
        // 8 threads: with the default (all 24 cores, E-cores too) the text encoders are three times slower
        using var cpu = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, IntraOpNumThreads = 8 };
        using var gpu = CreateCudaOptions(deviceId);

        _textEncoder1 = new InferenceSession(Path.Combine(baseDir, "text_encoder", "model.onnx"), cpu);
        _textEncoder2 = new InferenceSession(Path.Combine(baseDir, "text_encoder_2", "model.onnx"), cpu);
        _unet = new InferenceSession(unetPath ?? Path.Combine(baseDir, "unet", "model.onnx"), gpu);
        _vaeDecoder = new InferenceSession(Path.Combine(baseDir, "vae_decoder", "model.onnx"), gpu);
        vaeEncoderPath ??= Path.Combine(baseDir, "vae_encoder", "model.onnx");
        if (File.Exists(vaeEncoderPath)) _vaeEncoder = new InferenceSession(vaeEncoderPath, gpu);
        if (tinyVaeDir is not null) {
            _taeEncoder = new InferenceSession(Path.Combine(tinyVaeDir, "vae_encoder", "model.onnx"), gpu);
            _taeDecoder = new InferenceSession(Path.Combine(tinyVaeDir, "vae_decoder", "model.onnx"), gpu);
        }

        _te1Int32 = _textEncoder1.InputMetadata["input_ids"].ElementDataType == TensorElementType.Int32;
        _unetHalf = _unet.InputMetadata["sample"].ElementDataType == TensorElementType.Float16;

        double s0 = Math.Sqrt(0.00085), s1 = Math.Sqrt(0.012), cumprod = 1.0;
        for (int i = 0; i < TrainSteps; i++) {
            double sb = s0 + (s1 - s0) * i / (TrainSteps - 1);
            cumprod *= 1.0 - sb * sb;
            _alphasCumprod[i] = cumprod;
        }
    }

    public bool CanImg2Img => _vaeEncoder is not null || _taeEncoder is not null;

    public GenerationResult Generate(string prompt, SdxlOptions? options = null, CancellationToken ct = default) =>
        Run(prompt, options ?? new SdxlOptions(), null, 1f, ct);

    // strength 0 keeps the input, 1 ignores it
    public GenerationResult Img2Img(string prompt, ReadOnlySpan<byte> rgb, float strength, SdxlOptions? options = null,
        CancellationToken ct = default)
    {
        if (!CanImg2Img) throw new InvalidOperationException("img2img needs an SDXL VAE encoder or TAESDXL");
        options ??= new SdxlOptions();
        if (rgb.Length != options.Width * options.Height * 3) throw new ArgumentException("rgb must be Width x Height x 3 bytes");
        return Run(prompt, options, rgb.ToArray(), Math.Clamp(strength, 0.05f, 1f), ct);
    }

    private GenerationResult Run(string prompt, SdxlOptions o, byte[]? init, float strength, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        if (o.Width % 64 != 0 || o.Height % 64 != 0) throw new ArgumentException("Width and Height must be multiples of 64");
        lock (_gate) {
            int seed = o.Seed ?? Random.Shared.Next();
            var rng = new GaussianRandom(seed);
            var sw = Stopwatch.StartNew();

            var (hidden, pooled) = EncodePrompt(prompt);
            var tText = sw.Elapsed;

            // Euler, trailing spacing: t = 999, 749, 499, 249 for 4 steps; sigma = sqrt((1 - a) / a).
            int steps = Math.Max(1, o.Steps);
            var timesteps = new long[steps];
            var sigmas = new double[steps + 1];
            for (int i = 0; i < steps; i++) {
                timesteps[i] = (long)Math.Round(TrainSteps - i * (double)TrainSteps / steps) - 1;
                double a = _alphasCumprod[timesteps[i]];
                sigmas[i] = Math.Sqrt((1 - a) / a);
            }
            int start = 0;

            int lh = o.Height / 8, lw = o.Width / 8;
            long[] latentShape = [1, LatentChannels, lh, lw];
            var latents = new float[LatentChannels * lh * lw];
            if (init is null) {
                for (int i = 0; i < latents.Length; i++) latents[i] = (float)(rng.Next() * sigmas[0]);
            }
            else {
                start = Math.Clamp(steps - (int)Math.Round(steps * strength), 0, steps - 1);
                latents = Encode(init, o.Width, o.Height);
                for (int i = 0; i < latents.Length; i++) latents[i] += (float)(rng.Next() * sigmas[start]);
            }

            float[] timeIds = [o.Height, o.Width, 0, 0, o.Height, o.Width];
            using var hiddenValue = CreateTensor(hidden, [1, ClipTokenizer.MaxLength, 2048], _unetHalf);
            using var pooledValue = CreateTensor(pooled, [1, 1280], _unetHalf);
            using var timeIdsValue = CreateTensor(timeIds, [1, 6], _unetHalf);
            using var runOptions = new RunOptions();
            var scaled = new float[latents.Length];

            for (int step = start; step < steps; step++) {
                ct.ThrowIfCancellationRequested();
                double sigma = sigmas[step];
                float inScale = (float)(1.0 / Math.Sqrt(sigma * sigma + 1));
                for (int i = 0; i < latents.Length; i++) scaled[i] = latents[i] * inScale;

                using var sampleValue = CreateTensor(scaled, latentShape, _unetHalf);
                using var tValue = OrtValue.CreateTensorValueFromMemory(new[] { timesteps[step] }, [1]);
                // After the last step give the UNet's activations back, so the VAE has room.
                using var stepOptions = step == steps - 1 ? ShrinkingRunOptions() : null;
                using var outputs = _unet.Run(stepOptions ?? runOptions,
                    ["sample", "timestep", "encoder_hidden_states", "text_embeds", "time_ids"],
                    [sampleValue, tValue, hiddenValue, pooledValue, timeIdsValue], ["out_sample"]);
                var eps = ReadFloats(outputs[0]);

                // Euler step on the ODE dx/dsigma = eps.
                float dt = (float)(sigmas[step + 1] - sigma);
                for (int i = 0; i < latents.Length; i++) latents[i] += eps[i] * dt;
            }
            var tDenoise = sw.Elapsed;

            byte[] rgb;
            if (o.FastDecode && _taeDecoder is not null)
                rgb = DecodeTiny(latents, latentShape, o.Width, o.Height); // TAESDXL takes UNet latents as they are
            else {
                for (int i = 0; i < latents.Length; i++) latents[i] /= VaeScalingFactor;
                rgb = Decode(latents, latentShape, o.Width, o.Height);
            }
            var tDecode = sw.Elapsed;
            var png = PngEncoder.EncodeRgb(rgb, o.Width, o.Height);
            return new GenerationResult(png, seed, o.Width, o.Height, tText, tDenoise - tText, tDecode - tDenoise) { Rgb = rgb };
        }
    }

    private (float[] hidden, float[] pooled) EncodePrompt(string prompt)
    {
        using var runOptions = new RunOptions();
        var ids1 = _tokenizer.Encode(prompt);
        using var in1 = _te1Int32
            ? OrtValue.CreateTensorValueFromMemory(ids1, [1, ClipTokenizer.MaxLength])
            : OrtValue.CreateTensorValueFromMemory(ids1.Select(i => (long)i).ToArray(), [1, ClipTokenizer.MaxLength]);
        using var out1 = _textEncoder1.Run(runOptions, ["input_ids"], [in1], ["hidden_states.11"]);
        var h1 = ReadFloats(out1[0]);

        var ids2 = _tokenizer.Encode(prompt, padId: 0).Select(i => (long)i).ToArray();
        using var in2 = OrtValue.CreateTensorValueFromMemory(ids2, [1, ClipTokenizer.MaxLength]);
        using var out2 = _textEncoder2.Run(runOptions, ["input_ids"], [in2], ["hidden_states.31", "text_embeds"]);
        var h2 = ReadFloats(out2[0]);
        var pooled = ReadFloats(out2[1]);

        var hidden = new float[ClipTokenizer.MaxLength * 2048];
        for (int t = 0; t < ClipTokenizer.MaxLength; t++) {
            Array.Copy(h1, t * 768, hidden, t * 2048, 768);
            Array.Copy(h2, t * 1280, hidden, t * 2048 + 768, 1280);
        }
        return (hidden, pooled);
    }

    private float[] Encode(byte[] rgb, int width, int height)
    {
        int plane = width * height;
        var image = new float[plane * 3];
        for (int p = 0; p < plane; p++)
            for (int c = 0; c < 3; c++)
                image[c * plane + p] = rgb[p * 3 + c] / 127.5f - 1f;
        // The full encoder when present; otherwise TAESDXL, whose latents are already in UNet scale.
        var encoder = _vaeEncoder ?? _taeEncoder!;
        bool half = encoder.InputMetadata.Values.First().ElementDataType == TensorElementType.Float16;
        using var input = CreateTensor(image, [1, 3, height, width], half);
        using var runOptions = ShrinkingRunOptions();
        using var outputs = encoder.Run(runOptions, [encoder.InputMetadata.Keys.First()], [input],
            [encoder.OutputMetadata.Keys.First()]);
        var latents = ReadFloats(outputs[0]);
        int size = LatentChannels * plane / 64;
        if (latents.Length == 2 * size) latents = latents[..size]; // mean of (mean, logvar)
        if (encoder == _vaeEncoder)
            for (int i = 0; i < latents.Length; i++) latents[i] *= VaeScalingFactor;
        return latents;
    }

    // tiled: a whole 1024 px image spills an 8 GB card into shared memory
    private byte[] Decode(float[] latents, long[] latentShape, int width, int height) =>
        DecodeTiled(_vaeDecoder, latents, latentShape, width, height, tileSize: 64, overlap: 16);

    // tiled to keep VRAM low; the receptive field is bounded, so an 8-latent overlap leaves no seams
    private byte[] DecodeTiny(float[] latents, long[] latentShape, int width, int height) =>
        DecodeTiled(_taeDecoder!, latents, latentShape, width, height, tileSize: 48, overlap: 8);

    private byte[] DecodeTiled(InferenceSession decoder, float[] latents, long[] latentShape, int width, int height,
        int tileSize, int overlap)
    {
        int Tile = tileSize, Overlap = overlap;
        const int Scale = 8;
        int lh = (int)latentShape[2], lw = (int)latentShape[3];
        int plane = width * height;
        var acc = new float[plane * 3];
        var weight = new float[plane];
        bool half = decoder.InputMetadata.Values.First().ElementDataType == TensorElementType.Float16;

        foreach (int ty in TileStarts(lh, Tile, Overlap))
            foreach (int tx in TileStarts(lw, Tile, Overlap)) {
                int th = Math.Min(Tile, lh), tw = Math.Min(Tile, lw);
                var tile = new float[LatentChannels * th * tw];
                for (int c = 0; c < LatentChannels; c++)
                    for (int y = 0; y < th; y++)
                        Array.Copy(latents, (c * lh + ty + y) * lw + tx, tile, (c * th + y) * tw, tw);

                using var input = CreateTensor(tile, [1, LatentChannels, th, tw], half);
                using var runOptions = ShrinkingRunOptions();
                using var outputs = decoder.Run(runOptions, ["latent_sample"], [input], ["sample"]);
                var image = ReadFloats(outputs[0]); // [1, 3, th*8, tw*8]

                int ph = th * Scale, pw = tw * Scale, ramp = Overlap * Scale;
                for (int y = 0; y < ph; y++) {
                    // Ramps only on sides that overlap a neighbour, so image borders keep full weight.
                    float wy = Ramp(y, ph, ramp, ty > 0, ty + th < lh);
                    for (int x = 0; x < pw; x++) {
                        float w = wy * Ramp(x, pw, ramp, tx > 0, tx + tw < lw);
                        int p = (ty * Scale + y) * width + tx * Scale + x;
                        weight[p] += w;
                        for (int c = 0; c < 3; c++) acc[c * plane + p] += image[(c * ph + y) * pw + x] * w;
                    }
                }
            }

        var rgb = new byte[plane * 3];
        for (int p = 0; p < plane; p++)
            for (int c = 0; c < 3; c++)
                rgb[p * 3 + c] = (byte)Math.Round(Math.Clamp(acc[c * plane + p] / weight[p] / 2f + 0.5f, 0f, 1f) * 255f);
        return rgb;
    }



    private static IEnumerable<int> TileStarts(int size, int tile, int overlap)
    {
        if (size <= tile) { yield return 0; yield break; }
        for (int p = 0; ; p += tile - overlap) {
            if (p + tile >= size) { yield return size - tile; yield break; }
            yield return p;
        }
    }

    private static float Ramp(int i, int n, int ramp, bool fadeIn, bool fadeOut)
    {
        float w = 1f;
        if (fadeIn && i < ramp) w = Math.Min(w, (i + 0.5f) / ramp);
        if (fadeOut && i >= n - ramp) w = Math.Min(w, (n - i - 0.5f) / ramp);
        return w;
    }

    private static RunOptions ShrinkingRunOptions()
    {
        var options = new RunOptions();
        options.AddRunConfigEntry("memory.enable_memory_arena_shrinkage", "gpu:0");
        return options;
    }

    private static OrtValue CreateTensor(float[] data, long[] shape, bool half)
    {
        if (!half) return OrtValue.CreateTensorValueFromMemory(data, shape);
        var h = new Float16[data.Length];
        for (int i = 0; i < data.Length; i++) h[i] = (Float16)data[i];
        return OrtValue.CreateTensorValueFromMemory(h, shape);
    }

    private static float[] ReadFloats(OrtValue value)
    {
        if (value.GetTensorTypeAndShape().ElementDataType != TensorElementType.Float16)
            return value.GetTensorDataAsSpan<float>().ToArray();
        var h = value.GetTensorDataAsSpan<Float16>();
        var f = new float[h.Length];
        for (int i = 0; i < h.Length; i++) f[i] = (float)h[i];
        return f;
    }

    private static SessionOptions CreateCudaOptions(int deviceId)
    {
        var options = new SessionOptions {
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
        };
        using var cuda = new OrtCUDAProviderOptions();
        cuda.UpdateOptions(new Dictionary<string, string> {
            ["device_id"] = deviceId.ToString(),
            ["arena_extend_strategy"] = "kSameAsRequested",
            ["cudnn_conv_algo_search"] = "HEURISTIC",
        });
        options.AppendExecutionProvider_CUDA(cuda);
        return options;
    }

    public void Dispose()
    {
        _textEncoder1.Dispose();
        _textEncoder2.Dispose();
        _unet.Dispose();
        _vaeDecoder.Dispose();
        _vaeEncoder?.Dispose();
        _taeEncoder?.Dispose();
        _taeDecoder?.Dispose();
    }

    private sealed class GaussianRandom(int seed)
    {
        private readonly Random _random = new(seed);
        private float? _spare;

        public float Next()
        {
            if (_spare is { } s) { _spare = null; return s; }
            double u1 = 1.0 - _random.NextDouble(), u2 = _random.NextDouble();
            double r = Math.Sqrt(-2.0 * Math.Log(u1)), theta = 2.0 * Math.PI * u2;
            _spare = (float)(r * Math.Sin(theta));
            return (float)(r * Math.Cos(theta));
        }
    }
}
