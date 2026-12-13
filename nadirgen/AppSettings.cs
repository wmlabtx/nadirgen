using System.IO;
using System.Text.Json;

namespace nadirgen;

public sealed class AppSettings
{
    public string MineralsPath { get; init; } = string.Empty;
    public string ModelsPath { get; init; } = string.Empty;
    public string ImportPath { get; init; } = string.Empty;
    public string KeyFile { get; init; } = string.Empty;
    public string DatabaseFile { get; init; } = string.Empty;
    public string ExportPath { get; init; } = string.Empty;
    public string BadPath { get; init; } = string.Empty;

    public static AppSettings Current { get; set; } = Load();

    private static readonly JsonSerializerOptions _options = new() {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static AppSettings Load(string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        if (!File.Exists(path)) {
            return new AppSettings();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<AppSettings>(json, _options) ?? new AppSettings();
    }
}