using nadirgen;
using nadirgen.diffusion;

namespace tests;

[TestClass]
[DoNotParallelize]
[OSCondition(OperatingSystems.Windows)]
public class MineralsImportTests
{
    private sealed class Messages : IProgress<string>
    {
        public List<string> Items { get; } = [];
        public void Report(string value) => Items.Add(value);
    }

    [TestMethod]
    public void Import_ComputesVectorsAfterAllCovers()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 1) {
            Assert.Inconclusive("tests/database has no images, run MineralsTests first");
        }

        for (byte i = 1; i <= 2; i++) {
            var rgb = new byte[64 * 64 * 3];
            Array.Fill(rgb, (byte)(i * 100));
            File.WriteAllBytes(Path.Combine(workspace.ImportPath, $"{i}.png"), PngEncoder.EncodeRgb(rgb, 64, 64));
        }

        var messages = new Messages();
        using (var minerals = workspace.CreateMinerals()) {
            minerals.Load(null);
            // as if the previous import was interrupted
            minerals.SetVector(minerals.GetImg(minerals.GetAllHashes().First()), new float[AppConsts.VectorSize]);
            minerals.Import(messages);
        }

        Assert.AreEqual("Imported a:2/f:0/b:0/m:0", messages.Items[^1]);
        Assert.AreEqual(1, messages.Items.Count(message => message.StartsWith("Loading texture")));
        Assert.AreEqual(1, messages.Items.Count(message => message.StartsWith("Loading vector")));
        Assert.AreEqual(3, messages.Items.Count(message => message.StartsWith("calculating vector")));
        Assert.IsLessThan(
            messages.Items.FindIndex(message => message.StartsWith("Loading vector")),
            messages.Items.FindLastIndex(message => message.StartsWith("generating cover")));

        using var reloaded = workspace.CreateMinerals();
        reloaded.Load(null);
        Assert.HasCount(workspace.ImageCount + 2, reloaded.GetAllHashes());
        foreach (var hash in reloaded.GetAllHashes()) {
            var vector = reloaded.GetVector(hash).ToArray();
            Assert.AreEqual(0f, AppSiglip.Distance(vector, vector), 1e-4f);
        }
    }
}
