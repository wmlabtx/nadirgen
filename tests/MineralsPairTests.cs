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

        int Counter(int i) => minerals.GetImg(hashes[i]).Counter;
        var (left, right) = (Counter(0), Counter(1));
        minerals.DeleteRight(null);
        Assert.AreEqual((left, right), (Counter(0), Counter(1)));
        Assert.IsGreaterThanOrEqualTo(start, LastView(0));
        Assert.AreEqual(LastView(0), LastView(1));
        Assert.AreEqual(1, minerals.GetImg(hashes[1]).Recycled);

        var confirmed = start.AddHours(1);
        minerals.Confirm(1, confirmed);
        Assert.AreEqual(confirmed, LastView(0));
        Assert.AreEqual(confirmed, LastView(1));
        Assert.AreEqual(0, minerals.GetImg(hashes[1]).Recycled);

        start = DateTime.Now;
        (left, right) = (Counter(0), Counter(1));
        minerals.DeleteLeft(null);
        Assert.AreEqual((left + 1, right), (Counter(0), Counter(1)));
        Assert.IsGreaterThanOrEqualTo(start, LastView(1));
        Assert.AreEqual(LastView(0), LastView(1));
    }

    [TestMethod]
    public void GetX_SharedImagesDoNotHoldATag()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 6) {
            Assert.Inconclusive("tests/database has fewer than 6 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        // every image with Ba has H too, and Ba wins a tie
        for (var i = 0; i < hashes.Length; i++) {
            minerals.ConfirmImg(hashes[i]);
            minerals.SetTags(minerals.GetImg(hashes[i]), i == 0 ? "BaH" : i == 1 ? "H" : string.Empty);
            var img = minerals.GetImg(hashes[i]);
            minerals.MarkShown(img, img.LastView);
        }

        var clock = DateTime.Now;
        var shown = new List<string>();
        for (var i = 0; i < 8; i++) {
            clock = clock.AddMinutes(1);
            var hash = minerals.GetX();
            minerals.TakeTurn(hash, clock);
            shown.Add(minerals.MarkShown(minerals.GetImg(hash), clock).Hash);
        }

        Assert.AreEqual(4, shown.Count(hash => hash == hashes[0] || hash == hashes[1]));
        Assert.Contains(hashes[1], shown);
    }

    [TestMethod]
    public void GetY_SkipsRecycledButLeftMayBeRecycled()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 3) {
            Assert.Inconclusive("tests/database has fewer than 3 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        foreach (var hash in hashes) {
            minerals.ConfirmImg(hash);
        }

        var partner = minerals.GetY(hashes[0]);
        minerals.DeleteImg(partner);
        Assert.AreNotEqual(partner, minerals.GetY(hashes[0]));
        Assert.AreNotEqual(string.Empty, minerals.GetY(partner));

        minerals.Find(partner, null);
        Assert.AreEqual(partner, minerals.GetPanel(0)!.Value.Hash);
        Assert.AreEqual(0, minerals.GetPanel(1)!.Value.Img.Recycled);

        // a second mark would remove the image
        foreach (var hash in hashes.Skip(1).Where(hash => hash != partner)) {
            minerals.DeleteImg(hash);
        }

        // the only image which is not marked
        Assert.AreEqual(hashes[0], minerals.GetY(hashes[1]));
    }

    [TestMethod]
    public void Find_TakesTheTurnWithoutConfirm()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 6) {
            Assert.Inconclusive("tests/database has fewer than 6 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        for (var i = 0; i < hashes.Length; i++) {
            minerals.ConfirmImg(hashes[i]);
            minerals.SetTags(minerals.GetImg(hashes[i]), i == 0 ? "Ba" : i == 1 ? "H" : string.Empty);
        }

        var shown = new List<string>();
        for (var i = 0; i < 4; i++) {
            minerals.Find(null, null);
            shown.Add(minerals.GetPanel(0)!.Value.Img.Tags);
            Thread.Sleep(20);
        }

        Assert.AreEqual(2, shown.Count(tags => tags.Length == 0));
        Assert.AreEqual(1, shown.Count(tags => tags == "Ba"));
        Assert.AreEqual(1, shown.Count(tags => tags == "H"));
    }

    [TestMethod]
    public void Find_ShowsMarkedImageEveryTenthTime()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 4) {
            Assert.Inconclusive("tests/database has fewer than 4 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        foreach (var hash in hashes) {
            minerals.ConfirmImg(hash);
        }

        var marked = hashes[0];
        minerals.DeleteImg(marked);
        for (var i = 1; i <= 20; i++) {
            minerals.Find(null, null);
            Assert.AreEqual(i % 10 == 0, minerals.GetPanel(0)!.Value.Hash == marked, $"show {i}");
            Assert.AreNotEqual(marked, minerals.GetPanel(1)!.Value.Hash);
        }
    }

    [TestMethod]
    public void Find_RareTagCannotRunAwayWithItsCounter()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 6) {
            Assert.Inconclusive("tests/database has fewer than 6 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        foreach (var hash in hashes) {
            minerals.ConfirmImg(hash);
            minerals.SetTags(minerals.GetImg(hash), string.Empty);
        }

        // the same formula as in GetShownLimit
        long Limit()
        {
            var counters = hashes.Select(hash => minerals.GetImg(hash).Counter).Where(counter => counter >= 1).Order().ToArray();
            return counters[counters.Length / 2] * 4 + 1;
        }

        List<string> Show(int count)
        {
            var shown = new List<string>();
            for (var i = 0; i < count; i++) {
                minerals.Find(null, null);
                shown.Add(minerals.GetPanel(0)!.Value.Hash);
                minerals.Confirm(0, DateTime.Now);
                Thread.Sleep(20);
            }

            return shown;
        }

        var rare = hashes.OrderBy(hash => minerals.GetImg(hash).Counter).First();
        minerals.SetTags(minerals.GetImg(rare), "Ba");
        Assert.IsLessThanOrEqualTo(Limit(), minerals.GetImg(rare).Counter);
        Assert.Contains(rare, Show(4), "the rare image is shown while its counter is within the limit");

        // far above the limit: the tag gives up its turns
        while (minerals.GetImg(rare).Counter <= Limit() + 8) {
            minerals.MarkShown(minerals.GetImg(rare), DateTime.Now);
        }

        Assert.DoesNotContain(rare, Show(4));
    }

    [TestMethod]
    public void GetX_ShowsNewImageInTheFifthShowOfTen()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 4) {
            Assert.Inconclusive("tests/database has fewer than 4 images, run MineralsTests first");
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Order().ToArray();
        foreach (var hash in hashes) {
            minerals.ConfirmImg(hash);
            minerals.SetTags(minerals.GetImg(hash), string.Empty);
            minerals.MarkShown(minerals.GetImg(hash), new DateTime(2000, 1, 1));
        }

        // the new one is the youngest, so the common queue does not come to it first
        const string fresh = "zzzzzzzzzzzzzzzz";
        var vector = new float[AppConsts.VectorSize];
        vector[0] = 1;
        minerals.AddImg(new Img(fresh, DateTime.Now, RotateMode.None, FlipMode.None, 0, string.Empty, 0), vector);

        for (var i = 1; i <= 20; i++) {
            var hash = minerals.GetX();
            Assert.AreEqual(i % 10 == 5, hash == fresh, $"show {i}");
            minerals.TakeTurn(hash, DateTime.Now);
            if (hash != fresh) {
                minerals.MarkShown(minerals.GetImg(hash), new DateTime(2000, 1, 1).AddMinutes(i));
            }
        }
    }
}
