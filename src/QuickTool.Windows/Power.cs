using System.Globalization;
using System.Runtime.InteropServices;

namespace QuickTool;

/// <summary>Chế độ nguồn, thời gian tự tắt màn hình và tự ngủ.</summary>
static class Power
{
    static readonly Guid Video = new("7516b95f-f776-4464-8c53-06167f40cc99"), ScreenTimeout = new("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");
    static readonly Guid Sleep = new("238c9fa8-0aad-41ed-83f4-97be242c8f20"), SleepTimeout = new("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");

    public static IEnumerable<Setting> Read()
    {
        yield return new Setting("power.plan", "Chế độ nguồn", SettingKind.Choice, SettingGroup.Power, "\uE945",
            value => Native.Check(PowerSetActiveScheme(0, Guid.Parse(value)), "đổi chế độ nguồn"))
        {
            Value = ActivePlan().ToString(),
            Options = [.. Plans()],
            Page = "ms-settings:powersleep",
        };
        yield return Timeout("power.screen", "Tắt màn hình sau", "\uE7F4", Video, ScreenTimeout);
        yield return Timeout("power.sleep", "Máy ngủ sau", "\uE708", Sleep, SleepTimeout);
    }

    static Setting Timeout(string id, string name, string glyph, Guid group, Guid timeout)
    {
        var seconds = ReadTimeout(group, timeout);
        uint[] choices = [5 * 60, 15 * 60, 30 * 60, 60 * 60, 0];
        // Người dùng có thể đang đặt một mức khác, ví dụ 10 phút.
        var options = choices.Append(seconds).Distinct().OrderBy(s => s == 0 ? uint.MaxValue : s);
        return new Setting(id, name, SettingKind.Choice, SettingGroup.Power, glyph, value => WriteTimeout(group, timeout, uint.Parse(value, CultureInfo.InvariantCulture)))
        {
            Value = seconds.ToString(CultureInfo.InvariantCulture),
            Options = [.. options.Select(s => new Option(s.ToString(CultureInfo.InvariantCulture), Describe(s)))],
            Extra = true,
            Page = "ms-settings:powersleep",
        };
    }

    static string Describe(uint seconds) => seconds switch
    {
        0 => "Không bao giờ",
        < 60 => $"{seconds} giây",
        < 3600 => $"{seconds / 60} phút",
        _ => $"{seconds / 3600.0:0.#} giờ",
    };

    static uint ReadTimeout(Guid group, Guid timeout)
    {
        var plan = ActivePlan();
        Native.Check(OnBattery ? PowerReadDCValueIndex(0, plan, group, timeout, out var seconds) : PowerReadACValueIndex(0, plan, group, timeout, out seconds),
            "đọc thời gian chờ");
        return seconds;
    }

    static void WriteTimeout(Guid group, Guid timeout, uint seconds)
    {
        var plan = ActivePlan();
        Native.Check(OnBattery ? PowerWriteDCValueIndex(0, plan, group, timeout, seconds) : PowerWriteACValueIndex(0, plan, group, timeout, seconds),
            "đổi thời gian chờ");
        // Windows chỉ dùng số mới sau khi chọn lại chế độ nguồn.
        Native.Check(PowerSetActiveScheme(0, plan), "áp dụng thời gian chờ");
    }

    static Guid ActivePlan()
    {
        Native.Check(PowerGetActiveScheme(0, out var pointer), "đọc chế độ nguồn");
        try { return Marshal.PtrToStructure<Guid>(pointer); }
        finally { LocalFree(pointer); }
    }

    static IEnumerable<Option> Plans()
    {
        const uint accessScheme = 16;
        for (uint i = 0; ; i++)
        {
            var size = (uint)Marshal.SizeOf<Guid>();
            if (PowerEnumerate(0, 0, 0, accessScheme, i, out var plan, ref size) != 0) yield break;
            var name = new char[256];
            var bytes = (uint)name.Length * sizeof(char);
            var text = PowerReadFriendlyName(0, plan, 0, 0, name, ref bytes) == 0 ? new string(name).TrimEnd('\0') : "";
            yield return new Option(plan.ToString(), text.Length > 0 ? text : "(không tên)");
        }
    }

    static bool OnBattery => GetSystemPowerStatus(out var status) && status.AcLine == 0;

    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus { public byte AcLine, BatteryFlag, BatteryPercent, SystemFlag; public uint LifeTime, FullLifeTime; }

    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out PowerStatus status);

    [DllImport("kernel32.dll")]
    static extern nint LocalFree(nint memory);

    [DllImport("powrprof.dll")]
    static extern int PowerGetActiveScheme(nint root, out nint plan);

    [DllImport("powrprof.dll")]
    static extern int PowerSetActiveScheme(nint root, in Guid plan);

    [DllImport("powrprof.dll")]
    static extern int PowerEnumerate(nint root, nint plan, nint group, uint access, uint index, out Guid result, ref uint size);

    [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
    static extern int PowerReadFriendlyName(nint root, in Guid plan, nint group, nint setting, [Out] char[] name, ref uint size);

    [DllImport("powrprof.dll")]
    static extern int PowerReadACValueIndex(nint root, in Guid plan, in Guid group, in Guid setting, out uint value);

    [DllImport("powrprof.dll")]
    static extern int PowerReadDCValueIndex(nint root, in Guid plan, in Guid group, in Guid setting, out uint value);

    [DllImport("powrprof.dll")]
    static extern int PowerWriteACValueIndex(nint root, in Guid plan, in Guid group, in Guid setting, uint value);

    [DllImport("powrprof.dll")]
    static extern int PowerWriteDCValueIndex(nint root, in Guid plan, in Guid group, in Guid setting, uint value);
}
