using Microsoft.Data.Sqlite;

namespace nadirgen;

public sealed record TagInfo(string Description, byte[]? Thumbnail);

public sealed record TagUsage(string Code, string Description, int Count);

public sealed partial class Minerals : IDisposable
{
    public const int TagThumbnailSize = 128;
    private const int TagThumbnailQuality = 80;

    private readonly Dictionary<string, TagInfo> _tags = [];

    private static string ThumbnailPassword(string code) => $"tag:{code}";

    private void LoadTags()
    {
        lock (_lock) {
            _tags.Clear();
            using var command = new SqliteCommand(
                $"SELECT {AttributeCode}, {AttributeDescription}, {AttributeThumbnail} FROM {TableTags}",
                _sqlConnection);
            using var reader = command.ExecuteReader();
            while (reader.Read()) {
                var code = reader.GetString(0);
                var thumbnail = reader.IsDBNull(2) ? null : AppCrypto.Decrypt((byte[])reader.GetValue(2), ThumbnailPassword(code), _key);
                _tags[code] = new TagInfo(reader.GetString(1), thumbnail);
            }
        }
    }

    public List<TagUsage> GetTagsByPopularity()
    {
        // one-letter code must not be followed by a lowercase letter, otherwise "B" would match "Ba"
        var sql = $"""
            SELECT t.{AttributeCode}, t.{AttributeDescription}, COUNT(m.{AttributeHash}) AS usage
            FROM {TableTags} t
            LEFT JOIN {TableImages} m ON
                (length(t.{AttributeCode}) = 2 AND instr(m.{AttributeTags}, t.{AttributeCode}) > 0) OR
                (length(t.{AttributeCode}) = 1 AND (m.{AttributeTags} GLOB '*' || t.{AttributeCode} OR m.{AttributeTags} GLOB '*' || t.{AttributeCode} || '[^a-z]*'))
            WHERE t.{AttributeCode} <> ''
            GROUP BY t.{AttributeCode}
            ORDER BY usage DESC, t.{AttributeCode}
            """;
        var result = new List<TagUsage>();
        lock (_lock) {
            using var command = new SqliteCommand(sql, _sqlConnection);
            using var reader = command.ExecuteReader();
            while (reader.Read()) {
                result.Add(new TagUsage(reader.GetString(0), reader.GetString(1), reader.GetInt32(2)));
            }
        }

        return result;
    }

    public bool AddTag(int id, string code)
    {
        if (GetPanel(id) is not { } panel || SplitTags(panel.Img.Tags).Contains(code)) {
            return false;
        }

        SetTags(panel.Img, panel.Img.Tags + code);
        UpdatePanel(id, panel);
        return true;
    }

    public bool RemoveTag(int id, string code)
    {
        if (GetPanel(id) is not { } panel) {
            return false;
        }

        var codes = SplitTags(panel.Img.Tags);
        if (code.Length == 0 || !codes.Remove(code)) {
            return false;
        }

        SetTags(panel.Img, string.Concat(codes));
        UpdatePanel(id, panel);
        return true;
    }

    public Dictionary<string, TagInfo> GetAllTagInfo(IProgress<string>? progress)
    {
        string[] codes;
        lock (_lock) {
            codes = [.. _tags.Keys];
        }

        return GetTagInfo(codes, progress);
    }

    public Dictionary<string, TagInfo> GetPanelTagInfo(IProgress<string>? progress)
    {
        string[] tags;
        lock (_lock) {
            tags = [.. _imgPanels.Where(panel => panel.HasValue).Select(panel => panel!.Value.Img.Tags)];
        }

        return GetTagInfo(tags.SelectMany(SplitTags).Where(code => code.Length > 0), progress);
    }

    public Dictionary<string, TagInfo> GetTagInfo(IEnumerable<string> codes, IProgress<string>? progress)
    {
        var result = new Dictionary<string, TagInfo>();
        foreach (var code in codes.Distinct()) {
            var thumbnail = GetTagThumbnail(code, progress);
            lock (_lock) {
                result[code] = new TagInfo(_tags.TryGetValue(code, out var info) ? info.Description : string.Empty, thumbnail);
            }
        }

        return result;
    }

    // the panel picture may be a XOR composite, so the file is read again
    public byte[]? CreatePanelThumbnail(int id) => GetPanel(id) is { } panel ? CreateThumbnail(panel.Hash) : null;

    private byte[]? CreateThumbnail(string hash)
    {
        var data = AppFile.ReadData(hash, _minerals_path, _key);
        var img = GetImg(hash);
        if (data is null || !AppPicture.TryLoad(data, img.RotateMode, img.FlipMode, out var picture)) {
            return null;
        }

        using (picture) {
            return picture.ToThumbnailJpeg(TagThumbnailSize, TagThumbnailQuality);
        }
    }

    public static bool IsValidTagCode(string code) =>
        code.Length is 1 or 2 && char.IsAsciiLetterUpper(code[0]) && (code.Length == 1 || char.IsAsciiLetterLower(code[1]));

    public bool HasTag(string code)
    {
        lock (_lock) {
            return _tags.ContainsKey(code);
        }
    }

    public bool CreateTag(string code, string description, byte[] thumbnail)
    {
        lock (_lock) {
            if (!IsValidTagCode(code) || _tags.ContainsKey(code)) {
                return false;
            }

            using var command = new SqliteCommand(
                $"INSERT INTO {TableTags} ({AttributeCode}, {AttributeDescription}, {AttributeThumbnail}) VALUES (@code, @description, @thumbnail)",
                _sqlConnection);
            command.Parameters.AddWithValue("@code", code);
            command.Parameters.AddWithValue("@description", description);
            command.Parameters.AddWithValue("@thumbnail", AppCrypto.Encrypt(thumbnail, ThumbnailPassword(code), _key));
            command.ExecuteNonQuery();
            _tags[code] = new TagInfo(description, thumbnail);
            return true;
        }
    }

    public byte[]? GetTagThumbnail(string code, IProgress<string>? progress = null)
    {
        lock (_lock) {
            if (_tags.TryGetValue(code, out var known) && known.Thumbnail is not null) {
                return known.Thumbnail;
            }
        }

        var hash = FindImgWithTag(code);
        if (hash is null) {
            return null;
        }

        progress?.Report($"Generating thumbnail for {code}{AppConsts.CharEllipsis}");
        if (CreateThumbnail(hash) is not { } thumbnail) {
            return null;
        }

        lock (_lock) {
            using var update = new SqliteCommand(
                $"UPDATE {TableTags} SET {AttributeThumbnail} = @thumbnail WHERE {AttributeCode} = @code",
                _sqlConnection);
            update.Parameters.AddWithValue("@thumbnail", AppCrypto.Encrypt(thumbnail, ThumbnailPassword(code), _key));
            update.Parameters.AddWithValue("@code", code);
            update.ExecuteNonQuery();
            _tags[code] = new TagInfo(_tags.TryGetValue(code, out var info) ? info.Description : string.Empty, thumbnail);
        }

        return thumbnail;
    }

    private string? FindImgWithTag(string code)
    {
        lock (_lock) {
            using var command = new SqliteCommand(
                code.Length == 0
                    ? $"SELECT {AttributeHash}, {AttributeTags} FROM {TableImages} WHERE {AttributeTags} = '' ORDER BY {AttributeRecycled} <> '', {AttributeHash}"
                    : $"SELECT {AttributeHash}, {AttributeTags} FROM {TableImages} WHERE {AttributeTags} LIKE '%' || @code || '%' ORDER BY {AttributeRecycled} <> '', {AttributeHash}",
                _sqlConnection);
            command.Parameters.AddWithValue("@code", code);
            using var reader = command.ExecuteReader();
            string? first = null;
            while (reader.Read()) {
                var tags = reader.GetString(1);
                if (!SplitTags(tags).Contains(code)) {
                    continue;
                }

                if (tags == code) {
                    return reader.GetString(0);
                }

                first ??= reader.GetString(0);
            }

            return first;
        }
    }
}
