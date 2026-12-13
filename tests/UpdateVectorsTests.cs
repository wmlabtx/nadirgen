using Microsoft.Data.Sqlite;
using nadirgen;
using nadirgen.palette;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace tests;

[TestClass]
[DoNotParallelize]
public class UpdateVectorsTests
{
    private const int Threads = 8;
    private const int BatchSize = 100;
    private const int MaxFailures = 100;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Update_Vectors()
    {
        // it rewrites the production data, so a run of all tests must not start it
        if (!Debugger.IsAttached) {
            Assert.Inconclusive("Debug the test to update the production data");
        }

        var databasePath = AppSettings.Current.DatabaseFile;
        var logPath = Path.Combine(Path.GetDirectoryName(databasePath)!, "update-vectors.log");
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

        Report("searching rows with old vectors");
        var total = 0;
        var queue = new List<string>();
        using (var select = new SqliteCommand("SELECT hash, vector FROM minerals ORDER BY hash", connection))
        using (var reader = select.ExecuteReader()) {
            while (reader.Read()) {
                total++;
                if (!IsPaletteVector((byte[])reader.GetValue(1))) {
                    queue.Add(reader.GetString(0));
                }
            }
        }

        Report($"{queue.Count} of {total} to update");

        var sync = new Lock();
        var batch = new List<(string Hash, byte[] Vector)>();
        void Flush()
        {
            using var transaction = connection.BeginTransaction();
            using var update = new SqliteCommand("UPDATE minerals SET vector = @vector WHERE hash = @hash", connection, transaction);
            var vectorParameter = update.Parameters.Add("@vector", SqliteType.Blob);
            var hashParameter = update.Parameters.Add("@hash", SqliteType.Text);
            foreach (var (hash, vector) in batch) {
                hashParameter.Value = hash;
                vectorParameter.Value = vector;
                update.ExecuteNonQuery();
            }

            transaction.Commit();
            batch.Clear();
        }

        var watch = Stopwatch.StartNew();
        var processed = 0;
        var failed = 0;
        Parallel.ForEach(queue, new ParallelOptions { MaxDegreeOfParallelism = Threads }, (hash, loop) => {
            byte[]? vector = null;
            var result = "ok";
            try {
                vector = ComputeVector(hash, mineralsPath, key);
            }
            catch (Exception exception) {
                result = $"FAILED: {exception.Message}";
            }

            lock (sync) {
                processed++;
                if (vector is null) {
                    if (++failed >= MaxFailures && failed > processed / 2) {
                        loop.Stop();
                    }
                }
                else {
                    batch.Add((hash, vector));
                    if (batch.Count >= BatchSize) {
                        Flush();
                    }
                }

                var left = TimeSpan.FromTicks(watch.Elapsed.Ticks / processed * (queue.Count - processed));
                var eta = DateTime.Now + left;
                var days = (eta.Date - DateTime.Today).Days;
                Report($"{processed}/{queue.Count} {hash} {result} | left {(int)left.TotalHours:00}-{left.Minutes:00}-{left.Seconds:00}" +
                       $" | ETA {eta:HH-mm-ss}{(days > 0 ? $" +{days}d" : string.Empty)}");
            }
        });
        Flush();

        Report($"done: updated {processed - failed}, failed {failed}");
        Assert.AreEqual(0, failed, $"See {logPath}");
    }

    // square roots of colour shares scaled to unit length: never negative, unlike the old vectors
    private static bool IsPaletteVector(byte[] bytes)
    {
        var norm = 0.0;
        foreach (var value in MemoryMarshal.Cast<byte, float>(bytes)) {
            if (value < 0) {
                return false;
            }

            norm += (double)value * value;
        }

        return Math.Abs(norm - 1) < 1e-3;
    }

    private static byte[] ComputeVector(string hash, string mineralsPath, byte[] key)
    {
        // old files have no key: trying it first costs an exception per image
        var data = ReadVerified(AppFile.GetFileName(hash, mineralsPath, AppConsts.PngExtension), hash, key)
            ?? ReadVerified(AppFile.GetFileName(hash, mineralsPath, AppConsts.MexExtension), hash, null)
            ?? ReadVerified(AppFile.GetFileName(hash, mineralsPath, AppConsts.MexExtension), hash, key)
            ?? throw new InvalidDataException("no readable png or mex");

        if (!AppPicture.TryLoad(data, out var picture)) {
            throw new InvalidDataException("image cannot be decoded");
        }

        using (picture) {
            return MemoryMarshal.AsBytes(AppPalette.GetVector(picture).AsSpan()).ToArray();
        }
    }

    private static byte[]? ReadVerified(string filename, string hash, byte[]? key)
    {
        var data = AppFile.ReadFile(filename, key);
        return data is not null && AppHash.GetHash(data) == hash ? data : null;
    }
}
