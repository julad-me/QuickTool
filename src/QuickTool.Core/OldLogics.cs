namespace QuickTool;

/// <summary>Chuyển <c>logics.json</c> của bản 0.2 sang logic kiểu mới.</summary>
static class OldLogics
{
    internal sealed record File(IReadOnlyList<Item>? Logics);

    internal sealed record Item(string Name, Hdr? Hdr = null, Audio? Audio = null);

    internal sealed record Hdr(string Action, string DevicePath, string DisplayName);

    internal sealed record Audio(string DeviceId, string DeviceName);

    public static List<Logic> Convert(File? file) => [.. (file?.Logics ?? []).Where(i => !IsBuiltInNow(i)).Select(Convert).Where(l => l.Steps.Count > 0)];

    static Logic Convert(Item item)
    {
        var steps = new List<Step>();
        if (item.Audio is { } audio) steps.Add(new Step(SettingIds.AudioOutput, audio.DeviceId, "Đầu ra âm thanh", audio.DeviceName));
        if (item.Hdr is { } hdr)
        {
            // Bước "đảo trạng thái" cũ thành "bật", vì logic mới bấm lần nữa là tự trả lại.
            var on = hdr.Action != "off";
            steps.Add(new Step(SettingIds.Hdr + DisplayKey.FromDevicePath(hdr.DevicePath), on ? Setting.On : Setting.Off, "HDR", on ? "Bật" : "Tắt"));
        }
        return new Logic(Logic.NewId(), item.Name, steps);
    }

    /// <summary>Bản 0.2 tự tạo mỗi thiết bị một logic. Bản mới đã có sẵn nút cho chúng, nên bỏ nếu người dùng chưa sửa gì.</summary>
    static bool IsBuiltInNow(Item item) => item switch
    {
        { Hdr: { Action: "toggle" } hdr, Audio: null } => item.Name == "Bật/tắt HDR" || item.Name == $"Bật/tắt HDR {hdr.DisplayName}",
        { Hdr: null, Audio: { } audio } => item.Name == audio.DeviceName || audio.DeviceName.EndsWith($"({item.Name})", StringComparison.Ordinal),
        _ => false,
    };
}
