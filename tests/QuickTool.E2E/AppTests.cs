using System.Windows.Automation;
using Microsoft.Win32;
using static QuickTool.Tests.RunningApp;

namespace QuickTool.Tests;

/// <summary>Chỉ chạy khi có QuickTool.exe để kiểm tra. Chuột, bàn phím và màn hình bị điều khiển thật, nên không chạy trên máy đang có người dùng.</summary>
sealed class AppFactAttribute : FactAttribute
{
    public AppFactAttribute()
    {
        if (!File.Exists(ExePath)) Skip = "Đặt biến môi trường QUICKTOOL_EXE thành đường dẫn của QuickTool.exe đã đóng gói";
    }
}

/// <summary>Đổi cài đặt thật của máy chạy test, rồi trả lại khi xong.</summary>
class TemporarySetting : IDisposable
{
    readonly Setting? _setting;

    public TemporarySetting(string idPrefix, string value)
    {
        if (ExePath is null) return;
        var setting = new SettingsHub(WindowsSettings.Sources).Read().First(s => s.Id.StartsWith(idPrefix, StringComparison.Ordinal));
        if (setting.Value == value) return;
        _setting = setting;
        Assert.True(SettingsHub.Change(setting, value));
    }

    public void Dispose()
    {
        if (_setting is not null) SettingsHub.Change(_setting, _setting.Value!);
    }
}

/// <summary>Máy của GitHub chỉ có màn hình 1024 × 768, không đủ chỗ cho bảng nút.</summary>
public sealed class BigScreen : IDisposable
{
    readonly TemporarySetting _resolution = new("resolution:", "1920x1080");

    public void Dispose() => _resolution.Dispose();
}

public sealed class AppTests : IClassFixture<BigScreen>
{
    const string Ready = """{"welcomed":true}""";

    [AppFact]
    public void After_first_run_the_taskbar_icons_work_in_one_click()
    {
        using var app = new RunningApp(demo: true);
        var panel = app.Window("QuickTool");
        Screenshot("lan-dau");
        Click(Find(panel, "Áp dụng"));
        WaitUntil("lưu cấu hình", () => app.Config.Contains("\"hdr:DEMO\"") && app.Config.Contains("\"audio.output\""));
        Type("{ESC}");

        Click(TrayIcon("HDR"));
        app.WaitForNotice("Tắt");
        Screenshot("thong-bao");
        Click(TrayIcon("Đầu ra âm thanh"));
        app.WaitForNotice("Speakers");

        Click(TrayIcon("QuickTool"), right: true);
        var headphones = app.MenuItem("Headphones");
        Screenshot("menu-taskbar", keepCursor: true);
        Click(headphones);
        app.WaitForNotice("Headphones");

        Click(TrayIcon("QuickTool"));
        WaitUntil("bảng nút mở lại", () => !app.Window("QuickTool").Current.IsOffscreen);
    }

    [AppFact]
    public void One_click_changes_a_setting()
    {
        using var app = new RunningApp(demo: true, Ready);
        var panel = app.Window("QuickTool");
        var hdr = Find(panel, "HDR");
        Assert.True(IsOn(hdr));
        Click(hdr);
        WaitUntil("HDR tắt", () => !IsOn(hdr));

        var speakers = Find(panel, "Speakers");
        Assert.False(IsOn(speakers));
        Click(speakers);
        WaitUntil("chuyển sang loa", () => IsOn(speakers) && !IsOn(Find(panel, "Headphones")));

        var volume = (RangeValuePattern)Find(panel, "Âm lượng", ControlType.Slider).GetCurrentPattern(RangeValuePattern.Pattern);
        volume.SetValue(70);
        Thread.Sleep(2500); // Đủ lâu để bảng đọc lại từ máy, nếu chưa đổi thật thì số sẽ nhảy về cũ.
        Assert.Equal(70, volume.Current.Value);
    }

    [AppFact]
    public void A_logic_is_created_from_the_current_state_then_applied_and_undone()
    {
        using var app = new RunningApp(demo: true, Ready);
        var panel = app.Window("QuickTool");
        Click(Find(panel, "Tạo logic từ trạng thái hiện tại"));
        var editor = app.Window("Tạo logic");
        // Gõ ngay được tên, không cần bấm vào ô. Bản 0.2.0 từng không gõ được chữ nào.
        WaitUntil("ô tên nhận bàn phím", () => Find(editor, "Tên logic").Current.HasKeyboardFocus);
        Type("Xem phim");
        Screenshot("tao-logic");
        Type("{ENTER}");

        var logic = Find(app.Window("QuickTool"), "Xem phim");
        Assert.True(IsOn(logic));
        var hdr = Find(panel, "HDR");
        Click(hdr);
        WaitUntil("logic hết khớp", () => !IsOn(logic) && !IsOn(hdr));
        Click(logic);
        WaitUntil("logic bật lại HDR", () => IsOn(logic) && IsOn(hdr));
        Screenshot("bang-nut");
        // Logic mới có luôn nút riêng trên taskbar.
        Click(TrayIcon("Xem phim"));
        app.WaitForNotice("Đã trả lại như trước");
    }

    [AppFact]
    public void A_new_screen_mode_goes_back_unless_the_user_keeps_it()
    {
        using var app = new RunningApp(demo: true, Ready);
        Click(Find(app.Window("QuickTool"), "60 Hz"));
        var question = app.Window("Giữ chế độ màn hình");
        Screenshot("giu-che-do");
        Click(Find(question, "Trở lại như cũ"));
        app.Start().WaitForExit(); // Bảng nút tự ẩn khi câu hỏi hiện ra, nên mở lại.
        WaitUntil("165 Hz trở lại", () => IsOn(Find(app.Window("QuickTool"), "165 Hz")));
    }

    [AppFact]
    public void Shortcuts_and_hotkeys_reach_the_running_app()
    {
        using var app = new RunningApp(demo: true, Ready);
        var hdr = Find(app.Window("QuickTool"), "HDR");
        Click(hdr, right: true);
        var setHotkey = app.MenuItem("Đặt phím tắt...");
        Screenshot("menu-nut", keepCursor: true);
        Click(setHotkey);
        app.Window("Đặt phím tắt");
        Screenshot("dat-phim-tat");
        Type("^%h");
        WaitUntil("lưu phím tắt", () => app.Config.Contains("\"hdr:DEMO\": \"Ctrl+Alt+H\""));

        Type("^%h");
        WaitUntil("phím tắt tắt HDR", () => !IsOn(hdr));
        using var second = app.Start("--run hdr:DEMO");
        Assert.True(second.WaitForExit(TimeSpan.FromSeconds(20)));
        Assert.Equal(0, second.ExitCode);
        WaitUntil("lối tắt bật HDR", () => IsOn(hdr));
    }

    [AppFact]
    public void The_settings_window_changes_what_is_shown()
    {
        using var app = new RunningApp(demo: true, """
            {"welcomed":true,"pinned":["hdr:DEMO"],"hotkeys":{"hdr:DEMO":"Ctrl+Alt+H","logic:1":"Ctrl+Alt+P"},
             "logics":[{"id":"logic:1","name":"Xem phim","glyph":"\uE8B2","steps":[{"setting":"hdr:DEMO","value":"1","name":"HDR","label":"Bật"}]}]}
            """);
        Click(Find(app.Window("QuickTool"), "Cài đặt QuickTool"));
        var settings = app.Window("Cài đặt QuickTool");
        Find(settings, "Sửa Xem phim");
        Screenshot("cai-dat");
        var speed = Find(settings, "Hiện Tốc độ chuột trong bảng nút");
        Assert.False(IsOn(speed));
        speed.SetFocus(); // Cuộn xuống tới hàng này.
        Click(speed);
        WaitUntil("công tắc bật", () => IsOn(speed));
        Assert.Contains("\"mouse.speed\": true", app.Config);
    }

    [AppFact]
    public void Dark_theme_is_followed()
    {
        using var dark = new TemporarySetting("look.dark", Setting.On);
        using var app = new RunningApp(demo: true, Ready);
        app.Window("QuickTool");
        Screenshot("bang-nut-toi");
    }

    [AppFact]
    public void Real_settings_change_on_this_machine()
    {
        using var app = new RunningApp(demo: false, Ready);
        var tile = Find(app.Window("QuickTool"), "Hiện file ẩn");
        var before = HiddenFiles();
        Assert.Equal(before is 1, IsOn(tile));
        Click(tile);
        WaitUntil("Explorer đổi", () => HiddenFiles() is int now && now != before && IsOn(tile) == now is 1);
        Click(tile);
        WaitUntil("Explorer trở lại", () => HiddenFiles() == before);
    }

    [AppFact]
    public void Everything_set_up_under_the_old_name_is_kept()
    {
        const string run = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
        const string oldExe = @"C:\cu\DTool.exe";
        var oldFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DTool");
        var shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Xem phim.lnk");
        Directory.CreateDirectory(oldFolder);
        File.WriteAllText(Path.Combine(oldFolder, "config.json"), """
            {"welcomed":true,"logics":[{"id":"logic:1","name":"Xem phim","glyph":"\uE8B2","steps":[{"setting":"files.hidden","value":"1","name":"Hiện file ẩn","label":"Bật"}]}]}
            """);
        Registry.SetValue(run, "DTool", $"\"{oldExe}\" --background");
        var link = Shortcut(shortcut);
        link.TargetPath = oldExe;
        link.Arguments = "--run \"logic:1\"";
        link.IconLocation = Path.Combine(oldFolder, "icons", "logic-1.ico");
        link.Save();
        try
        {
            using var app = new RunningApp(demo: false);
            Find(app.Window("QuickTool"), "Xem phim");
            Assert.False(Directory.Exists(oldFolder));
            Assert.Null(Registry.GetValue(run, "DTool", null));
            Assert.Equal($"\"{ExePath}\" --background", Registry.GetValue(run, "QuickTool", null));
            link = Shortcut(shortcut);
            Assert.Equal((ExePath, "--run \"logic:1\""), ((string)link.TargetPath, (string)link.Arguments));
            Assert.Equal(oldFolder.Replace("DTool", "QuickTool") + @"\icons\logic-1.ico,0", (string)link.IconLocation);
        }
        finally
        {
            File.Delete(shortcut);
            using var key = Registry.CurrentUser.OpenSubKey(run[(run.IndexOf('\\') + 1)..], true)!;
            key.DeleteValue("QuickTool", false);
        }
    }

    static dynamic Shortcut(string path)
    {
        dynamic shell = Activator.CreateInstance(System.Type.GetTypeFromProgID("WScript.Shell")!)!;
        return shell.CreateShortcut(path);
    }

    static int? HiddenFiles() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", null) as int?;
}
