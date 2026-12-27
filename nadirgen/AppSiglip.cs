using System.IO;
using System.Numerics.Tensors;
using Microsoft.ML.OnnxRuntime;

namespace nadirgen;

// SigLIP2 So400m NaFlex turns a picture into one normalized vector
public sealed class AppSiglip : IDisposable
{
    public const int Length = AppConsts.VectorSize;

    private const int Patch = 16;
    private const int MinSide = 256;
    private const int MaxSide = 2048;
    private const double Area = 512 * 512;

    private readonly InferenceSession _session;

    public AppSiglip(string modelsPath)
    {
        using var options = new SessionOptions { LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR };
        using var cuda = new OrtCUDAProviderOptions();
        // the video memory is shared with the generator of covers
        cuda.UpdateOptions(new Dictionary<string, string> { ["device_id"] = "0", ["arena_extend_strategy"] = "kSameAsRequested", ["cudnn_conv_algo_search"] = "HEURISTIC" });
        options.AppendExecutionProvider_CUDA(cuda);
        _session = new InferenceSession(Path.Combine(modelsPath, "siglip2-so400m-naflex-onnx", "model.onnx"), options);
    }

    // the sum over four rotations does not depend on the rotation of the picture
    public float[] GetVector(AppPicture picture)
    {
        var (width, height) = GetSize(picture.Width, picture.Height);
        var upright = Resize(picture, width, height);
        var turned = Rotate90(upright, width, height);

        var vector = new float[Length];
        AddSummaries(vector, [.. upright, .. Rotate180(upright)], width, height);
        AddSummaries(vector, [.. turned, .. Rotate180(turned)], height, width);
        Normalize(vector);
        return vector;
    }

    // both vectors must be normalized; the result is from 0 to 2
    public static float Distance(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        return 1f - TensorPrimitives.Dot(first, second);
    }

    public void Dispose() => _session.Dispose();

    public static (int Width, int Height) GetSize(int width, int height)
    {
        var scale = Math.Sqrt(Area / ((double)width * height));
        int Fit(int side) => Math.Clamp((int)Math.Round(side * scale / Patch) * Patch, MinSide, MaxSide);
        return (Fit(width), Fit(height));
    }

    private void AddSummaries(float[] sum, float[] pixels, int width, int height)
    {
        using var input = OrtValue.CreateTensorValueFromMemory(pixels, [pixels.Length / (3 * width * height), 3, height, width]);
        using var options = new RunOptions();
        using var results = _session.Run(options, ["pixel_values"], [input], ["summary"]);
        var summaries = results[0].GetTensorDataAsSpan<float>();
        for (var i = 0; i < summaries.Length; i += Length) {
            var summary = summaries.Slice(i, Length).ToArray();
            Normalize(summary);
            TensorPrimitives.Add(sum, summary, sum);
        }
    }

    private static void Normalize(Span<float> vector) =>
        TensorPrimitives.Divide(vector, TensorPrimitives.Norm(vector), vector);

    // BGR bytes to R, G and B planes from 0 to 1
    private static float[] Resize(AppPicture picture, int width, int height)
    {
        var columns = GetFilter(picture.Width, width);
        var rows = GetFilter(picture.Height, height);

        var stride = width * 3;
        var narrow = new float[picture.Height * stride];
        Parallel.For(0, picture.Height, y => {
            var source = picture.Row(y);
            var target = narrow.AsSpan(y * stride, stride);
            for (var x = 0; x < width; x++) {
                var (start, weights) = columns[x];
                float b = 0, g = 0, r = 0;
                for (var i = 0; i < weights.Length; i++) {
                    var offset = (start + i) * 3;
                    b += source[offset] * weights[i];
                    g += source[offset + 1] * weights[i];
                    r += source[offset + 2] * weights[i];
                }

                target[x * 3] = b;
                target[x * 3 + 1] = g;
                target[x * 3 + 2] = r;
            }
        });

        var plane = width * height;
        var result = new float[plane * 3];
        Parallel.For(0, height, y => {
            var (start, weights) = rows[y];
            var line = new float[stride];
            for (var i = 0; i < weights.Length; i++) {
                TensorPrimitives.MultiplyAdd(narrow.AsSpan((start + i) * stride, stride), weights[i], line, line);
            }

            for (var x = 0; x < width; x++) {
                var offset = y * width + x;
                result[offset] = line[x * 3 + 2] / 255f;
                result[offset + plane] = line[x * 3 + 1] / 255f;
                result[offset + plane * 2] = line[x * 3] / 255f;
            }
        });

        return result;
    }

    // triangle filter: smooths when shrinking, linear interpolation when enlarging
    private static (int Start, float[] Weights)[] GetFilter(int source, int target)
    {
        var scale = (double)source / target;
        var support = Math.Max(scale, 1);
        var filter = new (int, float[])[target];
        for (var i = 0; i < target; i++) {
            var center = (i + 0.5) * scale;
            var start = Math.Max(0, (int)Math.Floor(center - support));
            var end = Math.Min(source, (int)Math.Ceiling(center + support));
            var weights = new float[end - start];
            for (var j = 0; j < weights.Length; j++) {
                weights[j] = (float)Math.Max(0, 1 - Math.Abs(start + j + 0.5 - center) / support);
            }

            TensorPrimitives.Divide(weights, TensorPrimitives.Sum(weights), weights);
            filter[i] = (start, weights);
        }

        return filter;
    }

    // clockwise, the result is height x width
    private static float[] Rotate90(float[] pixels, int width, int height)
    {
        var plane = width * height;
        var result = new float[pixels.Length];
        for (var c = 0; c < pixels.Length; c += plane) {
            for (var y = 0; y < height; y++) {
                for (var x = 0; x < width; x++) {
                    result[c + x * height + height - 1 - y] = pixels[c + y * width + x];
                }
            }
        }

        return result;
    }

    private static float[] Rotate180(float[] pixels)
    {
        var plane = pixels.Length / 3;
        var result = (float[])pixels.Clone();
        for (var c = 0; c < 3; c++) {
            result.AsSpan(c * plane, plane).Reverse();
        }

        return result;
    }
}
