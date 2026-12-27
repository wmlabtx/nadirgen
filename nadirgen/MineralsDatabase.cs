using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.IO;
using System.Runtime.InteropServices;

namespace nadirgen;

public sealed partial class Minerals : IDisposable
{
    public int GetCount()
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT COUNT(*) FROM {TableImages}", 
                _sqlConnection);
            return Convert.ToInt32(command.ExecuteScalar());
        }
    }

    public (int Unviewed, int ViewedOnce) CountUnviewed()
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT COALESCE(SUM({AttributeCounter} = 0), 0), COALESCE(SUM({AttributeCounter} = 1), 0) FROM {TableImages}",
                _sqlConnection);
            using var reader = command.ExecuteReader();
            reader.Read();
            return (reader.GetInt32(0), reader.GetInt32(1));
        }
    }

    public bool ContainsImg(string hash)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT COUNT({AttributeHash}) FROM {TableImages} WHERE {AttributeHash} = @hash",
                _sqlConnection);
            command.Parameters.AddWithValue("@hash", hash);
            return Convert.ToInt32(command.ExecuteScalar()) > 0;
        }
    }

    public Img GetImg(string hash)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"""
                SELECT {AttributeLastView}, {AttributeRotateMode}, {AttributeFlipMode}, {AttributeCounter}, {AttributeTags}, {AttributeRecycled}
                FROM {TableImages} WHERE {AttributeHash} = @hash
                """,
                _sqlConnection);
            command.Parameters.AddWithValue("@hash", hash);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) {
                return new Img(string.Empty, DateTime.MinValue, RotateMode.None, FlipMode.None, 0, string.Empty, string.Empty);
            }

            return new Img(
                Hash: hash,
                LastView: new DateTime(reader.GetInt64(0)),
                RotateMode: (RotateMode)reader.GetInt32(1),
                FlipMode: (FlipMode)reader.GetInt32(2),
                Counter: reader.GetInt32(3),
                Tags: reader.GetString(4),
                Recycled: reader.GetString(5));
        }
    }

    public Img MarkShown(Img img, DateTime lastView)
    {
        UpdateImgInDatabase(img.Hash, null, (AttributeLastView, lastView.Ticks), (AttributeCounter, img.Counter + 1));
        return img with { LastView = lastView, Counter = img.Counter + 1 };
    }

    // the turn is taken when the images appear, whatever happens to them later
    public void TakeTurn(string hashX, string hashY)
    {
        lock (_lock) {
            _shows++;
            // a rotated image is shown again
            if (hashX == _lastShown) {
                return;
            }

            _lastShown = hashX;
            AddRecent(hashX);
            AddRecent(hashY);
        }
    }

    private void AddRecent(string hash)
    {
        if (!HasVector(hash)) {
            return;
        }

        _recent.Enqueue(GetVector(hash).ToArray());
        while (_recent.Count > MaxRecent) {
            _recent.Dequeue();
        }
    }

    private void LoadRecent()
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT {AttributeHash} FROM {TableImages} ORDER BY {AttributeLastView} DESC LIMIT {MaxRecent}",
                _sqlConnection);
            using var reader = command.ExecuteReader();
            var hashes = new List<string>();
            while (reader.Read()) {
                hashes.Add(reader.GetString(0));
            }

            _recent.Clear();
            foreach (var hash in Enumerable.Reverse(hashes)) {
                AddRecent(hash);
            }
        }
    }

    public Img SetTags(Img img, string tags)
    {
        SplitTags(tags);
        UpdateImgInDatabase(img.Hash, null, (AttributeTags, tags));
        return img with { Tags = tags };
    }

    public Img SetOrientation(Img img, RotateMode rotateMode, FlipMode flipMode)
    {
        UpdateImgInDatabase(img.Hash, null, (AttributeRotateMode, (int)rotateMode), (AttributeFlipMode, (int)flipMode));
        return img with { RotateMode = rotateMode, FlipMode = flipMode };
    }

    public void SetVector(Img img, ReadOnlySpan<float> vector)
    {
        lock (_lock) {
            UpdateVector(img.Hash, vector);
            UpdateImgInDatabase(img.Hash, null, (AttributeVector, MemoryMarshal.Cast<float, byte>(vector).ToArray()));
        }
    }

    private void UpdateImgInDatabase(string hash, SqliteTransaction? transaction, params (string Key, object Value)[] values)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"UPDATE {TableImages} SET {string.Join(", ", values.Select(v => $"{v.Key} = @{v.Key}"))} WHERE {AttributeHash} = @hash",
                _sqlConnection,
                transaction);
            foreach (var (key, value) in values) {
                command.Parameters.AddWithValue($"@{key}", value);
            }

            command.Parameters.AddWithValue("@hash", hash);
            command.ExecuteNonQuery();
        }
    }

    public string Export(string hash)
    {
        lock (_lock) {
            var data = AppFile.ReadData(hash, _minerals_path, _key)
                ?? throw new InvalidDataException($"Image {hash} cannot be read");

            var file = AppFile.GetRecycledName(hash, AppPicture.GetExtension(data), _export_path, DateTime.Now);
            SaveVerified(hash, data, file);
            return Path.GetFileName(file);
        }
    }

    private HashSet<string> GetRecycledHashes()
    {
        var result = new HashSet<string>();
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT {AttributeHash} FROM {TableImages} WHERE {AttributeRecycled} <> ''",
                _sqlConnection);
            using var reader = command.ExecuteReader();
            while (reader.Read()) {
                result.Add(reader.GetString(0));
            }
        }

        return result;
    }

    // the first call marks the image with the hash of its partner, the second one removes it
    public bool DeleteImg(string hash, string partner)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT {AttributeRecycled} FROM {TableImages} WHERE {AttributeHash} = @hash",
                _sqlConnection);
            command.Parameters.AddWithValue("@hash", hash);
            var recycled = command.ExecuteScalar() as string
                ?? throw new InvalidDataException($"Image {hash} not found");

            if (recycled.Length == 0) {
                UpdateImgInDatabase(hash, null, (AttributeRecycled, partner));
                return false;
            }

            RemoveImg(hash);
            return true;
        }
    }

    public void ConfirmImg(string hash) =>
        UpdateImgInDatabase(hash, null, (AttributeRecycled, string.Empty));

    private void RemoveImg(string hash)
    {
        lock (_lock) {
            using (var command = new SqliteCommand($"DELETE FROM {TableImages} WHERE {AttributeHash} = @hash", _sqlConnection)) {
                command.Parameters.AddWithValue("@hash", hash);
                command.ExecuteNonQuery();
            }

            RemoveVector(hash);
            File.Delete(AppFile.GetFileName(hash, _minerals_path, AppConsts.PngExtension));
            File.Delete(AppFile.GetFileName(hash, _minerals_path, AppConsts.MexExtension));
            File.Delete(AppFile.GetFileName(hash, _minerals_path, AppConsts.ConvertedExtension));
        }
    }

    private static void SaveVerified(string hash, byte[] data, string file)
    {
        var temp = Path.ChangeExtension(file, ".tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) {
            stream.Write(data);
            stream.Flush(flushToDisk: true);
        }

        if (AppHash.GetHash(File.ReadAllBytes(temp)) != hash) {
            File.Delete(temp);
            throw new IOException($"Image {hash} was not saved to {file}");
        }

        File.Move(temp, file, overwrite: true);
    }

    // new images, never confirmed, have a show of their own, so a series is mixed with viewed images;
    // images marked for deletion are out of all these shows
    public string GetX()
    {
        lock (_lock) {
            const string marked = $"{AttributeRecycled} <> ''";
            const string isNew = $"{AttributeRecycled} = '' AND {AttributeCounter} = 0";
            const string viewed = $"{AttributeRecycled} = '' AND {AttributeCounter} > 0";
            var skip = JsonSerializer.Serialize(_unreadable);

            string[] FindOldest(string condition, int count)
            {
                using var select = new SqliteCommand(
                    $"""
                    SELECT {AttributeHash} FROM {TableImages}
                    WHERE {condition} AND {AttributeHash} NOT IN (SELECT value FROM json_each(@skip))
                    ORDER BY {AttributeLastView}, {AttributeHash} LIMIT {count}
                    """,
                    _sqlConnection);
                select.Parameters.AddWithValue("@skip", skip);
                using var reader = select.ExecuteReader();
                var hashes = new List<string>();
                while (reader.Read()) {
                    hashes.Add(reader.GetString(0));
                }

                return [.. hashes];
            }

            string? FindDifferent(string condition)
            {
                var candidates = FindOldest(condition, Math.Max(Candidates, _hashToIndex.Count / OldestShare));
                Random.Shared.Shuffle(candidates);
                return candidates.Take(Candidates).MaxBy(GetDistanceToRecent);
            }

            var due = ((_shows + 1) % QueuePeriod) switch {
                RecycledTurn when GetRecycledHashes().Count >= MinRecycled => FindOldest(marked, 1),
                NewTurn => FindOldest(isNew, 1),
                OldestTurn when (_shows + 1) % OldestPeriod == _oldestTurn => FindOldest(viewed, 1),
                _ => []
            };

            // nothing but marked images may be left
            return due.FirstOrDefault()
                ?? FindDifferent(viewed)
                ?? FindDifferent(isNew)
                ?? FindOldest(marked, 1).FirstOrDefault()
                ?? string.Empty;
        }
    }

    private float GetDistanceToRecent(string hash)
    {
        var vector = GetVector(hash).ToArray();
        return _recent.Count == 0 ? 0f : _recent.Min(recent => AppSiglip.Distance(vector, recent));
    }

    private static List<string> SplitTags(string tags)
    {
        if (tags.Length == 0) {
            return [string.Empty];
        }

        var codes = new List<string>();
        for (int i = 0; i < tags.Length;) {
            if (!char.IsAsciiLetterUpper(tags[i])) {
                throw new InvalidDataException($"Invalid tags '{tags}'");
            }

            int length = i + 1 < tags.Length && char.IsAsciiLetterLower(tags[i + 1]) ? 2 : 1;
            codes.Add(tags.Substring(i, length));
            i += length;
        }

        return codes;
    }

    private DateTime GetRecommendedLastView()
    {
        const int maxWindow = 10000;
        lock (_lock) {
            using var command = new SqliteCommand(
                $"""
                SELECT MIN({AttributeLastView}), MAX({AttributeLastView}), COUNT(*)
                FROM (
                    SELECT {AttributeLastView}
                    FROM {TableImages}
                    ORDER BY {AttributeLastView} ASC
                    LIMIT {maxWindow}
                );
                """,
                _sqlConnection);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) {
                return DateTime.Now;
            }

            var count = reader.GetInt64(2);
            if (count == 0) {
                return DateTime.Now;
            }

            var minTicks = reader.GetInt64(0);
            if (count == 1) {
                return new DateTime(minTicks).AddMinutes(1);
            }

            var maxTicks = reader.GetInt64(1);
            var ticks = Random.Shared.NextInt64(minTicks, maxTicks + 1);
            return new DateTime(ticks);
        }
    }

    public void AddImg(Img img, Span<float> vector)
    {
        lock (_lock) {
            AddVector(img.Hash, vector);
            using var sqlCommand = _sqlConnection.CreateCommand();
            sqlCommand.CommandText = $@"
            INSERT INTO {TableImages} (
                {AttributeHash},
                {AttributeRotateMode},
                {AttributeFlipMode},
                {AttributeLastView},
                {AttributeCounter},
                {AttributeTags},
                {AttributeRecycled},
                {AttributeVector}
            ) VALUES (
                @{AttributeHash},
                @{AttributeRotateMode},
                @{AttributeFlipMode},
                @{AttributeLastView},
                @{AttributeCounter},
                @{AttributeTags},
                @{AttributeRecycled},
                @{AttributeVector}
            );";
            sqlCommand.Parameters.AddWithValue($"@{AttributeHash}", img.Hash);
            sqlCommand.Parameters.AddWithValue($"@{AttributeRotateMode}", (int)img.RotateMode);
            sqlCommand.Parameters.AddWithValue($"@{AttributeFlipMode}", (int)img.FlipMode);
            sqlCommand.Parameters.AddWithValue($"@{AttributeLastView}", img.LastView.Ticks);
            sqlCommand.Parameters.AddWithValue($"@{AttributeCounter}", img.Counter);
            sqlCommand.Parameters.AddWithValue($"@{AttributeTags}", img.Tags);
            sqlCommand.Parameters.AddWithValue($"@{AttributeRecycled}", img.Recycled);
            var vectorBytes = MemoryMarshal.Cast<float, byte>(GetVector(img.Hash)).ToArray();
            sqlCommand.Parameters.AddWithValue($"@{AttributeVector}", vectorBytes);
            sqlCommand.ExecuteNonQuery();
        }
    }

    /*

    public DateTime GetLastView()
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $@"SELECT MIN({AppConsts.AttributeLastView}) FROM {AppConsts.TableImages};",
                _sqlConnection);
            var result = command.ExecuteScalar();
            var ticks = Convert.ToInt64(result);
            return new DateTime(ticks);
        }
    }
    */
}
