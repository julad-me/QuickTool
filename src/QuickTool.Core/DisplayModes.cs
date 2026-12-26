using System.Globalization;

namespace QuickTool;

/// <summary>Một chế độ màn hình mà Windows báo là dùng được.</summary>
public readonly record struct DisplayMode(int Width, int Height, int Hertz)
{
    public string Resolution => string.Create(CultureInfo.InvariantCulture, $"{Width}x{Height}");
}

/// <summary>Rút gọn danh sách chế độ màn hình, vì Windows báo hàng chục chế độ gần giống nhau.</summary>
public static class DisplayModes
{
    const int MaxResolutions = 8;

    /// <summary>Các tần số quét dùng được ở độ phân giải hiện tại, từ thấp đến cao.</summary>
    public static List<int> Rates(IEnumerable<DisplayMode> modes, DisplayMode current)
    {
        var all = modes.Where(m => m.Resolution == current.Resolution).Select(m => m.Hertz).Append(current.Hertz).ToHashSet();
        // 59 và 60 Hz là 59,94 và 60 Hz, nhìn không khác nhau. Giữ lại số tròn, trừ khi đang dùng số kia.
        return [.. all.Where(hz => hz == current.Hertz || !all.Contains(hz + 1)).Order()];
    }

    /// <summary>Các độ phân giải cùng tỉ lệ khung hình với màn hình, từ cao đến thấp.</summary>
    public static List<DisplayMode> Resolutions(IReadOnlyCollection<DisplayMode> modes, DisplayMode current)
    {
        if (modes.Count == 0) return [current];
        var native = modes.MaxBy(m => (long)m.Width * m.Height);
        var ratio = (double)native.Width / native.Height;
        return
        [
            .. modes
                .Where(m => Math.Abs((double)m.Width / m.Height - ratio) < 0.02 && Math.Min(m.Width, m.Height) >= 720)
                .DistinctBy(m => m.Resolution)
                .OrderByDescending(m => (long)m.Width * m.Height)
                .Take(MaxResolutions)
                .Append(current)
                .DistinctBy(m => m.Resolution)
                .OrderByDescending(m => (long)m.Width * m.Height),
        ];
    }

    /// <summary>Tần số quét khi chuyển sang độ phân giải mới: giữ như cũ nếu được, không thì lấy mức cao nhất.</summary>
    public static int RateFor(IReadOnlyCollection<DisplayMode> modes, string resolution, int wanted)
    {
        var rates = modes.Where(m => m.Resolution == resolution).Select(m => m.Hertz).ToList();
        return rates.Contains(wanted) ? wanted : rates.Max();
    }
}
