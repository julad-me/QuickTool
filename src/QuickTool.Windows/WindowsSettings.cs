namespace QuickTool;

/// <summary>Mọi cài đặt Windows mà QuickTool biết đổi. Thứ tự ở đây là thứ tự trong bảng nút.</summary>
public static class WindowsSettings
{
    public static IReadOnlyList<SettingSource> Sources { get; } =
    [
        Hdr.Read,
        Audio.Read,
        Radios.Read,
        KeepAwake.Read,
        Look.Read,
        FilesAndDesktop.Read,
        MouseAndKeys.Read,
        ScreenOff.Read,
        Brightness.Read,
        ScreenMode.Read,
        Power.Read,
        Proxy.Read,
    ];
}
