using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DTool;

/// <summary>Một màn hình đang bật, cùng trạng thái HDR lúc đọc. Có <c>HdrError</c> khi Windows không cho đọc trạng thái.</summary>
public sealed record DisplayTarget(string Name, string DevicePath, bool HdrSupported, bool HdrOn, string? HdrError)
{
    public string HdrText => HdrError ?? (HdrSupported ? HdrOn ? "HDR đang bật" : "HDR đang tắt" : "không hỗ trợ HDR");

    internal Displays.Luid Adapter { get; init; }
    internal uint TargetId { get; init; }
}

/// <summary>Đọc và đổi HDR qua API DisplayConfig của Windows.</summary>
[SupportedOSPlatform("windows")]
public static class Displays
{
    // Từ 24H2, Windows tách HDR khỏi "advanced color", nên cần cặp lệnh mới.
    static readonly bool HasHdrStateApi = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 26100);

    public static string ApiName => HasHdrStateApi ? "SET_HDR_STATE (24H2 trở lên)" : "SET_ADVANCED_COLOR_STATE (trước 24H2)";

    public static List<DisplayTarget> List()
    {
        var result = new List<DisplayTarget>();
        foreach (var path in QueryActivePaths())
        {
            var name = new TargetDeviceName
            {
                Header = Header<TargetDeviceName>(GetTargetName, path.Target.AdapterId, path.Target.Id),
            };
            Check(DisplayConfigGetDeviceInfo(ref name), "đọc tên màn hình");

            // Hai màn hình nhân đôi (duplicate) có thể dẫn tới cùng một đích.
            if (result.Any(d => d.TargetId == path.Target.Id && d.Adapter.Equals(path.Target.AdapterId))) continue;

            // Một màn hình lỗi (ví dụ màn hình ảo) không được làm hỏng các màn hình còn lại.
            bool supported = false, on = false;
            string? hdrError = null;
            try { (supported, on) = ReadHdr(path.Target.AdapterId, path.Target.Id); }
            catch (Win32Exception e) { hdrError = e.Message; }

            result.Add(new DisplayTarget(
                string.IsNullOrWhiteSpace(name.FriendlyName) ? "Màn hình tích hợp" : name.FriendlyName,
                name.DevicePath, supported, on, hdrError)
            {
                Adapter = path.Target.AdapterId,
                TargetId = path.Target.Id,
            });
        }
        return result;
    }

    public static bool IsHdrOn(DisplayTarget display) => ReadHdr(display.Adapter, display.TargetId).On;

    /// <summary>Đổi HDR rồi đọc lại cho tới khi khớp. Trả về false nếu hết giờ mà chưa khớp.</summary>
    public static bool SetHdr(DisplayTarget display, bool on, TimeSpan timeout)
    {
        var request = new SetState
        {
            Header = Header<SetState>(HasHdrStateApi ? SetHdrState : SetAdvancedColorState, display.Adapter, display.TargetId),
            Value = on ? 1u : 0u,
        };
        Check(DisplayConfigSetDeviceInfo(ref request), "đổi HDR");
        return Wait.Until(() => IsHdrOn(display) == on, timeout);
    }

    static (bool Supported, bool On) ReadHdr(Luid adapter, uint id)
    {
        if (HasHdrStateApi)
        {
            var info = new AdvancedColorInfo2 { Header = Header<AdvancedColorInfo2>(GetAdvancedColorInfo2, adapter, id) };
            Check(DisplayConfigGetDeviceInfo(ref info), "đọc trạng thái HDR");
            return ((info.Value & 0x10) != 0, info.ActiveColorMode == ColorModeHdr);
        }

        var old = new AdvancedColorInfo { Header = Header<AdvancedColorInfo>(GetAdvancedColorInfo, adapter, id) };
        Check(DisplayConfigGetDeviceInfo(ref old), "đọc trạng thái HDR");
        bool supported = (old.Value & 0x1) != 0, enabled = (old.Value & 0x2) != 0, wideColorOnly = (old.Value & 0x4) != 0;
        return (supported && !wideColorOnly, enabled && !wideColorOnly);
    }

    static PathInfo[] QueryActivePaths()
    {
        while (true)
        {
            Check(GetDisplayConfigBufferSizes(OnlyActivePaths, out var pathCount, out var modeCount), "đếm màn hình");
            var paths = new PathInfo[pathCount];
            var modes = new ModeInfo[modeCount];
            var error = QueryDisplayConfig(OnlyActivePaths, ref pathCount, paths, ref modeCount, modes, 0);
            if (error == InsufficientBuffer) continue; // Màn hình vừa được cắm hoặc rút.
            Check(error, "liệt kê màn hình");
            return paths[..(int)pathCount];
        }
    }

    static void Check(int error, string action)
    {
        if (error != 0) throw new Win32Exception(error, $"Không {action} được (mã {error}): {new Win32Exception(error).Message}");
    }

    static InfoHeader Header<T>(int type, Luid adapter, uint id) where T : struct =>
        new() { Type = type, Size = (uint)Marshal.SizeOf<T>(), AdapterId = adapter, Id = id };

    const uint OnlyActivePaths = 2;
    const int InsufficientBuffer = 122;
    const int GetTargetName = 2, GetAdvancedColorInfo = 9, SetAdvancedColorState = 10, GetAdvancedColorInfo2 = 15, SetHdrState = 16;
    const int ColorModeHdr = 2;

    [StructLayout(LayoutKind.Sequential)]
    internal record struct Luid(uint Low, int High);

    [StructLayout(LayoutKind.Sequential)]
    internal struct InfoHeader { public int Type; public uint Size; public Luid AdapterId; public uint Id; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathSource { public Luid AdapterId; public uint Id, ModeInfoIdx, StatusFlags; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathTarget
    {
        public Luid AdapterId;
        public uint Id, ModeInfoIdx, OutputTechnology, Rotation, Scaling, RefreshNumerator, RefreshDenominator, ScanLineOrdering;
        public int TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathInfo { public PathSource Source; public PathTarget Target; public uint Flags; }

    // DTool không đọc nội dung chế độ hiển thị, chỉ cần đúng kích thước.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    internal struct ModeInfo { public ulong First; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct TargetDeviceName
    {
        public InfoHeader Header;
        public uint Flags, OutputTechnology;
        public ushort EdidManufactureId, EdidProductCodeId;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AdvancedColorInfo { public InfoHeader Header; public uint Value, ColorEncoding, BitsPerColorChannel; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AdvancedColorInfo2 { public InfoHeader Header; public uint Value, ColorEncoding, BitsPerColorChannel, ActiveColorMode; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SetState { public InfoHeader Header; public uint Value; }

    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, nint topology);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName packet);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo packet);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo2 packet);

    [DllImport("user32.dll")]
    static extern int DisplayConfigSetDeviceInfo(ref SetState packet);
}
