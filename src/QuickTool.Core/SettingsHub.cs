namespace QuickTool;

/// <summary>Gom mọi nguồn cài đặt lại một chỗ. Một nguồn lỗi hoặc chậm không ảnh hưởng tới các nguồn khác.</summary>
/// <param name="onError">Được gọi ở luồng nền khi một nguồn đọc lỗi.</param>
public sealed class SettingsHub(IEnumerable<SettingSource> sources, Action<Exception>? onError = null)
{
    sealed class Entry(SettingSource source)
    {
        public readonly SettingSource Source = source;
        public IReadOnlyList<Setting> Last = [];
        public Task? Running;
    }

    readonly Entry[] _entries = [.. sources.Select(s => new Entry(s))];

    /// <summary>Kết quả đọc gần nhất, có ngay mà không phải chờ.</summary>
    public IReadOnlyList<Setting> Now => [.. _entries.SelectMany(e => e.Last)];

    /// <summary>Đọc lại ở luồng nền. <paramref name="changed"/> được gọi ở luồng của nơi gọi, mỗi khi xong một nguồn.</summary>
    /// <param name="only">Chỉ đọc những nguồn có các mã này, hoặc null để đọc tất cả.</param>
    public Task RefreshAsync(Action changed, IReadOnlyCollection<string>? only = null) => Task.WhenAll(_entries
        .Where(entry => only is null || entry.Last.Any(s => only.Contains(s.Id)))
        .Select(async entry =>
    {
        // Nguồn chậm có thể vẫn đang đọc từ lần trước, khi đó chờ luôn kết quả ấy.
        await (entry.Running ??= Task.Run(() => Read(entry)));
        entry.Running = null;
        changed();
    }));

    /// <summary>Đọc lại tất cả và chờ xong.</summary>
    public IReadOnlyList<Setting> Read()
    {
        Parallel.ForEach(_entries, Read);
        return Now;
    }

    /// <summary>Đọc lại riêng một cài đặt. Null nếu nó vừa biến mất, ví dụ thiết bị bị rút.</summary>
    public static Setting? Reread(Setting setting) => setting.Source is { } source ? Tag(source).FirstOrDefault(s => s.Id == setting.Id) : setting;

    /// <summary>Đổi một cài đặt rồi đọc lại cho tới khi khớp. Trả về false nếu hết giờ mà Windows chưa đổi.</summary>
    public static bool Change(Setting setting, string value)
    {
        setting.Apply(value);
        // Thanh kéo đổi liên tục và thiết bị có thể tự làm tròn, nên không chờ.
        if (setting.Kind is SettingKind.Action or SettingKind.Range) return true;
        return Wait.Until(() => Reread(setting)?.Value == value, setting.Timeout);
    }

    void Read(Entry entry)
    {
        // Giữ kết quả cũ khi lỗi: Windows hay từ chối đọc trong lúc màn hình đang đổi chế độ.
        try { entry.Last = Tag(entry.Source); }
        catch (Exception e) { onError?.Invoke(e); }
    }

    static List<Setting> Tag(SettingSource source) => [.. source().Select(s => s with { Source = source })];
}
