using nadirgen;

namespace tests;

[TestClass]
public class MineralsPairTests
{
    [TestMethod]
    public void ConfirmAndDelete_ChangeLastViewOfBoth()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 2) {
            Assert.Inconclusive("tests/database has fewer than 2 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        Assert.IsTrue(minerals.SetLeftPanel(hashes[0]));
        Assert.IsTrue(minerals.SetRightPanel(hashes[1]));

        DateTime LastView(int i) => minerals.GetImg(hashes[i]).LastView;
        var start = DateTime.Now;

        minerals.DeleteRight(null);
        Assert.IsGreaterThanOrEqualTo(start, LastView(0));
        Assert.AreEqual(LastView(0), LastView(1));
        Assert.AreEqual(1, minerals.GetImg(hashes[1]).Recycled);

        var confirmed = start.AddHours(1);
        minerals.Confirm(1, confirmed);
        Assert.AreEqual(confirmed, LastView(0));
        Assert.AreEqual(confirmed, LastView(1));
        Assert.AreEqual(0, minerals.GetImg(hashes[1]).Recycled);

        start = DateTime.Now;
        minerals.DeleteLeft(null);
        Assert.IsGreaterThanOrEqualTo(start, LastView(1));
        Assert.AreEqual(LastView(0), LastView(1));
    }
}
