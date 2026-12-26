namespace DTool.Tests;

public sealed class LogicStoreTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("dtool").FullName;
    LogicStore Store => new(Path.Combine(_folder, "sub", "logics.json"));

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Saved_logics_load_back()
    {
        List<Logic> logics = [new("1", "Xem phim", new HdrStep(HdrAction.On, @"\\?\DISPLAY#1", "VG27A"), new AudioStep("{0.0}", "Loa")), new("2", "Tai nghe", null, new AudioStep("x", "Tai"))];
        Store.Save(logics);
        Assert.Equal(logics, Store.Load(out var broken));
        Assert.Null(broken);
        Assert.Contains("Xem phim", File.ReadAllText(Store.Path));
    }

    [Fact]
    public void No_file_gives_null() => Assert.Null(Store.Load(out _));

    [Theory]
    [InlineData("{ hỏng")]
    [InlineData("{}")]
    [InlineData("{\"version\":1,\"logics\":[null]}")]
    [InlineData("")]
    public void Broken_file_is_kept_aside(string text)
    {
        Store.Save([]);
        File.WriteAllText(Store.Path, text);
        Assert.Null(Store.Load(out var broken));
        Assert.Equal(text, File.ReadAllText(broken!));
        Assert.False(File.Exists(Store.Path));
    }
}
