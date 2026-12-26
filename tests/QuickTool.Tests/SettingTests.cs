namespace QuickTool.Tests;

public class SettingTests
{
    static Setting Make(SettingKind kind, string? value, params Option[] options) =>
        new("x", "Thử", kind, SettingGroup.Look, "A", _ => { }) { Value = value, Options = options };

    static readonly Option[] Three = [new("a", "Loa"), new("b", "Tai nghe") { Glyph = "B" }, new("c", "TV")];

    [Theory]
    [InlineData("0", "1")]
    [InlineData("1", "0")]
    [InlineData(null, "1")]
    public void Toggle_flips(string? now, string next) => Assert.Equal(next, Make(SettingKind.Toggle, now).Next);

    [Theory]
    [InlineData("a", "b")]
    [InlineData("c", "a")]
    [InlineData("lạ", "a")]
    public void Choice_goes_to_the_next_option(string now, string next) => Assert.Equal(next, Make(SettingKind.Choice, now, Three).Next);

    [Fact]
    public void Nothing_to_switch_to_when_there_is_one_option() => Assert.Null(Make(SettingKind.Choice, "a", Three[0]).Next);

    [Fact]
    public void Range_has_no_next_value() => Assert.Null(Make(SettingKind.Range, "50").Next);

    [Fact]
    public void Texts_follow_the_kind()
    {
        Assert.Equal("Bật", Make(SettingKind.Toggle, "1").Text);
        Assert.Equal("Tai nghe", Make(SettingKind.Choice, "b", Three).Text);
        Assert.Equal("50%", (Make(SettingKind.Range, "50") with { Unit = "%" }).Text);
        Assert.Equal("Không rõ", Make(SettingKind.Range, null).Text);
    }

    [Fact]
    public void Glyph_follows_the_value()
    {
        Assert.Equal("B", Make(SettingKind.Choice, "b", Three).CurrentGlyph);
        Assert.Equal("A", Make(SettingKind.Choice, "a", Three).CurrentGlyph);
        Assert.Equal("tắt", (Make(SettingKind.Toggle, "0") with { OffGlyph = "tắt" }).CurrentGlyph);
        Assert.Equal("A", (Make(SettingKind.Toggle, "1") with { OffGlyph = "tắt" }).CurrentGlyph);
    }
}
