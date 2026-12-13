using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace nadirgen;

public static class AppCrypto
{
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private static readonly byte[] PasswordSalt = "{mex}"u8.ToArray();

    private const string PasswordSaltLegacy = "{mzx}";
    private static readonly byte[] AesIvLegacy = {
            0xE1, 0xD9, 0x94, 0xE6, 0xE6, 0x43, 0x39, 0x34,
            0x33, 0x0A, 0xCC, 0x9E, 0x7D, 0x66, 0x97, 0x16
        };

    private static byte[] DeriveKeyBytes(ReadOnlySpan<char> password) =>
        Rfc2898DeriveBytes.Pbkdf2(password, PasswordSalt, 100_000, HashAlgorithmName.SHA256, KeySize);

    private static byte[] DeriveKeyBytes(ReadOnlySpan<char> password, byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeySize) throw new ArgumentException($"Key must be {KeySize} bytes", nameof(key));

        var passwordKey = DeriveKeyBytes(password);
        try {
            return HMACSHA256.HashData(key, passwordKey);
        }
        finally {
            CryptographicOperations.ZeroMemory(passwordKey);
        }
    }

    public static void EncryptToStream(ReadOnlySpan<byte> data, ReadOnlySpan<char> password, Stream outputStream) =>
        outputStream.Write(Encrypt(data, password));

    public static byte[] Encrypt(ReadOnlySpan<byte> data, ReadOnlySpan<char> password) =>
        EncryptAndClear(data, DeriveKeyBytes(password));

    public static byte[] Encrypt(ReadOnlySpan<byte> data, ReadOnlySpan<char> password, byte[] key) =>
        EncryptAndClear(data, DeriveKeyBytes(password, key));

    private static byte[] EncryptAndClear(ReadOnlySpan<byte> data, byte[] key)
    {
        try
        {
            var result = new byte[NonceSize + data.Length + TagSize];
            var resultSpan = result.AsSpan();

            var nonce = resultSpan[..NonceSize];
            RandomNumberGenerator.Fill(nonce);

            var ciphertext = resultSpan.Slice(NonceSize, data.Length);
            var tag = resultSpan.Slice(NonceSize + data.Length, TagSize);

            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, data, ciphertext, tag);

            return result;
        }
        finally {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public static byte[]? Decrypt(ReadOnlySpan<byte> encryptedData, ReadOnlySpan<char> password) =>
        DecryptAndClear(encryptedData, DeriveKeyBytes(password));

    public static byte[]? Decrypt(ReadOnlySpan<byte> encryptedData, ReadOnlySpan<char> password, byte[] key) =>
        DecryptAndClear(encryptedData, DeriveKeyBytes(password, key));

    private static byte[]? DecryptAndClear(ReadOnlySpan<byte> encryptedData, byte[] key)
    {
        if (encryptedData.Length < NonceSize + TagSize)
            return null;

        var nonce = encryptedData[..NonceSize];
        var cipherLen = encryptedData.Length - NonceSize - TagSize;

        var ciphertext = encryptedData.Slice(NonceSize, cipherLen);
        var tag = encryptedData.Slice(NonceSize + cipherLen, TagSize);

        try {
            var result = new byte[cipherLen];
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, result);
            return result;
        }
        catch (CryptographicException) {
            return null;
        }
        finally {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public static byte[]? DecryptFromStream(Stream inputStream, ReadOnlySpan<char> password)
    {
        using var ms = new MemoryStream(capacity: 16 * 1024);
        inputStream.CopyTo(ms);
        var buffer = ms.GetBuffer();
        var length = (int)ms.Length;
        return Decrypt(buffer.AsSpan(0, length), password);
    }

    public static byte[]? DecryptLegacy(byte[] array, string password)
    {
        var passwordBytes = Encoding.ASCII.GetBytes(password + PasswordSaltLegacy);
        var key = SHA256.HashData(passwordBytes);
        try {
            using var aes = Aes.Create();
            aes.Key = key;
            return aes.DecryptCbc(array, AesIvLegacy);
        }
        catch (CryptographicException) {
            return null;
        }
        finally {
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
