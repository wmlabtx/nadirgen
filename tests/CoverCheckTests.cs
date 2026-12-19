using nadirgen.diffusion;

namespace tests;

[TestClass]
public class CoverCheckTests
{
    private const int W = 640, H = 320;

    private static byte[] Noise()
    {
        var rgb = new byte[W * H * 3];
        new Random(1).NextBytes(rgb);
        return rgb;
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(3, 3)]
    [DataRow(99, 5)]
    public void CoverCheck_TriesAgainUpToFiveTimes(int acceptedAttempt, int expected)
    {
        int made = 0;
        Assert.AreEqual(expected, CoverCheck.FirstAccepted(() => ++made, item => item == acceptedAttempt));
        Assert.AreEqual(expected, made);
    }

    [TestMethod]
    public void CoverCheck_AcceptsDetailsAllOver()
    {
        Assert.IsTrue(CoverCheck.IsAccepted(Noise(), W, H));
    }

    [TestMethod]
    [DataRow(0, 0, W, 20)]
    [DataRow(0, H - 20, W, 20)]
    [DataRow(0, 0, 20, H)]
    [DataRow(W - 20, 0, 20, H)]
    public void CoverCheck_RejectsAPlainStripAlongAnEdge(int left, int top, int width, int height)
    {
        var rgb = Noise();
        for (int y = top; y < top + height; y++) rgb.AsSpan(3 * (y * W + left), 3 * width).Clear();

        Assert.AreEqual(20, CoverCheck.BorderLines(rgb, W, H));
        Assert.IsFalse(CoverCheck.IsAccepted(rgb, W, H));
    }

    [TestMethod]
    [DataRow((byte)255)]
    [DataRow((byte)0)]
    public void CoverCheck_RejectsABackdropInACorner(byte color)
    {
        var rgb = Noise();
        // a slanted corner: no row or column is plain from end to end
        for (int y = 0; y < 120; y++) rgb.AsSpan(3 * (y * W + W - 1 - (240 - 2 * y)), 3 * (240 - 2 * y)).Fill(color);

        Assert.AreEqual(0, CoverCheck.BorderLines(rgb, W, H));
        Assert.IsGreaterThan(0.015f, CoverCheck.BackdropShare(rgb, W, H));
        Assert.IsFalse(CoverCheck.IsAccepted(rgb, W, H));
    }

    [TestMethod]
    public void CoverCheck_AcceptsAPlainPatchInTheMiddle()
    {
        var rgb = Noise();
        for (int y = 100; y < 180; y++) rgb.AsSpan(3 * (y * W + 200), 3 * 160).Fill(255);

        Assert.AreEqual(0f, CoverCheck.BackdropShare(rgb, W, H));
    }

    [TestMethod]
    public void CoverCheck_RejectsABlurredArea()
    {
        var rgb = Noise();
        // a smooth gradient in the upper quarter has no details, but its columns are not flat
        for (int y = 0; y < H / 4; y++)
            for (int x = 0; x < W; x++)
                rgb.AsSpan(3 * (y * W + x), 3).Fill((byte)((x + y * 2) / 5));

        Assert.AreEqual(0.25f, CoverCheck.BlurredShare(rgb, W, H), 0.04f);
        Assert.IsFalse(CoverCheck.IsAccepted(rgb, W, H));
    }
}
