namespace nadirgen.diffusion;

public static class PaletteRemap
{
    public static float RandomRotation(Random rnd) => (rnd.NextSingle() * 2f - 1f) * MathF.PI;

    public static byte[] Apply(ReadOnlySpan<byte> rgb, float rotation)
    {
        float cos = MathF.Cos(rotation), sin = MathF.Sin(rotation);
        var src = rgb.ToArray();
        var dst = new byte[src.Length];
        Parallel.For(0, src.Length / 3, i =>
        {
            var (l, a, b) = ToOkLab(SrgbToLinear[src[i * 3]], SrgbToLinear[src[i * 3 + 1]], SrgbToLinear[src[i * 3 + 2]]);
            var (r, g, bb) = InGamut(l, cos * a - sin * b, sin * a + cos * b);
            dst[i * 3] = LinearToSrgb(r);
            dst[i * 3 + 1] = LinearToSrgb(g);
            dst[i * 3 + 2] = LinearToSrgb(bb);
        });
        return dst;
    }

    // out-of-gamut colours lose chroma at the same lightness and hue
    private static (float r, float g, float b) InGamut(float l, float a, float b)
    {
        var c = FromOkLab(l, a, b);
        if (Inside(c)) return c;
        float lo = 0f, hi = 1f;
        for (int k = 0; k < 8; k++)
        {
            float mid = 0.5f * (lo + hi);
            if (Inside(FromOkLab(l, a * mid, b * mid))) lo = mid; else hi = mid;
        }
        return FromOkLab(l, a * lo, b * lo);

        static bool Inside((float r, float g, float b) c) =>
            c.r >= -1e-4f && c.r <= 1.0001f && c.g >= -1e-4f && c.g <= 1.0001f && c.b >= -1e-4f && c.b <= 1.0001f;
    }

    internal static readonly float[] SrgbToLinear = [.. Enumerable.Range(0, 256).Select(v =>
    {
        float c = v / 255f;
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    })];

    private static readonly byte[] LinearToSrgbLut = [.. Enumerable.Range(0, 4096).Select(v =>
    {
        float c = v / 4095f;
        c = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;
        return (byte)Math.Clamp((int)(c * 255f + 0.5f), 0, 255);
    })];

    private static byte LinearToSrgb(float c) => LinearToSrgbLut[Math.Clamp((int)(c * 4095f + 0.5f), 0, 4095)];

    internal static (float L, float A, float B) ToOkLab(float r, float g, float b)
    {
        float l = MathF.Cbrt(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b);
        float m = MathF.Cbrt(0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b);
        float s = MathF.Cbrt(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b);
        return (0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s,
                1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s,
                0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
    }

    private static (float r, float g, float b) FromOkLab(float L, float A, float B)
    {
        float l = L + 0.3963377774f * A + 0.2158037573f * B;
        float m = L - 0.1055613458f * A - 0.0638541728f * B;
        float s = L - 0.0894841775f * A - 1.2914855480f * B;
        l = l * l * l; m = m * m * m; s = s * s * s;
        return (4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s,
                -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
                -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s);
    }
}
