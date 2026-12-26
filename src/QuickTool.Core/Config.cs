namespace QuickTool;

/// <summary>Mọi thứ người dùng đã chọn, được lưu trong <c>config.json</c>.</summary>
public sealed record Config
{
    /// <summary>Mã dùng cho phím tắt mở bảng nút.</summary>
    public const string PanelId = "panel";

    public int Version { get; init; } = 2;

    public IReadOnlyList<Logic> Logics { get; init; } = [];

    /// <summary>Những cài đặt người dùng tự chọn hiện hoặc ẩn trong bảng nút. Cài đặt không có ở đây thì theo mặc định.</summary>
    public IReadOnlyDictionary<string, bool> Shown { get; init; } = new Dictionary<string, bool>();

    /// <summary>Những mục có biểu tượng riêng cạnh đồng hồ.</summary>
    public IReadOnlyList<string> Pinned { get; init; } = [];

    /// <summary>Phím tắt theo mã cài đặt hoặc mã logic, ví dụ <c>"hdr:ABC1234": "Ctrl+Alt+H"</c>.</summary>
    public IReadOnlyDictionary<string, string> Hotkeys { get; init; } = new Dictionary<string, string>();

    /// <summary>Những chế độ màn hình người dùng đã xác nhận là xem được, nên lần sau không hỏi lại.</summary>
    public IReadOnlyList<string> KeptModes { get; init; } = [];

    /// <summary>Đã trả lời thẻ chào mừng ở lần chạy đầu.</summary>
    public bool Welcomed { get; init; }

    public bool IsShown(Setting setting) => Shown.GetValueOrDefault(setting.Id, !setting.Extra);

    public Config Show(string id, bool shown) => this with { Shown = new Dictionary<string, bool>(Shown) { [id] = shown } };

    public Config Pin(string id, bool pinned) => pinned == Pinned.Contains(id) ? this : this with { Pinned = pinned ? [.. Pinned, id] : [.. Pinned.Where(p => p != id)] };

    /// <summary>Đặt hoặc bỏ phím tắt. Phím đang thuộc về mục khác thì được chuyển sang mục này.</summary>
    public Config Bind(string id, string? hotkey)
    {
        var hotkeys = Hotkeys.Where(h => h.Key != id && h.Value != hotkey).ToDictionary();
        if (hotkey is not null) hotkeys[id] = hotkey;
        return this with { Hotkeys = hotkeys };
    }

    public Config Keep(string mode) => KeptModes.Contains(mode) ? this : this with { KeptModes = [.. KeptModes, mode] };

    /// <summary>Thêm logic mới, hoặc thay logic có cùng mã.</summary>
    public Config Put(Logic logic) => this with
    {
        Logics = Logics.Any(l => l.Id == logic.Id) ? [.. Logics.Select(l => l.Id == logic.Id ? logic : l)] : [.. Logics, logic],
    };

    /// <summary>Xóa logic cùng biểu tượng và phím tắt của nó.</summary>
    public Config Remove(string logicId) => Pin(logicId, false).Bind(logicId, null) with { Logics = [.. Logics.Where(l => l.Id != logicId)] };

    /// <summary>Chuyển logic lên (-1) hoặc xuống (1) một bậc.</summary>
    public Config Move(string logicId, int step)
    {
        var logics = Logics.ToList();
        var from = logics.FindIndex(l => l.Id == logicId);
        var to = from + step;
        if (from < 0 || to < 0 || to >= logics.Count) return this;
        (logics[from], logics[to]) = (logics[to], logics[from]);
        return this with { Logics = logics };
    }
}
