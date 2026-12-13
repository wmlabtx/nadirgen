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
                return new Img(string.Empty, DateTime.MinValue, RotateMode.None, FlipMode.None, 0, string.Empty, 0);
            }

            return new Img(
                Hash: hash,
                LastView: new DateTime(reader.GetInt64(0)),
                RotateMode: (RotateMode)reader.GetInt32(1),
                FlipMode: (FlipMode)reader.GetInt32(2),
                Counter: reader.GetInt32(3),
                Tags: reader.GetString(4),
                Recycled: reader.GetInt32(5));
        }
    }

    public Img MarkShown(Img img, DateTime lastView)
    {
        var codes = SplitTags(img.Tags);
        lock (_lock) {
            using var transaction = _sqlConnection.BeginTransaction();
            UpdateImgInDatabase(img.Hash, transaction, (AttributeLastView, lastView.Ticks), (AttributeCounter, img.Counter + 1));
            UpdateTagsLastView(codes, lastView, transaction);
            transaction.Commit();
        }

        return img with { LastView = lastView, Counter = img.Counter + 1 };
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

    public bool DeleteImg(string hash)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"SELECT {AttributeRecycled} FROM {TableImages} WHERE {AttributeHash} = @hash",
                _sqlConnection);
            command.Parameters.AddWithValue("@hash", hash);
            var recycled = command.ExecuteScalar() is long value
                ? (int)value
                : throw new InvalidDataException($"Image {hash} not found");

            if (recycled < MaxRecycled) {
                UpdateImgInDatabase(hash, null, (AttributeRecycled, recycled + 1));
                return false;
            }

            RemoveImg(hash);
            return true;
        }
    }

    public void ConfirmImg(string hash) =>
        UpdateImgInDatabase(hash, null, (AttributeRecycled, 0));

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

    public string GetX()
    {
        lock (_lock) {
            var tagLastView = new Dictionary<string, long>();
            using (var command = new SqliteCommand($"SELECT {AttributeCode}, {AttributeLastView} FROM {TableTags}", _sqlConnection)) {
                using var reader = command.ExecuteReader();
                while (reader.Read()) {
                    tagLastView[reader.GetString(0)] = reader.GetInt64(1);
                }
            }

            var newest = tagLastView.Count == 0 ? 0 : tagLastView.Values.Max();
            var justShown = tagLastView.Where(pair => pair.Value == newest).Select(pair => pair.Key).ToHashSet();

            long untaggedCount = 0, untaggedViews = 0, taggedCount = 0, taggedViews = 0;
            using (var stats = new SqliteCommand(
                $"SELECT {AttributeTags} = '', COUNT(*), COALESCE(SUM({AttributeCounter}), 0) FROM {TableImages} GROUP BY {AttributeTags} = ''",
                _sqlConnection)) {
                using var reader = stats.ExecuteReader();
                while (reader.Read()) {
                    if (reader.GetInt64(0) == 1) {
                        (untaggedCount, untaggedViews) = (reader.GetInt64(1), reader.GetInt64(2));
                    }
                    else {
                        (taggedCount, taggedViews) = (reader.GetInt64(1), reader.GetInt64(2));
                    }
                }
            }

            var skip = JsonSerializer.Serialize(_unreadable);
            const string notSkipped = $"{AttributeHash} NOT IN (SELECT value FROM json_each(@skip))";

            // untagged images get the same average number of views per image as tagged ones
            if (untaggedCount > 0 && (taggedCount == 0 || untaggedViews * taggedCount <= taggedViews * untaggedCount)) {
                using var oldest = new SqliteCommand(
                    $"SELECT {AttributeHash} FROM {TableImages} WHERE {AttributeTags} = '' AND {notSkipped} ORDER BY {AttributeLastView}, {AttributeHash} LIMIT 1",
                    _sqlConnection);
                oldest.Parameters.AddWithValue("@skip", skip);
                if (oldest.ExecuteScalar() is string untagged) {
                    return untagged;
                }
            }

            var groups = new List<(List<string> Codes, long LastView, string Hash)>();
            using (var select = new SqliteCommand(
                $"SELECT {AttributeTags}, MIN({AttributeLastView}), {AttributeHash} FROM {TableImages} WHERE {AttributeTags} <> '' AND {notSkipped} GROUP BY {AttributeTags}",
                _sqlConnection)) {
                select.Parameters.AddWithValue("@skip", skip);
                using var rows = select.ExecuteReader();
                while (rows.Read()) {
                    groups.Add((SplitTags(rows.GetString(0)), rows.GetInt64(1), rows.GetString(2)));
                }
            }

            var allowed = groups.Where(group => !group.Codes.Any(justShown.Contains)).ToList();
            return (allowed.Count > 0 ? allowed : groups)
                .OrderBy(group => group.Codes.Min(code => tagLastView.GetValueOrDefault(code)))
                .ThenBy(group => group.LastView)
                .Select(group => group.Hash)
                .FirstOrDefault() ?? string.Empty;
        }
    }

    public void UpdateTagsLastView(string tags, DateTime lastView)
    {
        var codes = SplitTags(tags);
        lock (_lock) {
            using var transaction = _sqlConnection.BeginTransaction();
            UpdateTagsLastView(codes, lastView, transaction);
            transaction.Commit();
        }
    }

    private void UpdateTagsLastView(List<string> codes, DateTime lastView, SqliteTransaction transaction)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                $"""
                INSERT INTO {TableTags} ({AttributeCode}, {AttributeLastView}) VALUES (@code, @lastview)
                ON CONFLICT ({AttributeCode}) DO UPDATE SET {AttributeLastView} = excluded.{AttributeLastView}
                """,
                _sqlConnection,
                transaction);
            var code = command.Parameters.Add("@code", SqliteType.Text);
            command.Parameters.AddWithValue("@lastview", lastView.Ticks);
            foreach (var value in codes) {
                code.Value = value;
                command.ExecuteNonQuery();
            }
        }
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
        const int maxWindow = 1000;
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
