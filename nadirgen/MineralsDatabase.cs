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
        UpdateImgInDatabase(img.Hash, null, (AttributeLastView, lastView.Ticks), (AttributeCounter, img.Counter + 1));
        return img with { LastView = lastView, Counter = img.Counter + 1 };
    }

    // the turn is taken when the image appears, whatever happens to it later
    public void TakeTurn(string hash, DateTime now)
    {
        lock (_lock) {
            _shows++;
            List<string> codes;
            if (hash == _turn.Hash) {
                // only the tag which got the turn moves back, otherwise shared images could hold another tag forever
                codes = _turn.Code is null ? [] : [_turn.Code];
            }
            else {
                var img = GetImg(hash);
                codes = img.Recycled > 0 ? [] : SplitTags(img.Tags);
            }

            using var transaction = _sqlConnection.BeginTransaction();
            UpdateTagsLastView(codes, now, transaction);
            transaction.Commit();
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
                $"SELECT {AttributeHash} FROM {TableImages} WHERE {AttributeRecycled} > 0",
                _sqlConnection);
            using var reader = command.ExecuteReader();
            while (reader.Read()) {
                result.Add(reader.GetString(0));
            }
        }

        return result;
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

    // untagged and tagged images take turns, and within the tagged turns every tag is equal;
    // images marked for deletion are out of these queues and have a show of their own now and then,
    // images never confirmed also have one but stay in the common queues as well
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

            var skip = JsonSerializer.Serialize(_unreadable);
            const string notSkipped = $"{AttributeHash} NOT IN (SELECT value FROM json_each(@skip))";

            var newestTagged = tagLastView.Where(pair => pair.Key.Length > 0).Select(pair => pair.Value).DefaultIfEmpty().Max();
            var untaggedTurn = tagLastView.GetValueOrDefault(string.Empty) <= newestTagged;

            string? FindUntagged(long? limit)
            {
                using var oldest = new SqliteCommand(
                    $"SELECT {AttributeHash} FROM {TableImages} WHERE {AttributeTags} = '' AND {AttributeRecycled} = 0 AND {notSkipped} AND {AttributeCounter} <= @limit ORDER BY {AttributeLastView}, {AttributeHash} LIMIT 1",
                    _sqlConnection);
                oldest.Parameters.AddWithValue("@skip", skip);
                oldest.Parameters.AddWithValue("@limit", limit ?? long.MaxValue);
                return oldest.ExecuteScalar() as string;
            }

            (string Code, string Hash)? FindTagged(long? limit)
            {
                var oldestOfTag = new Dictionary<string, string>();
                using var select = new SqliteCommand(
                    $"SELECT {AttributeHash}, {AttributeTags} FROM {TableImages} WHERE {AttributeTags} <> '' AND {AttributeRecycled} = 0 AND {notSkipped} AND {AttributeCounter} <= @limit ORDER BY {AttributeLastView}, {AttributeHash}",
                    _sqlConnection);
                select.Parameters.AddWithValue("@skip", skip);
                select.Parameters.AddWithValue("@limit", limit ?? long.MaxValue);
                using var rows = select.ExecuteReader();
                while (rows.Read()) {
                    foreach (var code in SplitTags(rows.GetString(1))) {
                        oldestOfTag.TryAdd(code, rows.GetString(0));
                    }
                }

                return oldestOfTag.Count == 0
                    ? null
                    : oldestOfTag
                        .OrderBy(pair => tagLastView.GetValueOrDefault(pair.Key))
                        .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                        .Select(pair => (pair.Key, pair.Value))
                        .First();
            }

            string? FindOldest(string condition)
            {
                using var oldest = new SqliteCommand(
                    $"SELECT {AttributeHash} FROM {TableImages} WHERE {condition} AND {notSkipped} ORDER BY {AttributeLastView}, {AttributeHash} LIMIT 1",
                    _sqlConnection);
                oldest.Parameters.AddWithValue("@skip", skip);
                return oldest.ExecuteScalar() as string;
            }

            string? FindRecycled() => FindOldest($"{AttributeRecycled} > 0");

            var due = ((_shows + 1) % QueuePeriod) switch {
                RecycledTurn => FindRecycled(),
                NewTurn => FindOldest($"{AttributeCounter} = 0 AND {AttributeRecycled} = 0"),
                _ => null
            };
            if (due is not null) {
                _turn = (due, null);
                return due;
            }

            string? Pick(long? limit)
            {
                var untagged = untaggedTurn ? FindUntagged(limit) : null;
                if (untagged is null && FindTagged(limit) is { } tagged) {
                    _turn = (tagged.Hash, tagged.Code);
                    return tagged.Hash;
                }

                untagged ??= FindUntagged(limit);
                if (untagged is not null) {
                    _turn = (untagged, string.Empty);
                }

                return untagged;
            }

            // a tag whose images are all above the limit gives up its turn; the limit is lifted if nothing else is left
            var shownLimit = GetShownLimit();
            var picked = Pick(shownLimit) ?? (shownLimit is null ? null : Pick(null));
            if (picked is not null) {
                return picked;
            }

            // nothing but marked images is left
            var last = FindRecycled() ?? string.Empty;
            _turn = (last, null);
            return last;
        }
    }

    // the median of the counters of the viewed images, not marked ones, scaled; null while nothing is viewed
    private long? GetShownLimit()
    {
        const string viewed = $"{AttributeCounter} >= 1 AND {AttributeRecycled} = 0";
        using var command = new SqliteCommand(
            $"SELECT {AttributeCounter} FROM {TableImages} WHERE {viewed} ORDER BY {AttributeCounter} LIMIT 1 OFFSET (SELECT COUNT(*) FROM {TableImages} WHERE {viewed}) / 2",
            _sqlConnection);
        return command.ExecuteScalar() is long median ? median * ShownLimitFactor + ShownLimitOffset : null;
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
