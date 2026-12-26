namespace DTool.Tests;

sealed class FakeSystem : ISystemSettings
{
    public List<DisplayTarget> Displays = [new("VG27A", "path-1", true, false, null)];
    public List<AudioOutput> Outputs = [new("id-tai", "Headphones (HyperX)", true), new("id-loa", "Speakers (Realtek)", false)];
    public bool RefuseHdr, RefuseAudio;
    public List<string> Calls = [];

    public SystemSnapshot Read() => new([.. Displays], [.. Outputs]);

    public bool SetHdr(DisplayTarget display, bool on)
    {
        Calls.Add($"hdr {display.Name} {on}");
        if (RefuseHdr) return false;
        Displays = [.. Displays.Select(d => d.DevicePath == display.DevicePath ? d with { HdrOn = on } : d)];
        return true;
    }

    public bool SetAudio(AudioOutput output)
    {
        Calls.Add($"audio {output.Id}");
        if (RefuseAudio) return false;
        Outputs = [.. Outputs.Select(o => o with { IsDefault = o.Id == output.Id })];
        return true;
    }
}
