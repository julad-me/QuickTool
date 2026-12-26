using System.Globalization;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>
/// Đầu ra âm thanh, mic và âm lượng qua Core Audio.
/// Riêng việc đổi thiết bị mặc định phải dùng IPolicyConfig. Microsoft không có tài liệu cho nó, nên một bản Windows sau này có thể làm hỏng phần này.
/// </summary>
static class Audio
{
    const int Output = 0, Input = 1, RoleCount = 3;

    public static IEnumerable<Setting> Read() => [.. ReadDirection(Output), .. ReadDirection(Input)];

    static IEnumerable<Setting> ReadDirection(int direction)
    {
        var devices = List(direction);
        if (Default(direction) is not { } current) yield break;
        current.GetId(out var currentId);

        var output = direction == Output;
        var labels = DeviceNames.Shorten([.. devices.Select(d => d.Name)]);
        yield return new Setting(output ? SettingIds.AudioOutput : "audio.input", output ? "Đầu ra âm thanh" : "Mic đang dùng",
            SettingKind.Choice, SettingGroup.Sound, output ? "\uE7F5" : "\uE720", SetDefault)
        {
            Value = currentId,
            Options = [.. devices.Select((d, i) => new Option(d.Id, labels[i]) { FullName = d.Name, Glyph = d.Glyph })],
            InMenu = output,
            ApplyOrder = 0, // Âm lượng là của từng thiết bị, nên phải chọn thiết bị trước.
            Page = "ms-settings:sound",
        };

        var volume = VolumeOf(current);
        Native.Check(volume.GetMasterVolumeLevelScalar(out var level));
        Native.Check(volume.GetMute(out var muted));
        var switchId = output ? "audio.on" : "mic.on";
        yield return new Setting(output ? "audio.volume" : "mic.volume", output ? "Âm lượng" : "Âm lượng mic",
            SettingKind.Range, SettingGroup.Sound, output ? "\uE767" : "\uE720", value => SetVolume(direction, int.Parse(value, CultureInfo.InvariantCulture)))
        {
            Value = ((int)Math.Round(level * 100)).ToString(CultureInfo.InvariantCulture),
            Unit = "%",
            SwitchId = switchId,
            Extra = !output,
            Page = "ms-settings:sound",
        };
        yield return new Setting(switchId, output ? "Tiếng" : "Mic", SettingKind.Toggle, SettingGroup.Sound, output ? "\uE767" : "\uE720",
            value => Native.Check(CurrentVolume(direction).SetMute(value == Setting.Off, Guid.Empty)))
        {
            Value = muted ? Setting.Off : Setting.On,
            OffGlyph = output ? "\uE74F" : "\uEC54",
            Extra = output, // Đã có nút này ngay cạnh thanh âm lượng.
            Page = "ms-settings:sound",
        };
    }

    static List<(string Id, string Name, string Glyph)> List(int direction)
    {
        const int active = 1;
        Native.Check(NewEnumerator().EnumAudioEndpoints(direction, active, out var devices));
        Native.Check(devices.GetCount(out var count));
        var result = new List<(string Id, string Name, string Glyph)>();
        for (uint i = 0; i < count; i++)
        {
            Native.Check(devices.Item(i, out var device));
            Native.Check(device.GetId(out var id));
            Native.Check(device.OpenPropertyStore(0, out var store));
            var name = ReadProperty(store, "a45c254e-df1c-4efd-8020-67d146a850e0", 14) as string ?? "(không tên)";
            var form = ReadProperty(store, "1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0) as uint?;
            result.Add((id, name, GlyphOf(direction, form)));
        }
        // Windows không giữ thứ tự cố định, nên xếp theo tên để vị trí nút không nhảy.
        return [.. result.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Id, StringComparer.Ordinal)];
    }

    static string GlyphOf(int direction, uint? formFactor) => formFactor switch
    {
        3 or 5 or 6 => "\uE7F6", // Tai nghe, tai nghe có mic, ống nghe.
        8 or 9 => "\uE7F4", // Qua cáp màn hình hoặc TV.
        _ => direction == Output ? "\uE7F5" : "\uE720",
    };

    static void SetDefault(string id)
    {
        IPolicyConfig policy;
        try { policy = (IPolicyConfig)new PolicyConfigClient(); }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            throw new NotSupportedException("Bản Windows này không còn cách đổi thiết bị âm thanh mà QuickTool dùng (IPolicyConfig)", e);
        }
        // Ba vai trò: hệ thống, nhạc và phim, gọi thoại.
        for (var role = 0; role < RoleCount; role++) Native.Check(policy.SetDefaultEndpoint(id, role));
    }

    static void SetVolume(int direction, int percent)
    {
        var volume = CurrentVolume(direction);
        Native.Check(volume.SetMasterVolumeLevelScalar(percent / 100f, Guid.Empty));
        // Kéo âm lượng nghĩa là muốn nghe, giống thanh âm lượng của Windows.
        if (percent > 0) Native.Check(volume.SetMute(false, Guid.Empty));
    }

    static IAudioEndpointVolume CurrentVolume(int direction) =>
        VolumeOf(Default(direction) ?? throw new InvalidOperationException("Máy không có thiết bị âm thanh nào"));

    static IAudioEndpointVolume VolumeOf(IMMDevice device)
    {
        const uint anyContext = 23;
        Native.Check(device.Activate(typeof(IAudioEndpointVolume).GUID, anyContext, 0, out var volume));
        return (IAudioEndpointVolume)volume;
    }

    /// <summary>Thiết bị đang dùng cho nhạc và phim, hoặc null khi máy không có thiết bị nào.</summary>
    static IMMDevice? Default(int direction)
    {
        const int multimedia = 1;
        var result = NewEnumerator().GetDefaultAudioEndpoint(direction, multimedia, out var device);
        if (result == HResult.NotFound) return null;
        Native.Check(result);
        return device;
    }

    static IMMDeviceEnumerator NewEnumerator() => (IMMDeviceEnumerator)new MMDeviceEnumerator();

    static object? ReadProperty(IPropertyStore store, string format, uint id)
    {
        const ushort number = 19, text = 31; // VT_UI4, VT_LPWSTR
        var key = new PropertyKey { FormatId = new Guid(format), Id = id };
        if (store.GetValue(ref key, out var value) != HResult.Ok) return null;
        try
        {
            return value.Type switch
            {
                number => (uint)value.Pointer,
                text => Marshal.PtrToStringUni(value.Pointer),
                _ => null,
            };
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
        [PreserveSig] HResult EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] HResult GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] HResult GetCount(out uint count);
        [PreserveSig] HResult Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] HResult Activate(in Guid type, uint context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] HResult OpenPropertyStore(uint access, out IPropertyStore store);
        [PreserveSig] HResult GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] HResult GetCount(out uint count);
        [PreserveSig] HResult GetAt(uint index, out PropertyKey key);
        [PreserveSig] HResult GetValue(ref PropertyKey key, out PropVariant value);
    }

    // Những hàm không dùng vẫn được khai báo để giữ đúng vị trí trong bảng hàm.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify();
        void UnregisterControlChangeNotify();
        void GetChannelCount();
        void SetMasterVolumeLevel();
        [PreserveSig] HResult SetMasterVolumeLevelScalar(float level, in Guid context);
        void GetMasterVolumeLevel();
        [PreserveSig] HResult GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel();
        void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();
        void GetChannelVolumeLevelScalar();
        // Trong giao diện COM, bool mặc định chỉ dài 2 byte, còn BOOL của Windows dài 4 byte.
        [PreserveSig] HResult SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, in Guid context);
        [PreserveSig] HResult GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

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
        [PreserveSig] HResult SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
    }
}
