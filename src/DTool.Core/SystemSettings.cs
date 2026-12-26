using System.Runtime.Versioning;

namespace DTool;

/// <summary>Trạng thái máy tại một thời điểm.</summary>
public sealed record SystemSnapshot(IReadOnlyList<DisplayTarget> Displays, IReadOnlyList<AudioOutput> Outputs);

/// <summary>Các cài đặt Windows mà logic có thể đọc và đổi.</summary>
public interface ISystemSettings
{
    SystemSnapshot Read();

    /// <summary>Trả về false nếu đã gửi lệnh mà Windows không đổi.</summary>
    bool SetHdr(DisplayTarget display, bool on);

    /// <inheritdoc cref="SetHdr"/>
    bool SetAudio(AudioOutput output);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsSettings : ISystemSettings
{
    public SystemSnapshot Read() => new(Displays.List(), AudioOutputs.List());
    public bool SetHdr(DisplayTarget display, bool on) => Displays.SetHdr(display, on, TimeSpan.FromSeconds(10));
    public bool SetAudio(AudioOutput output) => AudioOutputs.SetDefault(output.Id, TimeSpan.FromSeconds(3));
}
