using System.Text.Json.Serialization;

namespace DTool;

public enum HdrAction { On, Off, Toggle }

/// <summary>Bước đổi HDR. Tên màn hình được lưu để hiển thị và để tìm lại khi đường dẫn thiết bị thay đổi.</summary>
public sealed record HdrStep(HdrAction Action, string DevicePath, string DisplayName);

/// <summary>Bước chuyển đầu ra âm thanh.</summary>
public sealed record AudioStep(string DeviceId, string DeviceName);

/// <summary>Một logic do người dùng đặt: một nút chạy một hoặc nhiều thay đổi.</summary>
public sealed record Logic(string Id, string Name, HdrStep? Hdr, AudioStep? Audio)
{
    public static string NewId() => Guid.NewGuid().ToString("N");

    /// <summary>Mô tả ngắn các việc logic sẽ làm.</summary>
    [JsonIgnore]
    public string Description
    {
        get
        {
            var parts = new List<string>();
            if (Hdr is not null)
                parts.Add(Hdr.Action switch { HdrAction.On => "Bật", HdrAction.Off => "Tắt", _ => "Bật/tắt" } + $" HDR {Hdr.DisplayName}");
            if (Audio is not null) parts.Add($"Âm thanh: {Audio.DeviceName}");
            return string.Join(" · ", parts);
        }
    }

    /// <summary>Bộ logic ban đầu, tạo từ thiết bị đang có trên máy.</summary>
    public static List<Logic> Defaults(SystemSnapshot system)
    {
        var hdr = system.Displays.Where(d => d.HdrSupported).ToList();
        return
        [
            .. hdr.Select(d => new Logic(NewId(), hdr.Count == 1 ? "Bật/tắt HDR" : $"Bật/tắt HDR {d.Name}",
                new HdrStep(HdrAction.Toggle, d.DevicePath, d.Name), null)),
            .. system.Outputs.Select(o => new Logic(NewId(), o.ShortName, null, new AudioStep(o.Id, o.Name))),
        ];
    }
}
