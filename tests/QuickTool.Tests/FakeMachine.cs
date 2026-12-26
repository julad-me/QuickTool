namespace QuickTool.Tests;

/// <summary>Máy giả: nhớ giá trị từng cài đặt và ghi lại thứ tự các lần đổi.</summary>
sealed class FakeMachine
{
    readonly Dictionary<string, Setting> _settings = [];

    public List<string> Calls { get; } = [];

    /// <summary>Những cài đặt nhận lệnh nhưng không đổi, như Windows đôi khi làm.</summary>
    public HashSet<string> Stuck { get; } = [];

    public FakeMachine()
    {
        Add("hdr:X", "HDR", SettingKind.Toggle, "0", s => s with { ApplyOrder = 4 });
        Add("audio.output", "Đầu ra âm thanh", SettingKind.Choice, "id-tai", s => s with
        {
            ApplyOrder = 0,
            Options = [new("id-tai", "Headphones") { FullName = "Headphones (Logitech)" }, new("id-loa", "Speakers") { FullName = "Speakers (Realtek)" }],
        });
        Add("resolution:X", "Độ phân giải", SettingKind.Choice, "2560x1440", s => s with
        {
            ApplyOrder = 2,
            Options = [new("2560x1440", "2560 × 1440"), new("1920x1080", "1920 × 1080")],
        });
        Add("rate:X", "Tần số quét", SettingKind.Choice, "60", s => s with { ApplyOrder = 3, DependsOn = "resolution:X" });
        Add("audio.volume", "Âm lượng", SettingKind.Range, "50", s => s with { Unit = "%" });
        Add("display.off", "Tắt màn hình", SettingKind.Action, null, s => s);
    }

    public SettingsHub Hub => new([.. _settings.Keys.Select<string, SettingSource>(id => () => [Get(id)])]);

    public IReadOnlyList<Setting> Now => Hub.Read();

    public string? this[string id]
    {
        get => _settings[id].Value;
        set => _settings[id] = _settings[id] with { Value = value };
    }

    public void Change(string id, Func<Setting, Setting> change) => _settings[id] = change(_settings[id]);

    Setting Get(string id)
    {
        var setting = _settings[id];
        // Như màn hình thật: mức 240 Hz chỉ có ở độ phân giải thấp.
        return id != "rate:X" ? setting : setting with
        {
            Options = [.. (this["resolution:X"] == "1920x1080" ? new[] { "60", "240" } : ["60", "165"]).Select(hz => new Option(hz, hz + " Hz"))],
        };
    }

    void Add(string id, string name, SettingKind kind, string? value, Func<Setting, Setting> more) =>
        _settings[id] = more(new Setting(id, name, kind, SettingGroup.Display, "", v =>
        {
            Calls.Add($"{id}={v}");
            if (!Stuck.Contains(id)) this[id] = v;
        })
        { Value = value, Timeout = TimeSpan.FromMilliseconds(1) });
}
