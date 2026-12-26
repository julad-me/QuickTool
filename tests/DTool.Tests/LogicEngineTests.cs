namespace DTool.Tests;

public class LogicEngineTests
{
    readonly FakeSystem _system = new();
    LogicEngine Engine => new(_system);

    static Logic Make(HdrAction? hdr = null, string? audioId = null, string audioName = "Speakers (Realtek)") =>
        new("1", "Thử", hdr is { } a ? new HdrStep(a, "path-1", "VG27A") : null, audioId is null ? null : new AudioStep(audioId, audioName));

    [Fact]
    public void Toggle_flips_hdr_each_run()
    {
        var logic = Make(HdrAction.Toggle);
        Assert.True(Engine.Run(logic).Ok);
        Assert.True(_system.Displays[0].HdrOn);
        Assert.True(Engine.Run(logic).Ok);
        Assert.False(_system.Displays[0].HdrOn);
    }

    [Fact]
    public void Combined_logic_changes_both()
    {
        Assert.True(Engine.Run(Make(HdrAction.On, "id-loa")).Ok);
        Assert.Equal(["audio id-loa", "hdr VG27A True"], _system.Calls);
    }

    [Fact]
    public void Nothing_is_sent_when_already_in_place()
    {
        Assert.True(Engine.Run(Make(HdrAction.Off, "id-tai")).Ok);
        Assert.Empty(_system.Calls);
    }

    [Fact]
    public void Missing_device_changes_nothing()
    {
        var result = Engine.Run(Make(HdrAction.On, "id-khac", "TV"));
        Assert.Equal("Chưa kết nối TV", result.Error);
        Assert.Empty(_system.Calls);
    }

    [Fact]
    public void Device_with_new_id_is_found_by_name() => Assert.True(Engine.Run(Make(audioId: "id-cu")).Ok);

    [Fact]
    public void Two_devices_with_the_same_name_are_not_guessed()
    {
        _system.Outputs.Add(new("id-loa-2", "Speakers (Realtek)", false));
        Assert.False(Engine.Run(Make(audioId: "id-cu")).Ok);
        Assert.Empty(_system.Calls);
    }

    [Fact]
    public void Failure_names_what_already_changed()
    {
        _system.RefuseHdr = true;
        Assert.Equal("Windows không bật HDR trên VG27A. Phần đã đổi: âm thanh.", Engine.Run(Make(HdrAction.On, "id-loa")).Error);
    }

    [Fact]
    public void Audio_failure_stops_before_hdr()
    {
        _system.RefuseAudio = true;
        Assert.False(Engine.Run(Make(HdrAction.On, "id-loa")).Ok);
        Assert.Equal(["audio id-loa"], _system.Calls);
    }

    [Theory]
    [InlineData(HdrAction.On, null, false)]
    [InlineData(HdrAction.Off, null, true)]
    [InlineData(HdrAction.Toggle, null, false)]
    [InlineData(null, "id-tai", true)]
    [InlineData(null, "id-loa", false)]
    [InlineData(HdrAction.Off, "id-tai", true)]
    [InlineData(HdrAction.Off, "id-loa", false)]
    [InlineData(HdrAction.On, "id-tai", false)]
    public void Active_only_when_every_part_matches(HdrAction? hdr, string? audio, bool active) =>
        Assert.Equal(active, LogicEngine.Inspect(Make(hdr, audio), _system.Read()).Active);

    [Fact]
    public void Display_without_hdr_is_a_problem()
    {
        _system.Displays = [new("VG27A", "path-1", false, false, null)];
        Assert.NotNull(LogicEngine.Inspect(Make(HdrAction.On), _system.Read()).Problem);
    }

    [Fact]
    public void Defaults_cover_hdr_and_every_output() =>
        Assert.Equal(["Bật/tắt HDR", "HyperX", "Realtek"], Logic.Defaults(_system.Read()).Select(l => l.Name));
}
