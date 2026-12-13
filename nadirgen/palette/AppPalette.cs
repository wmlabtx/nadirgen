using System.IO;
using System.Numerics;
using nadirgen.diffusion;

namespace nadirgen.palette;

public static class AppPalette
{
    public const int Length = 1024;
    public const string CentroidsHash = "mcgbnbxpg2udv8uz";

    private const int Side = 256;
    private const float TargetLightness = 0.55f;
    private const float MinLightness = 0.05f;
    private const float Lambda = 0.5f;
    private const float Sigma = 0.018f;
    private const float Epsilon = 0.05f;

    // a squared distance this far beyond the nearest one gives a weight below Epsilon
    private static readonly float Reach = -2f * Sigma * Sigma * MathF.Log(Epsilon);

    private static readonly (float[] L, float[] A, float[] B) Centroids = LoadCentroids();

    public static float[] GetVector(AppPicture picture)
    {
        var bgr = Downscale(picture, out int width, out int height);

        var lab = new (float L, float A, float B)[width * height];
        double lightness = 0;
        for (int i = 0; i < lab.Length; i++) {
            lab[i] = PaletteRemap.ToOkLab(
                PaletteRemap.SrgbToLinear[bgr[i * 3 + 2]],
                PaletteRemap.SrgbToLinear[bgr[i * 3 + 1]],
                PaletteRemap.SrgbToLinear[bgr[i * 3]]);
            lightness += lab[i].L;
        }

        // exposure scales L, a and b by one factor, so one factor undoes it
        float k = MathF.Pow(TargetLightness / MathF.Max((float)(lightness / lab.Length), MinLightness), Lambda);

        // a histogram per row keeps the result independent of the thread schedule
        var rows = new float[height][];
        Parallel.For(0, height, y => {
            var histogram = new float[Length];
            for (int x = 0; x < width; x++) {
                var (l, a, b) = lab[y * width + x];
                AddPixel(histogram, l * k, a * k, b * k);
            }
            rows[y] = histogram;
        });

        var vector = new float[Length];
        foreach (var row in rows) {
            for (int i = 0; i < Length; i++) vector[i] += row[i];
        }

        double norm = 0;
        for (int i = 0; i < Length; i++) {
            // power 0.25 of the colour share
            vector[i] = MathF.Sqrt(MathF.Sqrt(vector[i] / lab.Length));
            norm += (double)vector[i] * vector[i];
        }

        float scale = (float)(1 / Math.Sqrt(norm));
        for (int i = 0; i < Length; i++) vector[i] *= scale;
        return vector;
    }

    // both vectors must be normalized
    public static float Distance(ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        if (first.Length != Length || second.Length != Length)
            throw new ArgumentException($"Palette vectors must have {Length} elements");

        float dot = 0;
        for (int i = 0; i < Length; i++) dot += first[i] * second[i];
        return Math.Clamp(1f - dot, 0f, 1f);
    }

    private static void AddPixel(float[] histogram, float l, float a, float b)
    {
        Span<float> distances = stackalloc float[Length];
        var minimum = new Vector<float>(float.MaxValue);
        for (int i = 0; i < Length; i += Vector<float>.Count) {
            var dl = new Vector<float>(Centroids.L, i) - new Vector<float>(l);
            var da = new Vector<float>(Centroids.A, i) - new Vector<float>(a);
            var db = new Vector<float>(Centroids.B, i) - new Vector<float>(b);
            var d = dl * dl + da * da + db * db;
            d.CopyTo(distances[i..]);
            minimum = Vector.Min(minimum, d);
        }

        float nearest = minimum[0];
        for (int i = 1; i < Vector<float>.Count; i++) nearest = MathF.Min(nearest, minimum[i]);

        Span<int> indices = stackalloc int[Length];
        Span<float> weights = stackalloc float[Length];
        int count = 0;
        float sum = 0;
        for (int i = 0; i < Length; i++) {
            if (distances[i] >= nearest + Reach) continue;

            float w = MathF.Max(0f, MathF.Exp((nearest - distances[i]) / (2f * Sigma * Sigma)) - Epsilon);
            indices[count] = i;
            weights[count++] = w;
            sum += w;
        }

        for (int i = 0; i < count; i++) histogram[indices[i]] += weights[i] / sum;
    }

    private static byte[] Downscale(AppPicture picture, out int width, out int height)
    {
        double ratio = Math.Min(1.0, (double)Side / Math.Max(picture.Width, picture.Height));
        width = Math.Max(1, (int)Math.Round(picture.Width * ratio));
        height = Math.Max(1, (int)Math.Round(picture.Height * ratio));

        var result = new byte[width * height * 3];
        for (int y = 0; y < height; y++) {
            int top = (int)((long)y * picture.Height / height);
            int bottom = (int)((long)(y + 1) * picture.Height / height);
            for (int x = 0; x < width; x++) {
                int left = (int)((long)x * picture.Width / width);
                int right = (int)((long)(x + 1) * picture.Width / width);

                long b = 0, g = 0, r = 0;
                for (int sy = top; sy < bottom; sy++) {
                    var row = picture.Row(sy);
                    for (int sx = left; sx < right; sx++) {
                        b += row[sx * 3];
                        g += row[sx * 3 + 1];
                        r += row[sx * 3 + 2];
                    }
                }

                long n = (long)(bottom - top) * (right - left);
                int offset = (y * width + x) * 3;
                result[offset] = (byte)((b + n / 2) / n);
                result[offset + 1] = (byte)((g + n / 2) / n);
                result[offset + 2] = (byte)((r + n / 2) / n);
            }
        }

        return result;
    }

    private static (float[] L, float[] A, float[] B) LoadCentroids()
    {
        using var stream = typeof(AppPalette).Assembly.GetManifestResourceStream($"oklab1024_{CentroidsHash}.bin")
            ?? throw new InvalidDataException("Palette resource is missing");
        using var reader = new BinaryReader(stream);

        var data = reader.ReadBytes(Length * 3 * sizeof(float));
        if (stream.Position != stream.Length || AppHash.GetHash(data) != CentroidsHash)
            throw new InvalidDataException("Palette resource is damaged");

        var l = new float[Length];
        var a = new float[Length];
        var b = new float[Length];
        for (int i = 0; i < Length; i++) {
            l[i] = BitConverter.ToSingle(data, i * 12);
            a[i] = BitConverter.ToSingle(data, i * 12 + 4);
            b[i] = BitConverter.ToSingle(data, i * 12 + 8);
        }

        return (l, a, b);
    }
}
