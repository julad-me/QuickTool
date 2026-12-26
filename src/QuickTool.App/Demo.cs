namespace QuickTool;

/// <summary>Máy giả có đủ loại thiết bị, để xem thử và kiểm tra giao diện bằng <c>QuickTool.exe --demo</c>. Không đổi gì trên máy thật.</summary>
static class Demo
{
    static readonly Dictionary<string, string> Values = new()
    {
        ["hdr:DEMO"] = Setting.On,
        ["radio.bluetooth"] = Setting.On,
        ["radio.wifi"] = Setting.On,
        ["mic.on"] = Setting.On,
        ["audio.on"] = Setting.On,
        ["files.extensions"] = Setting.On,
        ["desktop.icons"] = Setting.On,
        ["audio.output"] = "tai-nghe",
        ["audio.volume"] = "42",
        ["brightness:DEMO"] = "80",
        ["rate:DEMO"] = "165",
        ["resolution:DEMO"] = "2560x1440",
        ["power.plan"] = "can-bang",
        ["mouse.speed"] = "10",
    };

    public static IReadOnlyList<SettingSource> Sources { get; } =
    [
        () =>
        [
            Toggle("hdr:DEMO", "HDR", SettingGroup.Display, "HDR") with { InMenu = true, ApplyOrder = 4 },
            Toggle("radio.bluetooth", "Bluetooth", SettingGroup.Connection, "\uE702"),
            Toggle("radio.wifi", "Wi-Fi", SettingGroup.Connection, "\uE701"),
            Toggle("mic.on", "Mic", SettingGroup.Sound, "\uE720") with { OffGlyph = "\uEC54" },
            Toggle("power.awake", "Giữ máy luôn thức", SettingGroup.Power, "\uEC32"),
            Toggle("look.dark", "Nền tối", SettingGroup.Look, "\uE793"),
            Toggle("taskbar.autohide", "Tự ẩn taskbar", SettingGroup.Look, "\uE90E"),
            Toggle("files.hidden", "Hiện file ẩn", SettingGroup.Files, "\uE890"),
            Toggle("files.extensions", "Hiện đuôi file", SettingGroup.Files, "\uE8A5"),
            Toggle("desktop.icons", "Biểu tượng desktop", SettingGroup.Files, "\uE7F4"),
            Toggle("mouse.acceleration", "Gia tốc chuột", SettingGroup.Input, "\uE962"),
            Make("display.off", "Tắt màn hình", SettingKind.Action, SettingGroup.Display, "\uE7E8"),
            Toggle("audio.on", "Tiếng", SettingGroup.Sound, "\uE767") with { OffGlyph = "\uE74F", Extra = true },
            Make("audio.volume", "Âm lượng", SettingKind.Range, SettingGroup.Sound, "\uE767") with { Unit = "%", SwitchId = "audio.on" },
            Make("audio.output", "Đầu ra âm thanh", SettingKind.Choice, SettingGroup.Sound, "\uE7F5") with
            {
                InMenu = true,
                ApplyOrder = 0,
                Options =
                [
                    new("tai-nghe", "Headphones") { FullName = "Headphones (Logitech G Pro)", Glyph = "\uE7F6" },
                    new("loa", "Speakers") { FullName = "Speakers (High Definition Audio Device)", Glyph = "\uE7F5" },
                ],
            },
            Make("brightness:DEMO", "Độ sáng", SettingKind.Range, SettingGroup.Display, "\uE706") with { Unit = "%", ApplyOrder = 5 },
            Make("rate:DEMO", "Tần số quét", SettingKind.Choice, SettingGroup.Display, "\uE916") with
            {
                NeedsConfirm = true,
                DependsOn = "resolution:DEMO",
                ApplyOrder = 3,
                Options = [.. new[] { "60", "120", "144", "165" }.Select(hz => new Option(hz, hz + " Hz"))],
            },
            Make("resolution:DEMO", "Độ phân giải", SettingKind.Choice, SettingGroup.Display, "\uE799") with
            {
                NeedsConfirm = true,
                Extra = true,
                ApplyOrder = 2,
                Options = [new("2560x1440", "2560 × 1440"), new("1920x1080", "1920 × 1080")],
            },
            Make("power.plan", "Chế độ nguồn", SettingKind.Choice, SettingGroup.Power, "\uE945") with
            {
                Options = [new("can-bang", "Balanced"), new("manh", "High performance")],
            },
            Make("mouse.speed", "Tốc độ chuột", SettingKind.Range, SettingGroup.Input, "\uE962") with { Min = 1, Max = 20, Extra = true },
        ],
    ];

    static Setting Toggle(string id, string name, SettingGroup group, string glyph) => Make(id, name, SettingKind.Toggle, group, glyph);

    static Setting Make(string id, string name, SettingKind kind, SettingGroup group, string glyph) => new(id, name, kind, group, glyph, value =>
    {
        // Máy thật cũng cần một lúc, nhất là khi màn hình phải đổi chế độ.
        Thread.Sleep(group == SettingGroup.Display && kind != SettingKind.Range ? 600 : 20);
        lock (Values) Values[id] = value;
    })
    {
        Value = Read(id, kind),
    };

    static string? Read(string id, SettingKind kind)
    {
        lock (Values) return Values.GetValueOrDefault(id, kind == SettingKind.Toggle ? Setting.Off : "");
    }
}
