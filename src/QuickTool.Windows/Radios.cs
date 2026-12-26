using Windows.Devices.Radios;
using Windows.Foundation;

namespace QuickTool;

/// <summary>Bật tắt Bluetooth và Wi-Fi.</summary>
static class Radios
{
    public static IEnumerable<Setting> Read()
    {
        var radios = Radio.GetRadiosAsync().AsTask().GetAwaiter().GetResult();
        // Máy có thể có hai bộ thu phát cùng loại, khi đó bật tắt chung.
        foreach (var kind in radios.GroupBy(r => r.Kind).OrderBy(g => g.Key))
        {
            var (id, name, glyph, page) = kind.Key switch
            {
                RadioKind.Bluetooth => ("radio.bluetooth", "Bluetooth", "\uE702", "ms-settings:bluetooth"),
                RadioKind.WiFi => ("radio.wifi", "Wi-Fi", "\uE701", "ms-settings:network-wifi"),
                _ => default,
            };
            if (id is null) continue;

            yield return new Setting(id, name, SettingKind.Toggle, SettingGroup.Connection, glyph, value => Write([.. kind], value == Setting.On))
            {
                Value = kind.Any(r => r.State == RadioState.On) ? Setting.On : Setting.Off,
                Problem = kind.All(r => r.State == RadioState.Disabled) ? "bị tắt bằng công tắc trên máy hoặc trong BIOS" : null,
                Timeout = TimeSpan.FromSeconds(10),
                Page = page,
            };
        }
    }

    static void Write(List<Radio> radios, bool on)
    {
        var state = on ? RadioState.On : RadioState.Off;
        foreach (var radio in radios)
        {
            // Windows thường cho app đổi luôn. Nếu không thì xin quyền rồi thử lại một lần.
            if (Wait(radio.SetStateAsync(state)) || (Wait(Radio.RequestAccessAsync()) && Wait(radio.SetStateAsync(state)))) continue;
            throw new UnauthorizedAccessException("Windows không cho app đổi. Xem mục Radio trong Cài đặt > Quyền riêng tư và bảo mật");
        }
    }

    static bool Wait(IAsyncOperation<RadioAccessStatus> request) => request.AsTask().GetAwaiter().GetResult() == RadioAccessStatus.Allowed;
}
