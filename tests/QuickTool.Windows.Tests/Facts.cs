namespace QuickTool.Tests;

/// <summary>Test chỉ đọc, nhưng cần Windows.</summary>
sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows()) Skip = "Chỉ chạy trên Windows";
    }
}

/// <summary>Test đổi cài đặt của máy rồi trả lại. Chỉ chạy khi được cho phép, để không làm phiền máy của người viết code.</summary>
sealed class ChangesSystemFactAttribute : FactAttribute
{
    public ChangesSystemFactAttribute()
    {
        if (!OperatingSystem.IsWindows()) Skip = "Chỉ chạy trên Windows";
        else if (Environment.GetEnvironmentVariable("QUICKTOOL_CHANGE_SYSTEM") != "1") Skip = "Đặt biến môi trường QUICKTOOL_CHANGE_SYSTEM=1 để cho phép đổi cài đặt của máy";
    }
}
