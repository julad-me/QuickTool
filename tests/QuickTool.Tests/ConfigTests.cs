namespace QuickTool.Tests;

public sealed class ConfigTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("quicktool").FullName;
    ConfigStore Store => new(Path.Combine(_folder, "QuickTool"));

    public void Dispose() => Directory.Delete(_folder, true);

    string Write(string name, string text)
    {
        var path = Path.Combine(_folder, "QuickTool", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    static readonly Logic Movie = new("logic:1", "Xem phim", [new("hdr:ABC1234", "1", "HDR", "Bật")]) { Glyph = "x" };
    static readonly Logic Game = new("logic:2", "Chơi game", []);

    [Fact]
    public void Everything_the_user_chose_loads_back()
    {
        var config = new Config { Welcomed = true }
            .Put(Movie).Show("net.proxy", true).Pin("logic:1", true).Bind("panel", "Ctrl+Alt+D").Keep("rate:X=165");
        Store.Save(config);
        var (loaded, warning) = Store.Load();
        Assert.Null(warning);
        Assert.Equivalent(config, loaded, strict: true);
        Assert.Contains("Xem phim", File.ReadAllText(Path.Combine(_folder, "QuickTool", "config.json")));
    }

    [Fact]
    public void Nothing_saved_yet_gives_an_empty_config()
    {
        var (config, warning) = Store.Load();
        Assert.Null(warning);
        Assert.False(config.Welcomed);
        Assert.Empty(config.Logics);
    }

    [Theory]
    [InlineData("{ hỏng")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{"logics":[{"id":null,"name":"a","steps":[]}]}""")]
    [InlineData("""{"logics":[{"id":"logic:1"}]}""")]
    public void Broken_file_is_kept_aside(string text)
    {
        var path = Write("config.json", text);
        var (config, warning) = Store.Load();
        Assert.Empty(config.Logics);
        Assert.NotNull(warning);
        Assert.False(File.Exists(path));
        Assert.Equal(text, File.ReadAllText(Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!, "config.json.hong-*"))));
    }

    [Fact]
    public void Logics_from_0_2_are_converted_without_the_automatic_ones()
    {
        var path = Write("logics.json", """
            {
              "version": 1,
              "logics": [
                { "id": "1", "name": "Bật/tắt HDR", "hdr": { "action": "toggle", "devicePath": "\\\\?\\DISPLAY#ABC1234#5&1&0&UID4352#{e6}", "displayName": "Man hinh" } },
                { "id": "2", "name": "Logitech", "audio": { "deviceId": "{0.0}.{a}", "deviceName": "Headphones (Logitech)" }, "description": "bản 0.2.0 có ghi dòng này" },
                { "id": "3", "name": "Xem phim", "hdr": { "action": "toggle", "devicePath": "\\\\?\\DISPLAY#ABC1234#5&1&0&UID4352#{e6}", "displayName": "Man hinh" },
                  "audio": { "deviceId": "{0.0}.{b}", "deviceName": "Speakers (Realtek)" } },
                { "id": "4", "name": "Tắt HDR đi", "hdr": { "action": "off", "devicePath": "", "displayName": "TV" } }
              ]
            }
            """);
        var logics = Store.Load().Config.Logics;
        Assert.Equal(["Xem phim", "Tắt HDR đi"], logics.Select(l => l.Name));
        Assert.Equal([new("audio.output", "{0.0}.{b}", "Đầu ra âm thanh", "Speakers (Realtek)"), new("hdr:ABC1234", "1", "HDR", "Bật")], logics[0].Steps);
        Assert.Equal([new("hdr:display", "0", "HDR", "Tắt")], logics[1].Steps);
        Assert.All(logics, l => Assert.StartsWith("logic:", l.Id));
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void A_hotkey_belongs_to_one_item_only()
    {
        var config = new Config().Bind("a", "Ctrl+Alt+H").Bind("b", "Ctrl+Alt+H");
        Assert.Equal(["b"], config.Hotkeys.Keys);
        Assert.Empty(config.Bind("b", null).Hotkeys);
    }

    [Fact]
    public void Removing_a_logic_removes_its_icon_and_hotkey()
    {
        var config = new Config().Put(Movie).Put(Game).Pin(Movie.Id, true).Pin("hdr:X", true).Bind(Movie.Id, "Ctrl+Alt+M").Remove(Movie.Id);
        Assert.Equal([Game], config.Logics);
        Assert.Equal(["hdr:X"], config.Pinned);
        Assert.Empty(config.Hotkeys);
    }

    [Fact]
    public void Putting_a_logic_replaces_it_in_place()
    {
        var config = new Config().Put(Movie).Put(Game).Put(Movie with { Name = "Phim" });
        Assert.Equal(["Phim", "Chơi game"], config.Logics.Select(l => l.Name));
    }

    [Fact]
    public void Moving_stops_at_the_ends()
    {
        var config = new Config().Put(Movie).Put(Game);
        Assert.Equal([Game, Movie], config.Move(Movie.Id, 1).Logics);
        Assert.Equal([Movie, Game], config.Move(Movie.Id, -1).Logics);
        Assert.Equal([Movie, Game], config.Move("không có", 1).Logics);
    }

    [Fact]
    public void Extra_settings_are_hidden_until_the_user_shows_them()
    {
        var proxy = new Setting("net.proxy", "Proxy", SettingKind.Toggle, SettingGroup.Connection, "", _ => { }) { Extra = true };
        Assert.False(new Config().IsShown(proxy));
        Assert.True(new Config().Show("net.proxy", true).IsShown(proxy));
        Assert.False(new Config().Show("net.proxy", false).IsShown(proxy with { Extra = false }));
    }
}
