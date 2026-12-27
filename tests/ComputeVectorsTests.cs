using Microsoft.Data.Sqlite;
using nadirgen;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace tests;

[TestClass]
[DoNotParallelize]
public class ComputeVectorsTests
{
    // one model on one video card
    private const int Threads = 1;
    private const int MaxFailures = 100;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Compute_EmptyVectors()
    {
        // it rewrites the production data, so a run of all tests must not start it
        if (!Debugger.IsAttached) {
            Assert.Inconclusive("Debug the test to compute the vectors of the production data");
        }

        var databasePath = AppSettings.Current.DatabaseFile;
        var logPath = Path.Combine(Path.GetDirectoryName(databasePath)!, "compute-vectors.log");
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

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString());
        connection.Open();

        const int VectorBytes = AppConsts.VectorSize * sizeof(float);
        using (var select = new SqliteCommand($"SELECT COUNT(*) FROM minerals WHERE LENGTH(vector) <> {VectorBytes}", connection)) {
            Assert.AreEqual(0L, (long)select.ExecuteScalar()!, $"Vectors must have {VectorBytes} bytes, rebuild the table first");
        }

        Report("searching empty vectors");
        var queue = new List<string>();
        using (var select = new SqliteCommand($"SELECT hash FROM minerals WHERE vector = zeroblob({VectorBytes}) ORDER BY hash", connection)) {
            using var reader = select.ExecuteReader();
            while (reader.Read()) {
                queue.Add(reader.GetString(0));
            }
        }

        Report($"{queue.Count} vectors to compute");
        if (queue.Count == 0) {
            return;
        }

        Report("loading vector model");
        using var siglip = new AppSiglip(AppSettings.Current.ModelsPath);

        var sync = new Lock();
        var watch = Stopwatch.StartNew();
        var processed = 0;
        var failed = 0;
        Parallel.ForEach(queue, new ParallelOptions { MaxDegreeOfParallelism = Threads }, (hash, loop) => {
            var result = "ok";
            try {
                ComputeOne(hash, mineralsPath, key, siglip, connection);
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

        Report($"done: computed {processed - failed}, failed {failed}");
        Assert.AreEqual(0, failed, $"See {logPath}");
    }

    private static void ComputeOne(string hash, string mineralsPath, byte[] key, AppSiglip siglip, SqliteConnection connection)
    {
        var data = AppFile.ReadData(hash, mineralsPath, key) ?? throw new InvalidDataException("the file cannot be read");
        if (!AppPicture.TryLoad(data, out var picture)) {
            throw new InvalidDataException("the picture is damaged");
        }

        float[] vector;
        using (picture) {
            vector = siglip.GetVector(picture);
        }

        if (!vector.All(float.IsFinite)) {
            throw new InvalidDataException("the vector is not finite");
        }

        lock (connection) {
            using var update = new SqliteCommand("UPDATE minerals SET vector = @vector WHERE hash = @hash", connection);
            update.Parameters.AddWithValue("@vector", MemoryMarshal.AsBytes(vector.AsSpan()).ToArray());
            update.Parameters.AddWithValue("@hash", hash);
            if (update.ExecuteNonQuery() != 1) {
                throw new InvalidDataException("the record is not found");
            }
        }
    }
}
