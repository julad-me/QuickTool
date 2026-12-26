using System.Globalization;
using Xunit.Abstractions;

namespace QuickTool.Tests;

/// <summary>Chạy với cài đặt thật của máy, nên cài đặt mới được kiểm tra tự động, không phải viết thêm test.</summary>
public class WindowsSettingsTests(ITestOutputHelper output)
{
    /// <summary>Tắt Wi-Fi giữa chừng có thể làm máy chạy test mất mạng.</summary>
    static readonly string[] NeverTouch = ["radio.wifi"];

    [WindowsFact]
    public void Every_source_can_be_read()
    {
        var ids = new List<string>();
        foreach (var setting in WindowsSettings.Sources.SelectMany(source => source()))
        {
            output.WriteLine($"{setting.Id,-24} {setting.Name,-36} {setting.Text,-24} {setting.Problem} [{string.Join(", ", setting.Options.Select(o => o.Label))}]");
            ids.Add(setting.Id);

            Assert.NotEmpty(setting.Name);
            Assert.NotEmpty(setting.Glyph);
            if (setting.Kind == SettingKind.Toggle) Assert.True(setting.Value is Setting.On or Setting.Off);
            if (setting.Kind == SettingKind.Choice) Assert.Contains(setting.Value, setting.Options.Select(o => o.Value));
            if (setting.Kind == SettingKind.Range)
            {
                Assert.True(Setting.TryNumber(setting.Value, out var number));
                Assert.InRange(number, setting.Min, setting.Max);
            }
        }
        Assert.Equal(ids.Distinct(), ids);
    }

    [ChangesSystemFact]
    public void Every_setting_changes_and_changes_back()
    {
        var failures = new List<string>();
        foreach (var setting in new SettingsHub(WindowsSettings.Sources, e => failures.Add(e.ToString())).Read())
        {
            if (Other(setting) is not { } other || setting.Problem is not null || NeverTouch.Contains(setting.Id)) continue;
            try
            {
                Assert.True(SettingsHub.Change(setting, other), $"không đổi sang {setting.TextOf(other)}");
                AssertNow(setting, other);
            }
            catch (Exception e) { failures.Add($"{setting.Id}: {e.Message}"); }
            finally
            {
                try
                {
                    Assert.True(SettingsHub.Change(setting, setting.Value!), $"không trả lại được {setting.Text}");
                    AssertNow(setting, setting.Value!);
                }
                catch (Exception e) { failures.Add($"{setting.Id}: {e.Message}"); }
            }
            output.WriteLine($"{setting.Id}: {setting.Text} -> {setting.TextOf(other)} -> {setting.Text}");
        }
        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    static void AssertNow(Setting setting, string value)
    {
        var now = SettingsHub.Reread(setting);
        Assert.True(setting.Matches(now?.Value, value), $"đọc lại được {now?.Text}, đang chờ {setting.TextOf(value)}");
    }

    /// <summary>Một giá trị khác giá trị hiện tại, hoặc null nếu không có gì để đổi.</summary>
    static string? Other(Setting setting) => setting.Kind switch
    {
        SettingKind.Range when Setting.TryNumber(setting.Value, out var now) =>
            (now > (setting.Min + setting.Max) / 2 ? setting.Min + 3 : setting.Max - 3).ToString(CultureInfo.InvariantCulture),
        SettingKind.Toggle or SettingKind.Choice => setting.Next,
        _ => null,
    };
}
