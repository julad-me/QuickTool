namespace QuickTool.Tests;

public class DeviceTests
{
    [Theory]
    [InlineData(@"\\?\DISPLAY#ABC1234#5&1a2b&0&UID4352#{e6f07b5f}", "ABC1234")]
    [InlineData("", "display")]
    [InlineData(null, "display")]
    public void Display_key_is_the_model(string? path, string key) => Assert.Equal(key, DisplayKey.FromDevicePath(path));

    [Fact]
    public void Same_model_twice_gets_a_number() => Assert.Equal(["A", "B", "A-2", "A-3"], DisplayKey.Unique(["A", "B", "A", "A"]));

    [Fact]
    public void Audio_names_are_shortened_only_when_still_distinct()
    {
        Assert.Equal(["Headphones", "Speakers"], DeviceNames.Shorten(["Headphones (Logitech G Pro)", "Speakers (High Definition Audio Device)"]));
        Assert.Equal(["Logitech", "Realtek(R) Audio", "TV"], DeviceNames.Shorten(["Speakers (Logitech)", "Speakers (Realtek(R) Audio)", "TV (NVIDIA)"]));
        Assert.Equal(["Speakers (X)", "Speakers (X)"], DeviceNames.Shorten(["Speakers (X)", "Speakers (X)"]));
        Assert.Equal(["Loa"], DeviceNames.Shorten(["Loa"]));
    }

    static readonly DisplayMode Now = new(2560, 1440, 165);

    static readonly DisplayMode[] Modes =
    [
        Now, new(2560, 1440, 59), new(2560, 1440, 60), new(2560, 1440, 120), new(2560, 1440, 119), new(2560, 1440, 144),
        new(1920, 1080, 60), new(1920, 1080, 120), new(1920, 1200, 60), new(1280, 720, 60), new(1024, 768, 60), new(640, 360, 60),
    ];

    [Fact]
    public void Nearly_equal_refresh_rates_are_merged()
    {
        Assert.Equal([60, 120, 144, 165], DisplayModes.Rates(Modes, Now));
        Assert.Equal([59, 60, 120, 144, 165], DisplayModes.Rates(Modes, Now with { Hertz = 59 }));
    }

    [Fact]
    public void Resolutions_keep_the_shape_of_the_screen() =>
        Assert.Equal(["2560x1440", "1920x1080", "1280x720"], DisplayModes.Resolutions(Modes, Now).Select(m => m.Resolution));

    [Fact]
    public void Current_resolution_is_always_listed() =>
        Assert.Contains("1024x768", DisplayModes.Resolutions(Modes, new DisplayMode(1024, 768, 60)).Select(m => m.Resolution));

    [Theory]
    [InlineData(120, 120)]
    [InlineData(165, 120)]
    [InlineData(60, 60)]
    public void New_resolution_keeps_the_refresh_rate_or_takes_the_highest(int wanted, int expected) =>
        Assert.Equal(expected, DisplayModes.RateFor(Modes, "1920x1080", wanted));
}
