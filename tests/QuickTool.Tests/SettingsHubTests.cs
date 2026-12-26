namespace QuickTool.Tests;

public class SettingsHubTests
{
    static Setting Make(string id, string value = "0") => new(id, id, SettingKind.Toggle, SettingGroup.Look, "", _ => { }) { Value = value };

    [Fact]
    public void One_broken_source_does_not_hide_the_others()
    {
        var errors = new List<string>();
        var hub = new SettingsHub([() => [Make("a")], () => throw new InvalidOperationException("hỏng"), () => [Make("b")]], e => errors.Add(e.Message));
        Assert.Equal(["a", "b"], hub.Read().Select(s => s.Id));
        Assert.Equal(["hỏng"], errors);
    }

    [Fact]
    public void Last_good_values_stay_when_a_source_fails_later()
    {
        var broken = false;
        var hub = new SettingsHub([() => broken ? throw new InvalidOperationException() : [Make("a")]]);
        hub.Read();
        broken = true;
        Assert.Equal("a", Assert.Single(hub.Read()).Id);
    }

    [Fact]
    public async Task Refresh_reports_each_source_and_does_not_wait_for_a_slow_one()
    {
        using var slow = new ManualResetEventSlim();
        using var first = new ManualResetEventSlim();
        var hub = new SettingsHub([() => { slow.Wait(); return [Make("chậm")]; }, () => [Make("nhanh")]]);
        var refresh = hub.RefreshAsync(first.Set);
        Assert.True(first.Wait(TimeSpan.FromSeconds(10)));
        Assert.Equal(["nhanh"], hub.Now.Select(s => s.Id));
        slow.Set();
        await refresh;
        Assert.Equal(["chậm", "nhanh"], hub.Now.Select(s => s.Id));
    }

    [Fact]
    public void Change_waits_until_windows_reports_the_new_value()
    {
        var reads = 0;
        // Windows nhận lệnh nhưng vài lần đọc sau mới báo giá trị mới.
        var hub = new SettingsHub([() => [Make("a", ++reads > 3 ? "1" : "0")]]);
        Assert.True(SettingsHub.Change(hub.Read()[0], "1"));
        Assert.True(reads > 3);
    }

    [Fact]
    public void Change_reports_when_windows_ignores_it()
    {
        var hub = new SettingsHub([() => [Make("a") with { Timeout = TimeSpan.FromMilliseconds(1) }]]);
        Assert.False(SettingsHub.Change(hub.Read()[0], "1"));
    }
}
