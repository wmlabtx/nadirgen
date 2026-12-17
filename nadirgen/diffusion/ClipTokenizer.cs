using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace nadirgen.diffusion;

public sealed partial class ClipTokenizer
{
    public const int MaxLength = 77;
    public const int BosTokenId = 49406; // <|startoftext|>
    public const int EosTokenId = 49407; // <|endoftext|>, also used as padding

    private readonly Dictionary<string, int> _vocab;
    private readonly Dictionary<(string, string), int> _mergeRanks;
    private readonly string[] _byteToUnicode;
    private readonly Dictionary<string, string[]> _cache = [];

    [GeneratedRegex(@"<\|startoftext\|>|<\|endoftext\|>|'s|'t|'re|'ve|'m|'ll|'d|[\p{L}]+|[\p{N}]|[^\s\p{L}\p{N}]+", RegexOptions.IgnoreCase)]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private ClipTokenizer(Dictionary<string, int> vocab, Dictionary<(string, string), int> mergeRanks)
    {
        _vocab = vocab;
        _mergeRanks = mergeRanks;
        _byteToUnicode = BuildByteToUnicode();
    }

    public static ClipTokenizer Load(string tokenizerDir)
    {
        var vocab = JsonSerializer.Deserialize<Dictionary<string, int>>(
                        File.ReadAllText(Path.Combine(tokenizerDir, "vocab.json")))
                    ?? throw new InvalidDataException("vocab.json is empty");

        var ranks = new Dictionary<(string, string), int>();
        foreach (var line in File.ReadLines(Path.Combine(tokenizerDir, "merges.txt")))
        {
            if (line.StartsWith("#version") || line.Length == 0) continue;
            var space = line.IndexOf(' ');
            if (space <= 0) continue;
            ranks.TryAdd((line[..space], line[(space + 1)..]), ranks.Count);
        }
        return new ClipTokenizer(vocab, ranks);
    }

    public int[] Encode(string text) => Encode(text, EosTokenId);

    // false when Encode would cut the end of the text off
    public bool Fits(string text) => Tokenize(text).Count < MaxLength;

    // the start token and the words, without a limit
    private List<int> Tokenize(string text)
    {
        var ids = new List<int>(MaxLength) { BosTokenId };
        text = Whitespace().Replace(text, " ").Trim().ToLowerInvariant();

        foreach (Match m in WordPattern().Matches(text))
        {
            var unicodeWord = string.Concat(Encoding.UTF8.GetBytes(m.Value).Select(b => _byteToUnicode[b]));
            foreach (var piece in Bpe(unicodeWord))
                if (_vocab.TryGetValue(piece, out var id)) ids.Add(id);
        }

        return ids;
    }

    public int[] Encode(string text, int padId)
    {
        var ids = Tokenize(text);
        if (ids.Count > MaxLength - 1) ids.RemoveRange(MaxLength - 1, ids.Count - (MaxLength - 1));
        ids.Add(EosTokenId);
        while (ids.Count < MaxLength) ids.Add(padId);
        return ids.ToArray();
    }

    private string[] Bpe(string token)
    {
        if (_cache.TryGetValue(token, out var cached)) return cached;

        var word = new List<string>(token.Length);
        for (int i = 0; i < token.Length - 1; i++) word.Add(token[i].ToString());
        word.Add(token[^1] + "</w>");

        while (word.Count > 1)
        {
            int bestRank = int.MaxValue;
            (string, string) best = default;
            for (int i = 0; i < word.Count - 1; i++)
                if (_mergeRanks.TryGetValue((word[i], word[i + 1]), out var r) && r < bestRank)
                    (bestRank, best) = (r, (word[i], word[i + 1]));
            if (bestRank == int.MaxValue) break;

            var merged = new List<string>(word.Count);
            for (int i = 0; i < word.Count; i++)
            {
                if (i < word.Count - 1 && word[i] == best.Item1 && word[i + 1] == best.Item2)
                {
                    merged.Add(best.Item1 + best.Item2);
                    i++;
                }
                else merged.Add(word[i]);
            }
            word = merged;
        }

        var result = word.ToArray();
        _cache[token] = result;
        return result;
    }

    private static string[] BuildByteToUnicode()
    {
        var map = new string[256];
        var printable = new HashSet<int>();
        for (int b = '!'; b <= '~'; b++) printable.Add(b);
        for (int b = '¡'; b <= '¬'; b++) printable.Add(b);
        for (int b = '®'; b <= 'ÿ'; b++) printable.Add(b);

        int n = 0;
        for (int b = 0; b < 256; b++) {
            map[b] = printable.Contains(b) ? ((char)b).ToString() : ((char)(256 + n++)).ToString();
        }

        return map;
    }
}
