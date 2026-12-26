namespace QuickTool;

/// <summary>Mã nhận ra một màn hình, không đổi khi cắm sang cổng khác hoặc cài lại driver.</summary>
public static class DisplayKey
{
    /// <summary>Lấy mã model từ đường dẫn thiết bị, ví dụ <c>\\?\DISPLAY#ABC1234#5&amp;1a2b&amp;0&amp;UID4352#{...}</c> thành <c>ABC1234</c>.</summary>
    public static string FromDevicePath(string? devicePath) =>
        devicePath?.Split('#') is [_, { Length: > 0 } model, ..] ? model : "display";

    /// <summary>Thêm số thứ tự cho những màn hình cùng model.</summary>
    public static List<string> Unique(IEnumerable<string> keys)
    {
        var seen = new Dictionary<string, int>();
        return [.. keys.Select(key => (seen[key] = seen.GetValueOrDefault(key) + 1) is > 1 and var n ? $"{key}-{n}" : key)];
    }
}
