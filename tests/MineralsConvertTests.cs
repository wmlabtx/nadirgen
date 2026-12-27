using nadirgen;

namespace tests;

[TestClass]
[DoNotParallelize]
public class MineralsConvertTests
{
    private sealed class Messages : IProgress<string>
    {
        public List<string> Items { get; } = [];
        public void Report(string value) => Items.Add(value);
    }

    [TestMethod]
    public void LoadPanel_ConvertsMex()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 1) {
            Assert.Inconclusive("tests/database has no images, run MineralsTests first");
        }

        var key = File.ReadAllBytes(AppSettings.Current.KeyFile);
        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hash = minerals.GetAllHashes().Order().First();
        var data = AppFile.ReadData(hash, workspace.MineralsPath, key)!;

        var png = AppFile.GetFileName(hash, workspace.MineralsPath, AppConsts.PngExtension);
        var mex = AppFile.GetFileName(hash, workspace.MineralsPath, AppConsts.MexExtension);
        File.WriteAllBytes(mex, AppCrypto.Encrypt(data, hash));
        File.Delete(png);
        minerals.SetVector(minerals.GetImg(hash), new float[AppConsts.VectorSize]);

        var messages = new Messages();
        Assert.IsTrue(minerals.SetLeftPanel(hash, messages));
        Assert.StartsWith($"converting {hash}", messages.Items[0]);
        Assert.IsTrue(File.Exists(png));
        Assert.IsFalse(File.Exists(mex));
        Assert.AreSequenceEqual(data, AppFile.ReadData(hash, workspace.MineralsPath, key)!);

        Assert.IsTrue(AppPicture.TryLoad(data, out var picture));
        using (picture) {
            using var siglip = new AppSiglip(Path.Combine(TestData.RepoRoot(), "models"));
            Assert.AreEqual(0f, AppSiglip.Distance(siglip.GetVector(picture), minerals.GetVector(hash)), 1e-4f);
        }

        messages.Items.Clear();
        Assert.IsTrue(minerals.SetLeftPanel(hash, messages));
        Assert.IsEmpty(messages.Items);
    }
}
