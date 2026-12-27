using Microsoft.Data.Sqlite;
using System.IO;
using System.Data;
using System.Runtime.InteropServices;

namespace nadirgen;

public sealed partial class Minerals(
    string database_path, 
    string minerals_path, 
    string models_path,
    string import_path,
    string export_path,
    string bad_path,
    byte[] key) : IDisposable
{
    private const string TableImages = "minerals";
    private const string AttributeHash = "hash";
    private const string AttributeVector = "vector";
    private const string AttributeRotateMode = "rotatemode";
    private const string AttributeFlipMode = "flipmode";
    private const string AttributeLastView = "lastview";
    private const string AttributeCounter = "counter";
    private const string AttributeTags = "tags";
    private const string AttributeRecycled = "recycled";
    // of every ten shows one is for a new image and one is for a marked image when there are enough of them
    private const int QueuePeriod = 10;
    private const int RecycledTurn = 0;
    private const int NewTurn = 5;
    // one of every hundred shows is for the longest unseen image, so that none is ever lost
    private const int OldestPeriod = 100;
    private const int OldestTurn = 8;
    // the other shows take a few random images of the longest unseen tenth and choose the one least like the recent ones
    private const int OldestShare = 10;
    private const int Candidates = 5;
    // both images of the last ten shows
    private const int MaxRecent = 20;
    // marked images wait until so many of them are collected
    private const int MinRecycled = 1000;
    private const int MaxFailuresInRow = 20;
    private const string BadExtension = "bin";

    private const string TableVars = "vars";
    private const string AttributeMaxImages = "maximages";

    private const string TableTags = "tags";
    private const string AttributeCode = "code";
    private const string AttributeDescription = "description";
    private const string AttributeThumbnail = "thumbnail";

    private readonly Lock _lock = new();
    private readonly SqliteConnection _sqlConnection = new();
    private readonly Panel?[] _imgPanels = { null, null };
    private readonly string _minerals_path = minerals_path;
    private readonly string _import_path = import_path;
    private readonly string _export_path = export_path;
    private readonly string _bad_path = bad_path;
    // images that cannot be read are not offered again until the restart
    private readonly HashSet<string> _unreadable = [];
    // copies of the vectors, so a removed image is remembered as well
    private readonly Queue<float[]> _recent = new();
    private string _lastShown = string.Empty;
    private int _shows;
    // random, otherwise sessions shorter than the period would never come to it; the last digit keeps it off the other turns
    private readonly int _oldestTurn = Random.Shared.Next(OldestPeriod / QueuePeriod) * QueuePeriod + OldestTurn;
    private readonly byte[] _key = key;
    private readonly Lock _textureLock = new();
    private AppTexture? _texture;
    private readonly Lock _siglipLock = new();
    private AppSiglip? _siglip;

    public bool ShowXOR;

    public void Load(IProgress<string>? progress) {
        if (_sqlConnection.State == ConnectionState.Open) {
            return;
        }

        CreateFolders(progress);
        _sqlConnection.ConnectionString = new SqliteConnectionStringBuilder {
            DataSource = database_path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        }.ToString();
        _sqlConnection.Open();
        using (var pragma = new SqliteCommand("PRAGMA journal_mode = DELETE;", _sqlConnection)) {
            pragma.ExecuteNonQuery();
        }
        _maxImages = 0;
        lock (_lock) {
            using var command = new SqliteCommand(
                $@"SELECT {AttributeMaxImages} FROM {TableVars};",
                _sqlConnection);
            using var reader = command.ExecuteReader();
            if (reader.Read()) {
                _maxImages = (int)reader.GetInt64(0);
            }
        }

        var imageCount = 0;
        lock (_lock) {
            using var countCommand = new SqliteCommand(
                $"SELECT COUNT(*) FROM {TableImages}",
                _sqlConnection);
            imageCount = Convert.ToInt32(countCommand.ExecuteScalar());
        }
 
        var numVectors = Math.Max(_maxImages + 10000, imageCount + 10000);
        _vectors = new float[numVectors * AppConsts.VectorSize];
        _slotToHash = new string[numVectors];
        Array.Fill(_slotToHash, string.Empty);
        var allVectorsBytes = MemoryMarshal.AsBytes(_vectors.AsSpan());
        var bytesPerVector = AppConsts.VectorSize * sizeof(float);
        var counter = 0;
        lock (_lock) {
            using var command = new SqliteCommand(
                $@"SELECT {AttributeHash}, {AttributeVector} FROM {TableImages};",
                _sqlConnection);
            using var reader = command.ExecuteReader(CommandBehavior.SequentialAccess);
            var dt = DateTime.Now;
            while (reader.Read()) {
                var hash = reader.GetString(0);
                using (var stream = reader.GetStream(1)) {
                    stream.ReadExactly(allVectorsBytes.Slice(counter * bytesPerVector, bytesPerVector));
                }

                _hashToIndex[hash] = counter;
                _slotToHash[counter] = hash;
                counter++;
                if (DateTime.Now.Subtract(dt).TotalMilliseconds >= AppConsts.TimeLapse) {
                    dt = DateTime.Now;
                    progress?.Report($"Loaded {counter} vectors{AppConsts.CharEllipsis}");
                }
            }
        }

        _freeSlots = new Stack<int>(Enumerable.Range(counter, numVectors - counter).Reverse());
        progress?.Report($"Loaded {counter} vectors");
        LoadTags();
        LoadRecent();
    }


    // the folders may be on a RAM disk which is empty after a reboot
    private void CreateFolders(IProgress<string>? progress)
    {
        foreach (var folder in new[] { _import_path, _export_path, _bad_path }) {
            try {
                Directory.CreateDirectory(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                progress?.Report($"folder {folder} is not created: {exception.Message}");
            }
        }
    }

    public IEnumerable<string> GetAllHashes()
    {
        lock (_lock) {
            return [.. _hashToIndex.Keys];
        }
    }

    public void Dispose()
    {
        lock (_lock) {
            _imgPanels[0]?.Picture?.Dispose();
            _imgPanels[0] = null;
            _imgPanels[1]?.Picture?.Dispose();
            _imgPanels[1] = null;
            _texture?.Dispose();
            UnloadSiglip();
            _sqlConnection.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
