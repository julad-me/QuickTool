using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Một màn hình đang bật.</summary>
/// <param name="Key">Xem <see cref="DisplayKey"/>.</param>
/// <param name="Suffix">Tên để ghi sau tên cài đặt, hoặc rỗng khi máy chỉ có một màn hình.</param>
/// <param name="Source">Tên Windows đặt cho vùng desktop trên màn hình này, dạng <c>\\.\DISPLAY1</c>.</param>
sealed record Display(string Key, string Suffix, string Source, Luid Adapter, uint TargetId);

[StructLayout(LayoutKind.Sequential)]
record struct Luid(uint Low, int High);

/// <summary>Liệt kê các màn hình đang bật qua API DisplayConfig.</summary>
static class Displays
{
    public static List<Display> List()
    {
        // Hai màn hình nhân đôi (duplicate) có thể dẫn tới cùng một đích.
        var found = QueryActivePaths().DistinctBy(p => (p.Target.AdapterId, p.Target.Id)).Select(path =>
        {
            var target = new TargetDeviceName { Header = Header<TargetDeviceName>(GetTargetName, path.Target.AdapterId, path.Target.Id) };
            Native.Check(DisplayConfigGetDeviceInfo(ref target), "đọc tên màn hình");
            var source = new SourceDeviceName { Header = Header<SourceDeviceName>(GetSourceName, path.Source.AdapterId, path.Source.Id) };
            Native.Check(DisplayConfigGetDeviceInfo(ref source), "đọc tên màn hình");
            return (Path: path.Target, Target: target, Source: source.GdiName);
        }).ToList();

        var keys = DisplayKey.Unique(found.Select(f => DisplayKey.FromDevicePath(f.Target.DevicePath)));
        var names = DisplayKey.Unique(found.Select(f => string.IsNullOrWhiteSpace(f.Target.FriendlyName) ? "màn hình tích hợp" : f.Target.FriendlyName));
        return [.. found.Select((f, i) => new Display(keys[i], found.Count == 1 ? "" : " " + names[i], f.Source, f.Path.AdapterId, f.Path.Id))];
    }

    static PathInfo[] QueryActivePaths()
    {
        const uint onlyActivePaths = 2;
        const int insufficientBuffer = 122;
        while (true)
        {
            Native.Check(GetDisplayConfigBufferSizes(onlyActivePaths, out var pathCount, out var modeCount), "đếm màn hình");
            var paths = new PathInfo[pathCount];
            var modes = new ModeInfo[modeCount];
            var error = QueryDisplayConfig(onlyActivePaths, ref pathCount, paths, ref modeCount, modes, 0);
            if (error == insufficientBuffer) continue; // Màn hình vừa được cắm hoặc rút.
            Native.Check(error, "liệt kê màn hình");
            return paths[..(int)pathCount];
        }
    }

    public static InfoHeader Header<T>(int type, Luid adapter, uint id) where T : struct =>
        new() { Type = type, Size = (uint)Marshal.SizeOf<T>(), AdapterId = adapter, Id = id };

    const int GetSourceName = 1, GetTargetName = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct InfoHeader { public int Type; public uint Size; public Luid AdapterId; public uint Id; }

    [StructLayout(LayoutKind.Sequential)]
    struct PathSource { public Luid AdapterId; public uint Id, ModeInfoIdx, StatusFlags; }

    [StructLayout(LayoutKind.Sequential)]
    struct PathTarget
    {
        public Luid AdapterId;
        public uint Id, ModeInfoIdx, OutputTechnology, Rotation, Scaling, RefreshNumerator, RefreshDenominator, ScanLineOrdering;
        public int TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PathInfo { public PathSource Source; public PathTarget Target; public uint Flags; }

    // QuickTool không đọc nội dung chế độ hiển thị, chỉ cần đúng kích thước.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    struct ModeInfo { public ulong First; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SourceDeviceName
    {
        public InfoHeader Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string GdiName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct TargetDeviceName
    {
        public InfoHeader Header;
        public uint Flags, OutputTechnology;
        public ushort EdidManufactureId, EdidProductCodeId;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }

    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, nint topology);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName packet);

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName packet);
}
