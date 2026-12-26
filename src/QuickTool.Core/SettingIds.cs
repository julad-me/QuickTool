namespace QuickTool;

/// <summary>Những mã cài đặt được dùng ở nhiều nơi. Mã được lưu trong file cấu hình, nên không đổi sau khi phát hành.</summary>
public static class SettingIds
{
    public const string AudioOutput = "audio.output";

    /// <summary>Phần đầu của mã HDR. Phần sau là <see cref="DisplayKey"/> của màn hình.</summary>
    public const string Hdr = "hdr:";
}
