namespace QuickTool.Tests;

public class LogicEngineTests
{
    static readonly Step HdrOn = new("hdr:X", "1", "HDR", "Bật"), Speakers = new("audio.output", "id-loa", "Đầu ra âm thanh", "Speakers (Realtek)");

    readonly FakeMachine _machine = new();
    readonly LogicEngine _engine = new();

    static Logic Make(params Step[] steps) => new("logic:1", "Xem phim", steps);

    RunResult Run(Logic logic) => _engine.Run(logic, _machine.Now);

    [Fact]
    public void Every_step_is_applied_in_a_safe_order()
    {
        var logic = Make(HdrOn, new("audio.volume", "30", "Âm lượng", "30%"), new("rate:X", "165", "Tần số quét", "165 Hz"), Speakers);
        var result = Run(logic);
        Assert.Null(result.Error);
        // Chọn thiết bị trước khi đặt âm lượng, và HDR sau tần số quét.
        Assert.Equal(["audio.output=id-loa", "audio.volume=30", "rate:X=165", "hdr:X=1"], _machine.Calls);
        Assert.True(LogicEngine.Inspect(logic, _machine.Now).Active);
    }

    [Fact]
    public void Running_an_active_logic_restores_what_was_before()
    {
        var logic = Make(HdrOn, Speakers);
        Run(logic);
        var result = Run(logic);
        Assert.True(result.Restored);
        Assert.Equal("0", _machine["hdr:X"]);
        Assert.Equal("id-tai", _machine["audio.output"]);
    }

    [Fact]
    public void Restoring_leaves_alone_what_was_already_in_place()
    {
        _machine["audio.output"] = "id-loa";
        var logic = Make(HdrOn, Speakers);
        Run(logic);
        Run(logic);
        Assert.Equal("0", _machine["hdr:X"]);
        Assert.Equal("id-loa", _machine["audio.output"]);
    }

    [Fact]
    public void Restoring_does_not_flip_a_toggle_that_was_already_in_place()
    {
        _machine["hdr:X"] = "1";
        var logic = Make(HdrOn, Speakers);
        Run(logic);
        Run(logic);
        Assert.Equal("1", _machine["hdr:X"]);
        Assert.Equal("id-tai", _machine["audio.output"]);
    }

    [Fact]
    public void Restoring_the_resolution_restores_the_refresh_rate_it_dragged_along()
    {
        _machine["rate:X"] = "165";
        _machine.Change("resolution:X", s => s with
        {
            // Như màn hình thật: mức 165 Hz không có ở độ phân giải thấp nên rơi xuống 60.
            Apply = value => (_machine["resolution:X"], _machine["rate:X"]) = (value, "60"),
        });
        var logic = Make(new Step("resolution:X", "1920x1080", "Độ phân giải", "1920 × 1080"));
        Run(logic);
        Assert.Equal("60", _machine["rate:X"]);
        Run(logic);
        Assert.Equal(("2560x1440", "165"), (_machine["resolution:X"], _machine["rate:X"]));
    }

    [Fact]
    public void Running_again_after_a_manual_change_still_remembers_the_first_values()
    {
        var logic = Make(HdrOn, Speakers);
        Run(logic);
        _machine["hdr:X"] = "0";
        Run(logic);
        Assert.True(Run(logic).Restored);
        Assert.Equal("id-tai", _machine["audio.output"]);
    }

    [Fact]
    public void Active_logic_with_unknown_history_flips_its_toggles()
    {
        _machine["hdr:X"] = "1";
        Assert.True(Run(Make(HdrOn)).Restored);
        Assert.Equal("0", _machine["hdr:X"]);
    }

    [Fact]
    public void Active_logic_that_cannot_be_undone_says_so()
    {
        _machine["audio.output"] = "id-loa";
        Assert.Contains("đang được dùng rồi", Run(Make(Speakers)).Error);
        Assert.Empty(_machine.Calls);
    }

    [Fact]
    public void Missing_setting_changes_nothing()
    {
        var logic = Make(Speakers, new Step("hdr:TV", "1", "HDR LG TV", "Bật"));
        Assert.Equal("Chưa thấy HDR LG TV", LogicEngine.Inspect(logic, _machine.Now).Problem);
        Assert.Equal("Chưa thấy HDR LG TV.", Run(logic).Error);
        Assert.Empty(_machine.Calls);
    }

    [Fact]
    public void Missing_option_changes_nothing()
    {
        Assert.Equal("Đầu ra âm thanh: chưa có TV (LG).", Run(Make(HdrOn, new Step("audio.output", "id-tv", "Đầu ra âm thanh", "TV (LG)"))).Error);
        Assert.Empty(_machine.Calls);
    }

    [Fact]
    public void Device_with_a_new_id_is_found_by_its_full_name()
    {
        Assert.Null(Run(Make(Speakers with { Value = "id-cũ" })).Error);
        Assert.Equal("id-loa", _machine["audio.output"]);
    }

    [Fact]
    public void Two_devices_with_the_same_name_are_never_guessed()
    {
        _machine.Change("audio.output", s => s with { Options = [.. s.Options, new Option("id-loa-2", "Speakers") { FullName = "Speakers (Realtek)" }] });
        Assert.NotNull(Run(Make(Speakers with { Value = "id-cũ" })).Error);
        Assert.Empty(_machine.Calls);
    }

    [Fact]
    public void Refresh_rate_may_only_exist_at_the_resolution_set_by_the_same_logic()
    {
        var rate = new Step("rate:X", "240", "Tần số quét", "240 Hz");
        Assert.NotNull(Run(Make(rate)).Error);
        Assert.Null(Run(Make(rate, new Step("resolution:X", "1920x1080", "Độ phân giải", "1920 × 1080"))).Error);
        Assert.Equal(["resolution:X=1920x1080", "rate:X=240"], _machine.Calls);
    }

    [Fact]
    public void Failure_reports_what_was_already_changed()
    {
        _machine.Stuck.Add("hdr:X");
        var result = Run(Make(HdrOn, Speakers));
        Assert.Equal("Windows không đổi HDR sang Bật. Phần đã đổi: Đầu ra âm thanh.", result.Error);
        Assert.Equal("audio.output", Assert.Single(result.Changes).Setting.Id);
    }

    [Fact]
    public void Exception_becomes_an_error_with_the_setting_name()
    {
        _machine.Change("hdr:X", s => s with { Apply = _ => throw new InvalidOperationException("hỏng.") });
        Assert.Equal("HDR: hỏng.", Run(Make(HdrOn)).Error);
    }

    [Fact]
    public void Blocked_setting_shows_the_reason()
    {
        _machine.Change("hdr:X", s => s with { Problem = "bị khóa" });
        Assert.Equal("HDR: bị khóa", LogicEngine.Inspect(Make(HdrOn), _machine.Now).Problem);
    }

    [Fact]
    public void Empty_logic_cannot_run() => Assert.Equal("Logic chưa có thay đổi nào.", Run(Make()).Error);

    [Fact]
    public void Volume_rounded_by_the_device_still_counts_as_active()
    {
        _machine["audio.volume"] = "31";
        Assert.True(LogicEngine.Inspect(Make(new Step("audio.volume", "30", "Âm lượng", "30%")), _machine.Now).Active);
    }

    [Fact]
    public void Name_is_suggested_from_the_steps() => Assert.Equal("HDR + Speakers + Tắt Mic", Logic.SuggestName([HdrOn, Speakers, new("mic.on", "0", "Mic", "Tắt")]));
}
