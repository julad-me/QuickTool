namespace QuickTool;

/// <summary>Rút gọn tên thiết bị âm thanh, dạng "Headphones (Logitech G Pro)" của Windows.</summary>
public static class DeviceNames
{
    /// <summary>Lấy phần đứng trước ngoặc. Nếu trùng nhau thì lấy phần trong ngoặc, và nếu vẫn trùng thì giữ cả tên.</summary>
    public static List<string> Shorten(IReadOnlyList<string> names)
    {
        var parts = names.Select(Split).ToList();
        return [.. parts.Select((p, i) =>
            parts.Count(o => o.Kind == p.Kind) == 1 ? p.Kind
            : parts.Count(o => o.Device == p.Device) == 1 ? p.Device
            : names[i])];
    }

    static (string Kind, string Device) Split(string name)
    {
        var open = name.IndexOf(" (", StringComparison.Ordinal);
        return open > 0 && name.EndsWith(')') && name.Length - open > 3 ? (name[..open], name[(open + 2)..^1]) : (name, name);
    }
}
