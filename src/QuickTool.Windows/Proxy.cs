using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Bật tắt proxy đã nhập sẵn trong Windows. Không có trên máy chưa từng nhập proxy.</summary>
static class Proxy
{
    const uint Direct = 1, UseProxy = 2;
    const uint FlagsOption = 1, ServerOption = 2;

    public static IEnumerable<Setting> Read()
    {
        if (string.IsNullOrEmpty(ReadServer())) yield break;
        yield return new Setting("net.proxy", "Proxy", SettingKind.Toggle, SettingGroup.Connection, "\uE774", value => Write(value == Setting.On))
        {
            Value = (ReadFlags() & UseProxy) != 0 ? Setting.On : Setting.Off,
            Page = "ms-settings:network-proxy",
        };
    }

    static uint ReadFlags() => (uint)Query(FlagsOption);

    static string? ReadServer()
    {
        var text = Query(ServerOption);
        try { return Marshal.PtrToStringUni(text); }
        finally { GlobalFree(text); }
    }

    static nint Query(uint option)
    {
        var item = new Option { Id = option };
        Call(ref item, false, "đọc proxy");
        return item.Value;
    }

    static void Write(bool on)
    {
        const uint settingsChanged = 39, refresh = 37;
        var item = new Option { Id = FlagsOption, Value = (nint)((ReadFlags() & ~UseProxy) | Direct | (on ? UseProxy : 0)) };
        Call(ref item, true, "đổi proxy");
        InternetSetOption(0, settingsChanged, 0, 0);
        InternetSetOption(0, refresh, 0, 0);
    }

    static unsafe void Call(ref Option item, bool set, string action)
    {
        const uint perConnection = 75;
        fixed (Option* pointer = &item)
        {
            var list = new OptionList { Size = (uint)sizeof(OptionList), Count = 1, Options = (nint)pointer };
            var size = list.Size;
            Native.Check(set ? InternetSetOption(0, perConnection, (nint)(&list), size) : InternetQueryOption(0, perConnection, (nint)(&list), ref size), action);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Option { public uint Id; public nint Value; }

    [StructLayout(LayoutKind.Sequential)]
    struct OptionList { public uint Size; public nint Connection; public uint Count, Error; public nint Options; }

    [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "InternetQueryOptionW")]
    static extern bool InternetQueryOption(nint internet, uint option, nint buffer, ref uint size);

    [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "InternetSetOptionW")]
    static extern bool InternetSetOption(nint internet, uint option, nint buffer, uint size);

    [DllImport("kernel32.dll")]
    static extern nint GlobalFree(nint memory);
}
