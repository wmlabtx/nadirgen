using nadirgen;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace tests;

[TestClass]
public class AppCryptoTest
{
    private const string TestPassword = "test_password_for_encryption";
    private static string SourceDir([CallerFilePath] string sourceFile = "") => Path.GetDirectoryName(sourceFile)!;
    private static string FilesDir() => Directory.CreateDirectory(Path.Combine(SourceDir(), "files", "crypto")).FullName;

    [TestMethod]
    public void Encrypt_Decrypt_Roundtrip()
    {
        var originalData = "Hello, test data!"u8.ToArray();
        var encrypted = AppCrypto.Encrypt(originalData, TestPassword);
        var decrypted = AppCrypto.Decrypt(encrypted, TestPassword);

        Assert.IsNotNull(decrypted);
        Assert.IsTrue(originalData.AsSpan().SequenceEqual(decrypted));
    }

    [TestMethod]
    public void Decrypt_WrongPassword_ReturnsNull()
    {
        var originalData = "Secret data"u8.ToArray();
        var encrypted = AppCrypto.Encrypt(originalData, TestPassword);
        var decrypted = AppCrypto.Decrypt(encrypted, "wrong_password");

        Assert.IsNull(decrypted);
    }

    [TestMethod]
    public void Encrypt_Decrypt_WithKeyFile()
    {
        var data = "Secret data"u8.ToArray();
        var key = RandomNumberGenerator.GetBytes(32);
        var encrypted = AppCrypto.Encrypt(data, TestPassword, key);

        CollectionAssert.AreEqual(data, AppCrypto.Decrypt(encrypted, TestPassword, key));
        Assert.IsNull(AppCrypto.Decrypt(encrypted, TestPassword, RandomNumberGenerator.GetBytes(32)));
        Assert.IsNull(AppCrypto.Decrypt(encrypted, "wrong_password", key));
        Assert.IsNull(AppCrypto.Decrypt(encrypted, TestPassword));
        Assert.ThrowsExactly<ArgumentException>(() => AppCrypto.Encrypt(data, TestPassword, []));
    }

    /*
    [TestMethod]
    public void Decrypt_CorrectPassword()
    {
        var name = "016b8esrr8kxhqjb";
        var filename = Path.Combine(FilesDir(), name + ".mex");
        var data = File.ReadAllBytes(filename);
        var decrypted = AppCrypto.Decrypt(data, name.ToArray());
    }
    */
}