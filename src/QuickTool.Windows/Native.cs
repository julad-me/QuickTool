using System.ComponentModel;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Các hàm Windows dùng chung cho nhiều cài đặt.</summary>
static class Native
{
    /// <summary>Báo lỗi nếu mã lỗi Win32 khác 0.</summary>
    public static void Check(int error, string action)
    {
        if (error != 0) throw new Win32Exception(error, $"Không {action} được: {new Win32Exception(error).Message}");
    }

    /// <summary>Báo lỗi nếu hàm trả về false. Hàm đó phải được khai báo với SetLastError.</summary>
    public static void Check(bool ok, string action)
    {
        if (!ok) Check(Math.Max(Marshal.GetLastPInvokeError(), 1), action);
    }

    public static void Check(HResult result) => Marshal.ThrowExceptionForHR((int)result);

    /// <summary>Báo cho các cửa sổ đang mở biết một nhóm cài đặt vừa thay đổi, để chúng tự vẽ lại.</summary>
    public static void BroadcastSettingChange(string area)
    {
        const nint everyone = 0xFFFF;
        const uint settingChange = 0x1A, abortIfHung = 2;
        SendMessageTimeout(everyone, settingChange, 0, area, abortIfHung, 200, out _);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint SendMessageTimeout(nint window, uint message, nint wParam, string lParam, uint flags, uint timeout, out nint result);
}

/// <summary>Mã kết quả của hàm COM. Dùng kiểu riêng để không nhầm với mã lỗi Win32.</summary>
enum HResult
{
    Ok = 0,
    NotFound = unchecked((int)0x80070490),
}

/// <summary>Đọc và ghi qua SystemParametersInfo.</summary>
static class SystemParameter
{
    const uint SaveAndBroadcast = 0x1 | 0x2;

    public static T Read<T>(uint action, uint size = 0, T start = default) where T : unmanaged
    {
        var value = start;
        Native.Check(Call(action, size, ref value, 0), "đọc cài đặt");
        return value;
    }

    /// <summary>Ghi một cấu trúc.</summary>
    public static void Write<T>(uint action, uint size, T value) where T : unmanaged => Native.Check(Call(action, size, ref value, SaveAndBroadcast), "đổi cài đặt");

    /// <summary>Ghi một số. Một số cài đặt nhận số ngay tại chỗ con trỏ.</summary>
    public static void WriteInline(uint action, nint value) => Native.Check(SystemParametersInfo(action, 0, value, SaveAndBroadcast), "đổi cài đặt");

    static unsafe bool Call<T>(uint action, uint size, ref T value, uint flags) where T : unmanaged
    {
        fixed (T* pointer = &value) return SystemParametersInfo(action, size, (nint)pointer, flags);
    }

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")]
    static extern bool SystemParametersInfo(uint action, uint size, nint value, uint flags);
}
