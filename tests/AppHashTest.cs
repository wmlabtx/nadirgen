using nadirgen;

namespace tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class AppHashTest
{
    [TestMethod]
    public void GetHash_Main()
    {
        var data = "test data"u8.ToArray();
        var hash = AppHash.GetHash(data);
        Assert.IsNotNull(hash);
        Assert.AreEqual("i5pg09v5ek3krrra", hash);
    }

    [TestMethod]
    [DataRow("0123456789abcdef", true)]
    [DataRow("ghijkmnpqrstuvxz", true)]
    [DataRow("i5pg09v5ek3krrra", true)]

    [DataRow("", false)]
    [DataRow("i5pg09v5ek3krrr", false)]
    [DataRow("i5pg09v5ek3krrraa", false)]

    [DataRow("l5pg09v5ek3krrra", false)]
    [DataRow("i5pg09v5ok3krrra", false)]
    [DataRow("i5pg09v5ek3wrrra", false)]
    [DataRow("i5pg09v5ek3krrry", false)]

    [DataRow("I5PG09V5EK3KRRRA", false)]
    [DataRow("i5pg09v5 k3krrra", false)]
    [DataRow("i5pg09v5-k3krrra", false)]
    [DataRow("i5pg09v5ek3krrrа", false)] // the last letter is cyrillic
    
    public void GetHash_IsValid(string hash, bool expected)
    {
        Assert.AreEqual(expected, AppHash.IsValidHash(hash));
    }
}