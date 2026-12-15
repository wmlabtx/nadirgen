using Microsoft.Data.Sqlite;
using nadirgen;
using nadirgen.palette;
using static tests.TestData;

namespace tests;

[TestClass]
[DoNotParallelize]
[OSCondition(OperatingSystems.Windows)]
public class MineralsTests
{
    private sealed class SyncProgress : IProgress<string>
    {
        public List<string> Messages { get; } = [];
        public void Report(string value) => Messages.Add(value);
    }

    private static HashSet<string> Codes(string tags) =>
        tags.Length == 0 ? [string.Empty] : Regex.Matches(tags, "[A-Z][a-z]?").Select(match => match.Value).ToHashSet();

    [TestMethod]
    public void Minerals_AllOperations()
    {
        var key_file = AppSettings.Current.KeyFile;
        var key = File.ReadAllBytes(key_file);

        var database_path = Path.Combine(RepoRoot(), "tests", "database", "database.db");
        var minerals_path = Path.Combine(RepoRoot(), "tests", "images", "minerals");
        var models_path = Path.Combine(RepoRoot(), "models");
        var vectors_path = Path.Combine(RepoRoot(), "tests", "images", "vectors");
        var import_path = Path.Combine(RepoRoot(), "tests", "images", "import");
        var export_path = Path.Combine(import_path, "export");
        var bad_path = Path.Combine(import_path, "bad");

        ClearAllTables(database_path);
        ClearDirectory(import_path);
        ClearDirectory(minerals_path);
        ClearDirectory(export_path);

        using var minerals = new Minerals(
            database_path: database_path, 
            minerals_path: minerals_path,
            models_path: models_path,
            import_path: import_path,
            export_path: export_path,
            bad_path: bad_path,
            key: key);

        // Load
        var progress = new SyncProgress();
        minerals.Load(progress);

        Assert.IsGreaterThan(0, progress.Messages.Count);
        Assert.AreEqual("Loaded 0 vectors", progress.Messages[^1]);
        Assert.IsEmpty(minerals.GetAllHashes());
        Assert.IsFalse(progress.Messages.Any(message => message.StartsWith("Loading texture")));

        // Import
        Directory.CreateDirectory(import_path);
        var initialImportCount = 0;
        foreach (var file in Directory.EnumerateFiles(vectors_path)) {
            File.Copy(file, Path.Combine(import_path, Path.GetFileName(file)), overwrite: true);
            initialImportCount++;
        }

        minerals.Import(progress);

        Assert.AreEqual("Imported a:10/f:0/b:0/m:0", progress.Messages[^1]);
        Assert.AreEqual(1, progress.Messages.Count(message => message.StartsWith("Loading texture")));
        Assert.AreEqual(10, minerals.GetCount());
        Assert.HasCount(10, minerals.GetAllHashes());
        Assert.HasCount(10, Directory.GetFiles(minerals_path, "*.png", SearchOption.AllDirectories));
        Assert.HasCount(initialImportCount - 10, Directory.GetFiles(import_path, "*.*", SearchOption.AllDirectories));

        minerals.Load(progress);
        Assert.AreEqual(10, minerals.GetCount());
        Assert.HasCount(10, minerals.GetAllHashes());
        Assert.IsFalse(minerals.GetVector(minerals.GetAllHashes().First()).IsEmpty);

        foreach (var hash in minerals.GetAllHashes()) {
            var data = AppFile.ReadData(hash, minerals_path, key);
            Assert.IsNotNull(data);
            Assert.AreEqual(hash, AppHash.GetHash(data));
            Assert.IsTrue(AppPicture.TryLoad(data, out var picture));
            using (picture) {
                Assert.IsGreaterThan(0, picture.Width);
                Assert.IsGreaterThan(0, picture.Height);
            }
        }

        // GetImg
        foreach (var hash in minerals.GetAllHashes()) {
            var img = minerals.GetImg(hash);
            Assert.AreEqual(hash, img.Hash);
            Assert.AreEqual(RotateMode.None, img.RotateMode);
            Assert.AreEqual(FlipMode.None, img.FlipMode);
            Assert.AreEqual(0, img.Counter);
            Assert.AreEqual(string.Empty, img.Tags);
            Assert.IsGreaterThan(DateTime.MinValue, img.LastView);
        }

        Assert.AreEqual(string.Empty, minerals.GetImg("0000000000000000").Hash);

        Assert.AreEqual((10, 0), minerals.CountUnviewed());

        // Demo
        string[] demoTags = ["", "", "Ba", "Br", "BaH"];
        foreach (var (hash, tags) in minerals.GetAllHashes().Take(demoTags.Length).Zip(demoTags)) {
            minerals.SetTags(minerals.GetImg(hash), tags);
        }

        // no image is new, so no show goes to the queue of new images
        foreach (var hash in minerals.GetAllHashes()) {
            var img = minerals.GetImg(hash);
            minerals.MarkShown(img, img.LastView);
        }

        var shown = new List<Img>();
        var clock = DateTime.Now;
        for (int i = 0; i < 10; i++) {
            clock = clock.AddMinutes(1);
            var hash = minerals.GetX();
            minerals.TakeTurn(hash, clock);
            var img = minerals.MarkShown(minerals.GetImg(hash), clock);
            shown.Add(img);
            Console.WriteLine($"shown {img.Hash} tags \"{img.Tags}\"");
        }

        for (int i = 0; i < shown.Count; i++) {
            Assert.AreEqual(i % 2 == 1, shown[i].Tags.Length > 0, $"show {i} breaks the alternation");
        }

        // the tags take turns in the order of their lastview: Ba, Br, H, Ba, Br
        string[] turns = ["Ba", "Br", "H", "Ba", "Br"];
        for (int i = 0; i < turns.Length; i++) {
            Assert.Contains(turns[i], Codes(shown[i * 2 + 1].Tags));
        }

        Assert.HasCount(8, shown.Select(img => img.Hash).Distinct());
        Assert.AreEqual((0, 2), minerals.CountUnviewed());

        // Tag thumbnails
        var generated = new SyncProgress();
        var baThumbnail = minerals.GetTagThumbnail("Ba", generated);
        Assert.IsNotNull(baThumbnail);
        Assert.HasCount(1, generated.Messages);
        Assert.StartsWith("Generating thumbnail for Ba", generated.Messages[0]);
        byte[] jpegSignature = [0xFF, 0xD8, 0xFF];
        Assert.IsTrue(baThumbnail.AsSpan().StartsWith(jpegSignature));
        Assert.IsLessThan(Minerals.TagThumbnailSize * Minerals.TagThumbnailSize, baThumbnail.Length);

        var cached = new SyncProgress();
        Assert.AreSequenceEqual(baThumbnail, minerals.GetTagThumbnail("Ba", cached));
        Assert.IsEmpty(cached.Messages);

        Assert.IsNotNull(minerals.GetTagThumbnail("H"));
        Assert.IsNull(minerals.GetTagThumbnail("Zz"));

        var tagInfo = minerals.GetTagInfo(["Ba", "Br"], null);
        Assert.AreEqual("barium", tagInfo["Ba"].Description);
        Assert.IsNotNull(tagInfo["Br"].Thumbnail);

        var reloaded = new Minerals(database_path: database_path, minerals_path: minerals_path, models_path: models_path, import_path: import_path, export_path: export_path, bad_path: bad_path, key: key);
        reloaded.Load(null);
        Assert.AreSequenceEqual(baThumbnail, reloaded.GetTagInfo(["Ba"], new SyncProgress()).GetValueOrDefault("Ba")?.Thumbnail);
        reloaded.Dispose();

        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database_path, Pooling = false }.ToString())) {
            connection.Open();
            using var select = connection.CreateCommand();
            select.CommandText = "SELECT thumbnail FROM tags WHERE code = 'Ba'";
            var stored = (byte[])select.ExecuteScalar()!;
            Assert.IsGreaterThan(baThumbnail.Length, stored.Length);
            Assert.IsFalse(stored.AsSpan().StartsWith(jpegSignature));
        }

        // GetY
        var hashes = minerals.GetAllHashes().ToArray();
        foreach (var hashX in hashes) {
            var vectorX = minerals.GetVector(hashX).ToArray();
            var neighbours = hashes
                .Where(h => h != hashX)
                .OrderBy(h => AppPalette.Distance(vectorX, minerals.GetVector(h)))
                .ThenBy(h => h, StringComparer.Ordinal)
                .ToArray();
            var counter = minerals.GetImg(hashX).Counter;
            Assert.AreEqual(neighbours[counter % Math.Min(100, neighbours.Length)], minerals.GetY(hashX));
        }

        var rotating = hashes[0];
        var first = minerals.GetY(rotating);
        minerals.MarkShown(minerals.GetImg(rotating), DateTime.Now);
        Assert.AreNotEqual(first, minerals.GetY(rotating));
        Assert.AreEqual(string.Empty, minerals.GetY("0000000000000000"));

        // Export
        var exported = minerals.GetAllHashes().First();
        var exportedData = AppFile.ReadData(exported, minerals_path, key);
        Assert.IsNotNull(exportedData);
        var exportedName = minerals.Export(exported);
        var exportedFiles = Directory.GetFiles(export_path, "*", SearchOption.AllDirectories);
        Assert.HasCount(1, exportedFiles);
        Assert.AreEqual(exportedName, Path.GetFileName(exportedFiles[0]));
        Assert.EndsWith($".{exported}.{AppPicture.GetExtension(exportedData)}", exportedName);
        Assert.AreNotEqual("bin", Path.GetExtension(exportedName).TrimStart('.'));
        Assert.MatchesRegex(@"^\d{4}-\d{2}-\d{2}$", Path.GetFileName(Path.GetDirectoryName(exportedFiles[0])));
        Assert.MatchesRegex(@"^\d{6}\.", exportedName);
        Assert.AreSequenceEqual(exportedData, File.ReadAllBytes(exportedFiles[0]));
        Assert.IsTrue(minerals.ContainsImg(exported));

        var exportedAgain = minerals.Export(exported);
        Assert.AreNotEqual(exportedName, exportedAgain);
        Assert.HasCount(2, Directory.GetFiles(export_path, "*", SearchOption.AllDirectories));
        Assert.ThrowsExactly<InvalidDataException>(() => minerals.Export("0000000000000000"));

        // Delete
        var victim = minerals.GetAllHashes().First();
        var victimPng = AppFile.GetFileName(victim, minerals_path, AppConsts.PngExtension);
        Assert.IsTrue(File.Exists(victimPng));

        Assert.AreEqual(0, minerals.GetImg(victim).Recycled);
        Assert.IsFalse(minerals.DeleteImg(victim));
        Assert.AreEqual(1, minerals.GetImg(victim).Recycled);

        Assert.IsTrue(minerals.ContainsImg(victim));
        Assert.IsTrue(File.Exists(victimPng));
        Assert.HasCount(10, minerals.GetAllHashes());

        minerals.ConfirmImg(victim);
        Assert.AreEqual(0, minerals.GetImg(victim).Recycled);
        Assert.IsFalse(minerals.DeleteImg(victim));

        Assert.IsTrue(minerals.ContainsImg(victim));
        Assert.IsTrue(minerals.DeleteImg(victim));

        Assert.ThrowsExactly<InvalidDataException>(() => minerals.DeleteImg(victim));

        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database_path, Pooling = false }.ToString())) {
            connection.Open();
            foreach (var invalid in new[] { -1, 4 }) {
                using var update = connection.CreateCommand();
                update.CommandText = $"UPDATE minerals SET recycled = {invalid}";
                Assert.ThrowsExactly<SqliteException>(() => update.ExecuteNonQuery());
            }
        }

        Assert.IsFalse(File.Exists(victimPng));
        Assert.IsFalse(minerals.ContainsImg(victim));
        Assert.AreEqual(string.Empty, minerals.GetImg(victim).Hash);
        Assert.IsTrue(minerals.GetVector(victim).IsEmpty);
        Assert.AreEqual(9, minerals.GetCount());
        Assert.HasCount(9, minerals.GetAllHashes());
        Assert.HasCount(9, Directory.GetFiles(minerals_path, "*.png", SearchOption.AllDirectories));

        // Reimport
        var recycled = Directory.GetFiles(export_path, "*", SearchOption.AllDirectories);
        Assert.HasCount(2, recycled);
        Assert.IsTrue(recycled.All(AppFile.IsRecycledName));
        Assert.IsTrue(recycled.All(file => AppFile.IsRecycledName(Path.ChangeExtension(file, ".tmp"))));
        Assert.IsFalse(AppFile.IsRecycledName(Path.Combine(import_path, "pb01.png")));

        foreach (var file in Directory.GetFiles(import_path, "*", SearchOption.AllDirectories).Except(recycled)) {
            File.Delete(file);
        }

        minerals.Import(progress);

        Assert.AreEqual("Imported a:0/f:0/b:0/m:2", progress.Messages[^1]);
        Assert.IsTrue(recycled.All(File.Exists));
        Assert.IsFalse(minerals.ContainsImg(victim));
    }
}
