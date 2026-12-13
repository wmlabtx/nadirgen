namespace nadirgen.diffusion;

public sealed record GenerationResult(
    byte[] Png, int Seed, int Width, int Height,
    TimeSpan TextEncode, TimeSpan Denoise, TimeSpan Decode)
{
    public TimeSpan Total => TextEncode + Denoise + Decode;
    public byte[] Rgb { get; init; } = [];
}
