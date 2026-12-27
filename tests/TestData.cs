using Microsoft.Data.Sqlite;
using nadirgen;
using System.Runtime.CompilerServices;

namespace tests;

internal static class TestData
{
    public static string RepoRoot([CallerFilePath] string sourceFile = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(sourceFile))!;

    public static void ClearDirectory(string path)
    {
        if (Directory.Exists(path)) {
            Directory.Delete(path, recursive: true);
        }

        Directory.CreateDirectory(path);
    }

    public static void ClearAllTables(string dbPath)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWrite
        }.ToString());
        connection.Open();

        var tables = new List<string>();
        using (var select = connection.CreateCommand()) {
            select.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';";
            using var reader = select.ExecuteReader();
            while (reader.Read()) {
                tables.Add(reader.GetString(0));
            }
        }

        using var transaction = connection.BeginTransaction();
        foreach (var table in tables) {
            using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = $"DELETE FROM {table};";
            delete.ExecuteNonQuery();
        }

        var now = DateTime.Now;
        (string Code, string Description, DateTime LastView)[] tags = [
            ("", "to remember lastview", now.AddDays(-4)),
            ("Ba", "barium", now.AddDays(-3)),
            ("Br", "bromine", now.AddDays(-2)),
            ("H", "hydrogen", now.AddDays(-1))
        ];
        foreach (var (code, description, lastView) in tags) {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO tags (code, description, lastview) VALUES (@code, @description, @lastview);";
            insert.Parameters.AddWithValue("@code", code);
            insert.Parameters.AddWithValue("@description", description);
            insert.Parameters.AddWithValue("@lastview", lastView.Ticks);
            insert.ExecuteNonQuery();
        }

        using (var insert = connection.CreateCommand()) {
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO vars (maximages) VALUES (@maximages);";
            insert.Parameters.AddWithValue("@maximages", 10000);
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}

internal sealed class TestWorkspace : IDisposable
{
    private readonly string _root;
    private string _databasePath;
    private string _mineralsPath;
    private string _importPath;
    private string _exportPath;
    private string _badPath;
    private bool _keep;

    private TestWorkspace(string root)
    {
        _root = root;
        _databasePath = Path.Combine(root, "database.db");
        _mineralsPath = Path.Combine(root, "minerals");
        _importPath = Path.Combine(root, "import");
        _exportPath = Path.Combine(root, "export");
        _badPath = Path.Combine(root, "bad");
    }

    public int ImageCount { get; private set; }

    public string DatabasePath => _databasePath;

    public string MineralsPath => _mineralsPath;

    public string BadPath => _badPath;

    public string ImportPath => _importPath;

    public static TestWorkspace CopyOfTestData()
    {
        var workspace = new TestWorkspace(Path.Combine(Path.GetTempPath(), $"nadirgen-test-{Guid.NewGuid():N}"));
        workspace.CopyData();
        return workspace;
    }

    // the test database itself: changes stay until MineralsTests rebuilds it
    public static TestWorkspace TestBase()
    {
        var tests = Path.Combine(TestData.RepoRoot(), "tests");
        var workspace = new TestWorkspace(tests) {
            _keep = true,
            _databasePath = Path.Combine(tests, "database", "database.db"),
            _mineralsPath = Path.Combine(tests, "images", "minerals"),
            _importPath = Path.Combine(tests, "images", "import"),
            _exportPath = Path.Combine(tests, "images", "export"),
            _badPath = Path.Combine(tests, "images", "bad")
        };
        workspace.CountImages();
        return workspace;
    }

    private void CopyData()
    {
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(_importPath);
        Directory.CreateDirectory(_exportPath);

        var source = Path.Combine(TestData.RepoRoot(), "tests", "images", "minerals");
        Directory.CreateDirectory(_mineralsPath);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)) {
            var target = Path.Combine(_mineralsPath, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        File.Copy(Path.Combine(TestData.RepoRoot(), "tests", "database", "database.db"), _databasePath);
        CountImages();
    }

    private void CountImages()
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM minerals";
        ImageCount = Convert.ToInt32(command.ExecuteScalar());
    }

    public Minerals CreateMinerals()
    {
        var key = File.ReadAllBytes(AppSettings.Current.KeyFile);
        return new Minerals(
            database_path: _databasePath,
            minerals_path: _mineralsPath,
            models_path: Path.Combine(TestData.RepoRoot(), "models"),
            import_path: _importPath,
            export_path: _exportPath,
            bad_path: _badPath,
            key: key);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        if (!_keep) {
            Directory.Delete(_root, recursive: true);
        }
    }
}
