using nadirgen;

namespace tests;

[TestClass]
public class MineralsBadImageTests
{
    [TestMethod]
    public void Find_MovesDamagedImageAndKeepsUnreadable()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 4) {
            Assert.Inconclusive("tests/database has fewer than 4 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);

        // a file which is decrypted and has a right hash but is not a picture
        byte[] damaged = [0xFF, 0xD8, 0xFF, 0xE0, .. "not a picture at all"u8, 0xFF, 0xD9];
        var damagedHash = AppHash.GetHash(damaged);
        var mex = AppFile.GetFileName(damagedHash, workspace.MineralsPath, AppConsts.MexExtension);
        Directory.CreateDirectory(Path.GetDirectoryName(mex)!);
        File.WriteAllBytes(mex, AppCrypto.Encrypt(damaged, damagedHash));
        var vector = new float[AppConsts.VectorSize];
        vector[0] = 1;
        minerals.AddImg(new Img(damagedHash, DateTime.Now, RotateMode.None, FlipMode.None, 0, string.Empty, string.Empty), vector);

        minerals.Find(damagedHash, null);

        Assert.IsFalse(minerals.GetAllHashes().Contains(damagedHash));
        Assert.IsFalse(File.Exists(mex));
        var saved = Directory.GetFiles(workspace.BadPath, "*.bin", SearchOption.AllDirectories).Single();
        Assert.EndsWith($".{damagedHash}.bin", saved);
        Assert.AreSequenceEqual(damaged, File.ReadAllBytes(saved));
        Assert.IsNotNull(minerals.GetPanel(0));
        Assert.IsNotNull(minerals.GetPanel(1));

        var broken = minerals.GetAllHashes().Order().First();
        var png = AppFile.GetFileName(broken, workspace.MineralsPath, AppConsts.PngExtension);
        File.WriteAllBytes(png, [1, 2, 3]);
        var count = minerals.GetAllHashes().Count();
        minerals.Find(broken, null);

        Assert.AreNotEqual(broken, minerals.GetPanel(0)!.Value.Hash);
        Assert.AreNotEqual(broken, minerals.GetPanel(1)!.Value.Hash);
        Assert.AreEqual(count, minerals.GetAllHashes().Count());
        Assert.IsTrue(File.Exists(png));
        Assert.HasCount(1, Directory.GetFiles(workspace.BadPath, "*", SearchOption.AllDirectories));
    }
}
