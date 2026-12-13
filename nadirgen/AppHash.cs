using System.Buffers;
using System.Security.Cryptography;

namespace nadirgen;

public static class AppHash
{
    private const string Alphabet = "0123456789abcdefghijkmnpqrstuvxz";
    private static readonly SearchValues<char> ValidChars = SearchValues.Create(Alphabet);

    public static string GetHash(ReadOnlySpan<byte> data)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(data, hash);

        Span<char> result = stackalloc char[16];
        for (int block = 0; block < 2; block++) {
            ulong buffer = 0;
            for (int i = 0; i < 5; i++) buffer = (buffer << 8) | hash[block * 5 + i];
            for (int i = 0; i < 8; i++) result[block * 8 + i] = Alphabet[(int)(buffer >> (35 - 5 * i)) & 0x1F];
        }

        return new string(result);
    }

    public static string GetHash(byte[] data) => GetHash(data.AsSpan());

    public static bool IsValidHash(ReadOnlySpan<char> hash) =>
        hash.Length == 16 && !hash.ContainsAnyExcept(ValidChars);
}
