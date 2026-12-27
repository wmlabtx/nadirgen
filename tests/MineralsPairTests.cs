using Microsoft.Data.Sqlite;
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
        Assert.AreEqual((left + 1, right), (Counter(0), Counter(1)));
        Assert.IsGreaterThanOrEqualTo(start, LastView(0));
        Assert.AreEqual(LastView(0), LastView(1));
        Assert.AreEqual(hashes[0], minerals.GetImg(hashes[1]).Recycled);

        var confirmed = start.AddHours(1);
        minerals.Confirm(1, confirmed);
        Assert.AreEqual(confirmed, LastView(0));
        Assert.AreEqual(confirmed, LastView(1));
        Assert.AreEqual(string.Empty, minerals.GetImg(hashes[1]).Recycled);

        start = DateTime.Now;
        (left, right) = (Counter(0), Counter(1));
        minerals.DeleteLeft(null);
        Assert.AreEqual((left + 1, right), (Counter(0), Counter(1)));
        Assert.IsGreaterThanOrEqualTo(start, LastView(1));
        Assert.AreEqual(LastView(0), LastView(1));
        Assert.AreEqual(hashes[1], minerals.GetImg(hashes[0]).Recycled);
    }

    [TestMethod]
    public void Find_ShowsMarkedImageWithItsPartner()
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

        (string, string) Show(string hash)
        {
            minerals.Find(hash, null);
            return (minerals.GetPanel(0)!.Value.Hash, minerals.GetPanel(1)!.Value.Hash);
        }

        // the farthest image, which would not be shown as a neighbour
        var marked = hashes[0];
        var partner = hashes.Skip(1).MaxBy(hash => AppSiglip.Distance(minerals.GetVector(marked), minerals.GetVector(hash)))!;
        minerals.DeleteImg(marked, partner);
        Assert.AreEqual((marked, partner), Show(marked));

        // the counter does not change the partner, a mark of the partner does not hide it
        minerals.MarkShown(minerals.GetImg(marked), DateTime.Now);
        minerals.DeleteImg(partner, marked);
        Assert.AreEqual((marked, partner), Show(marked));
        Assert.AreEqual((partner, marked), Show(partner));

        // an unreadable partner is replaced for this show, but the mark stays
        var png = AppFile.GetFileName(partner, workspace.MineralsPath, AppConsts.PngExtension);
        var content = File.ReadAllBytes(png);
        File.WriteAllBytes(png, [1, 2, 3]);
        var (left, right) = Show(marked);
        Assert.AreEqual(marked, left);
        Assert.AreNotEqual(partner, right);
        Assert.AreEqual(partner, minerals.GetImg(marked).Recycled);
        File.WriteAllBytes(png, content);

        // one of two marked copies is removed, the other one loses its mark
        Assert.IsTrue(minerals.DeleteImg(partner, marked));
        (left, _) = Show(marked);
        Assert.AreEqual(marked, left);
        Assert.AreEqual(string.Empty, minerals.GetImg(marked).Recycled);
        Assert.AreEqual(string.Empty, minerals.GetPanel(0)!.Value.Img.Recycled);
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
        minerals.DeleteImg(partner, hashes[0]);
        Assert.AreNotEqual(partner, minerals.GetY(hashes[0]));
        Assert.AreNotEqual(string.Empty, minerals.GetY(partner));

        minerals.Find(partner, null);
        Assert.AreEqual(partner, minerals.GetPanel(0)!.Value.Hash);
        Assert.AreEqual(hashes[0], minerals.GetPanel(1)!.Value.Hash);

        // a second mark would remove the image
        foreach (var hash in hashes.Skip(1).Where(hash => hash != partner)) {
            minerals.DeleteImg(hash, hashes[0]);
        }

        // the only image which is not marked
        Assert.AreEqual(hashes[0], minerals.GetY(hashes[1]));
    }

    [TestMethod]
    public void Find_ShowsMarkedImageEveryTenthTimeWhenThereAreThousand()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        if (workspace.ImageCount < 4) {
            Assert.Inconclusive("tests/database has fewer than 4 images, run MineralsTests first");
        }

        // 998 marked records which are younger than the real images
        using (var connection = new SqliteConnection($"Data Source={workspace.DatabasePath};Pooling=False")) {
            connection.Open();
            using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 998)
                INSERT INTO minerals (hash, lastview, vector, recycled)
                SELECT printf('fake%012d', i), {DateTime.Now.AddYears(1).Ticks}, zeroblob({AppConsts.VectorSize * sizeof(float)}), 'fakefakefakefake' FROM n
                """;
            insert.ExecuteNonQuery();
        }

        using var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        var hashes = minerals.GetAllHashes().Where(hash => !hash.StartsWith("fake")).Order().ToArray();
        foreach (var hash in hashes) {
            minerals.ConfirmImg(hash);
        }

        var marked = hashes[0];
        minerals.DeleteImg(marked, hashes[2]);
        void Show(int from, int to, bool enough)
        {
            for (var i = from; i <= to; i++) {
                minerals.Find(null, null);
                Assert.AreEqual(enough && i % 10 == 0, minerals.GetPanel(0)!.Value.Hash == marked, $"show {i}");
                Assert.AreNotEqual(marked, minerals.GetPanel(1)!.Value.Hash);
            }
        }

        Show(1, 10, enough: false);

        // the thousandth one, younger than the first
        minerals.DeleteImg(hashes[1], hashes[2]);
        minerals.MarkShown(minerals.GetImg(hashes[1]), DateTime.Now.AddDays(1));
        Show(11, 20, enough: true);
    }

    // all real images are marked and give way to the ones of the test
    private static Minerals LoadOnlyMarked(TestWorkspace workspace)
    {
        var minerals = workspace.CreateMinerals();
        minerals.Load(null);
        foreach (var hash in minerals.GetAllHashes().ToArray()) {
            minerals.ConfirmImg(hash);
            minerals.DeleteImg(hash, "zzzzzzzzzzzzzzzz");
        }

        return minerals;
    }

    // equal axes are equal pictures, different ones have nothing in common
    private static string Add(Minerals minerals, int number, int axis, int day, int counter = 1)
    {
        var hash = $"test{number:000000000000}";
        var vector = new float[AppConsts.VectorSize];
        vector[axis] = 1;
        minerals.AddImg(new Img(hash, new DateTime(2000, 1, 1).AddDays(day), RotateMode.None, FlipMode.None, counter, string.Empty, string.Empty), vector);
        return hash;
    }

    [TestMethod]
    public void GetX_ShowsEveryImage()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        using var minerals = LoadOnlyMarked(workspace);
        // most images are alike, so they always lose to the others
        var viewed = Enumerable.Range(0, 30).Select(i => Add(minerals, i, i < 20 ? 0 : i, i)).ToArray();
        var fresh = Enumerable.Range(30, 2).Select(i => Add(minerals, i, i, i, counter: 0)).ToArray();

        var lastViews = viewed.Select((hash, i) => (hash, i)).ToDictionary(pair => pair.hash, pair => pair.i);
        var shown = new List<string>();
        var oldest = new HashSet<int>();
        var clock = DateTime.Now;
        for (var i = 1; i <= 300; i++) {
            var hash = minerals.GetX();
            Assert.AreEqual(i is 5 or 15, fresh.Contains(hash) && !shown.Contains(hash), $"show {i}");
            if (hash == lastViews.MinBy(pair => pair.Value).Key) {
                oldest.Add(i);
            }

            minerals.TakeTurn(hash, hash);
            minerals.MarkShown(minerals.GetImg(hash), clock.AddSeconds(i));
            lastViews[hash] = 1000 + i;
            shown.Add(hash);
        }

        Assert.IsTrue(viewed.All(shown.Contains));
        // the place in the hundred is random, but always the same
        Assert.IsTrue(Enumerable.Range(0, 10).Any(i => new[] { 8, 108, 208 }.All(turn => oldest.Contains(turn + i * 10))));
    }

    [TestMethod]
    public void GetX_RemembersRemovedImage()
    {
        using var workspace = TestWorkspace.CopyOfTestData();
        string second, different;
        using (var minerals = LoadOnlyMarked(workspace)) {
            var first = Add(minerals, 0, axis: 0, day: 0);
            second = Add(minerals, 1, axis: 0, day: 1);
            Add(minerals, 2, axis: 0, day: 2);
            Add(minerals, 3, axis: 0, day: 3);
            different = Add(minerals, 4, axis: 1, day: 4);
            // the recent images after the restart, otherwise all images of this small database would be recent
            for (var i = 5; i < 25; i++) {
                minerals.DeleteImg(Add(minerals, i, axis: i, day: i), second);
            }

            minerals.TakeTurn(first, first);
            Directory.CreateDirectory(Path.GetDirectoryName(AppFile.GetFileName(first, workspace.MineralsPath, AppConsts.PngExtension))!);
            minerals.DeleteImg(first, second);
            Assert.IsTrue(minerals.DeleteImg(first, second));
            Assert.AreEqual(different, minerals.GetX());

            minerals.MarkShown(minerals.GetImg(second), DateTime.Now.AddDays(1));
        }

        // after the restart the recent images are taken from the database
        using var reloaded = workspace.CreateMinerals();
        reloaded.Load(null);
        Assert.AreEqual(different, reloaded.GetX());
    }
}
