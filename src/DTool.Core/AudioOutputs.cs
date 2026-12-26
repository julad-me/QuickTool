using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DTool;

/// <summary>Một đầu ra âm thanh đang cắm và đang bật.</summary>
public sealed record AudioOutput(string Id, string Name, bool IsDefault)
{
    /// <summary>Tên trong ngoặc của Windows, ví dụ "Headphones (HyperX)" thành "HyperX". Giữ nguyên nếu không có ngoặc.</summary>
    public string ShortName
    {
        get
        {
            var open = Name.IndexOf('(');
            return open > 0 && Name.EndsWith(')') && Name.Length - open > 2 ? Name[(open + 1)..^1] : Name;
        }
    }
}

/// <summary>Thiết bị mặc định cho từng vai trò của Windows: hệ thống, nhạc/phim, gọi thoại.</summary>
public sealed record AudioDefaults(string? Console, string? Multimedia, string? Communications)
{
    public string? this[int role] => role switch { 0 => Console, 1 => Multimedia, _ => Communications };
}

/// <summary>
/// Đọc đầu ra âm thanh qua Core Audio, và đổi mặc định qua IPolicyConfig.
/// Microsoft không có tài liệu cho IPolicyConfig, nên một bản Windows sau này có thể làm hỏng phần đổi.
/// </summary>
[SupportedOSPlatform("windows")]
public static class AudioOutputs
{
    const int Render = 0, Active = 1, RoleCount = 3;
    const int NotFound = unchecked((int)0x80070490);

    public static List<AudioOutput> List()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        var current = ReadDefaults(enumerator).Multimedia;
        Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(Render, Active, out var devices));
        Marshal.ThrowExceptionForHR(devices.GetCount(out var count));

        var result = new List<AudioOutput>();
        for (uint i = 0; i < count; i++)
        {
            Marshal.ThrowExceptionForHR(devices.Item(i, out var device));
            Marshal.ThrowExceptionForHR(device.GetId(out var id));
            result.Add(new AudioOutput(id, ReadName(device), id == current));
        }
        // Windows không giữ thứ tự cố định, nên xếp theo tên để số thứ tự ổn định.
        return [.. result.OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id, StringComparer.Ordinal)];
    }

    public static AudioDefaults Defaults() => ReadDefaults((IMMDeviceEnumerator)new MMDeviceEnumerator());

    /// <summary>Đặt thiết bị làm mặc định cho cả ba vai trò rồi đọc lại. Trả về false nếu Windows không nhận.</summary>
    public static bool SetDefault(string id, TimeSpan timeout) => Restore(new AudioDefaults(id, id, id), timeout);

    /// <summary>Đặt lại đúng thiết bị mặc định của từng vai trò.</summary>
    public static bool Restore(AudioDefaults defaults, TimeSpan timeout)
    {
        IPolicyConfig policy;
        try { policy = (IPolicyConfig)new PolicyConfigClient(); }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            throw new NotSupportedException("Bản Windows này không còn cách đổi đầu ra âm thanh mà DTool dùng (IPolicyConfig).", e);
        }
        for (var role = 0; role < RoleCount; role++)
        {
            if (defaults[role] is { } id)
                Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, role));
        }

        return Wait.Until(() => Defaults() == defaults, timeout);
    }

    static AudioDefaults ReadDefaults(IMMDeviceEnumerator enumerator)
    {
        string? Read(int role)
        {
            var hr = enumerator.GetDefaultAudioEndpoint(Render, role, out var device);
            if (hr == NotFound) return null; // Máy không có đầu ra nào.
            Marshal.ThrowExceptionForHR(hr);
            Marshal.ThrowExceptionForHR(device.GetId(out var id));
            return id;
        }
        return new AudioDefaults(Read(0), Read(1), Read(2));
    }

    static string ReadName(IMMDevice device)
    {
        Marshal.ThrowExceptionForHR(device.OpenPropertyStore(0, out var store));
        var key = new PropertyKey { FormatId = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 }; // PKEY_Device_FriendlyName
        Marshal.ThrowExceptionForHR(store.GetValue(ref key, out var value));
        try
        {
            const ushort wideString = 31; // VT_LPWSTR
            return value.Type == wideString ? Marshal.PtrToStringUni(value.Pointer) ?? "(không tên)" : "(không tên)";
        }
        finally { PropVariantClear(ref value); }
    }

    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref PropVariant value);

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid FormatId; public uint Id; }

    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Type, Reserved1, Reserved2, Reserved3; public nint Pointer, Extra; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator;

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class PolicyConfigClient;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, uint context, nint parameters, out nint instance);
        [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    // Chỉ dùng SetDefaultEndpoint. Mười hàm đứng trước được khai báo để giữ đúng vị trí trong bảng hàm.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat();
        void GetDeviceFormat();
        void ResetDeviceFormat();
        void SetDeviceFormat();
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue();
        void SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
    }
}
