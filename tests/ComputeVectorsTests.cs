using Microsoft.Data.Sqlite;
using nadirgen;
using System.Diagnostics;

namespace tests;

[TestClass]
[DoNotParallelize]
public class ConvertMexTests
{
    // one generator on one video card
    private const int Threads = 1;
    private const int MaxFailures = 100;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Convert_MexToPng()
    {
        // it rewrites the production data, so a run of all tests must not start it
        if (!Debugger.IsAttached) {
            Assert.Inconclusive("Debug the test to convert the production data");
        }

        var databasePath = AppSettings.Current.DatabaseFile;
        var logPath = Path.Combine(Path.GetDirectoryName(databasePath)!, "convert-mex.log");
        var mineralsPath = AppSettings.Current.MineralsPath;
        var key = File.ReadAllBytes(AppSettings.Current.KeyFile);
        Assert.IsTrue(File.Exists(databasePath), $"No database {databasePath}");
        Assert.IsTrue(Directory.Exists(mineralsPath), $"No folder {mineralsPath}");

        using var log = new StreamWriter(logPath, append: true) { AutoFlush = true };
        void Report(string message)
        {
            var line = $"{DateTime.Now:HH:mm:ss} {message}";
            log.WriteLine(line);
            Debug.WriteLine(line);
            TestContext.DisplayMessage(MessageLevel.Informational, line);
        }

        var hashes = new List<string>();
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString())) {
            connection.Open();
            using var select = new SqliteCommand("SELECT hash FROM minerals ORDER BY hash", connection);
            using var reader = select.ExecuteReader();
            while (reader.Read()) {
                hashes.Add(reader.GetString(0));
            }
        }

        Report("searching .mex files");
        var queue = hashes.Where(hash => File.Exists(AppFile.GetFileName(hash, mineralsPath, AppConsts.MexExtension))).ToList();
        Report($"{queue.Count} of {hashes.Count} to convert");
        if (queue.Count == 0) {
            return;
        }

        Report("loading texture model");
        using var texture = new AppTexture(AppSettings.Current.ModelsPath);

        var sync = new Lock();
        var watch = Stopwatch.StartNew();
        var processed = 0;
        var failed = 0;
        Parallel.ForEach(queue, new ParallelOptions { MaxDegreeOfParallelism = Threads }, (hash, loop) => {
            string result;
            try {
                result = ConvertOne(hash, mineralsPath, key, texture);
            }
            catch (Exception exception) {
                result = $"FAILED: {exception.Message}";
            }

            lock (sync) {
                processed++;
                if (result.StartsWith("FAILED") && ++failed >= MaxFailures && failed > processed / 2) {
                    loop.Stop();
                }

                var left = TimeSpan.FromTicks(watch.Elapsed.Ticks / processed * (queue.Count - processed));
                var eta = DateTime.Now + left;
                var days = (eta.Date - DateTime.Today).Days;
                Report($"{processed}/{queue.Count} {hash} {result} | left {(int)left.TotalHours:00}-{left.Minutes:00}-{left.Seconds:00}" +
                       $" | ETA {eta:HH-mm-ss}{(days > 0 ? $" +{days}d" : string.Empty)}");
            }
        });

        Report($"done: converted {processed - failed}, failed {failed}");
        Assert.AreEqual(0, failed, $"See {logPath}");
    }

    // the png is written and read back before the .mex is deleted, as in Minerals.SetLeftPanel
    private static string ConvertOne(string hash, string mineralsPath, byte[] key, AppTexture texture)
    {
        var mex = AppFile.GetFileName(hash, mineralsPath, AppConsts.MexExtension);
        var png = AppFile.GetFileName(hash, mineralsPath, AppConsts.PngExtension);

        // ReadData takes the .mex first and checks the hash
        var data = AppFile.ReadData(hash, mineralsPath, key) ?? throw new InvalidDataException("the .mex cannot be read");

        // the png may be left by an interrupted conversion
        var result = "ok";
        if (!IsValid(png, hash, key)) {
            AppFile.WriteData(hash, data, mineralsPath, key, texture);
            if (!IsValid(png, hash, key)) {
                throw new InvalidDataException("written png does not pass the check");
            }
        }
        else {
            result = "ok (png was there)";
        }

        File.Delete(mex);
        return result;
    }

    private static bool IsValid(string filename, string hash, byte[] key)
    {
        var data = AppFile.ReadFile(filename, key);
        return data is not null && AppHash.GetHash(data) == hash;
    }
}
