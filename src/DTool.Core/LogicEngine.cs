namespace DTool;

/// <summary>Trạng thái của một logic so với máy hiện tại.</summary>
/// <param name="Problem">Lý do chưa chạy được, hoặc null khi chạy được.</param>
/// <param name="Active">Máy đang đúng như logic này đặt. Với logic bật/tắt HDR thì nghĩa là HDR đang bật.</param>
public sealed record LogicState(string? Problem, bool Active, string Text);

/// <param name="Error">Null khi mọi bước đều xong.</param>
public sealed record RunResult(string? Error)
{
    public bool Ok => Error is null;
}

/// <summary>Tìm thiết bị, kiểm tra trạng thái và chạy logic.</summary>
public sealed class LogicEngine(ISystemSettings system)
{
    public SystemSnapshot Read() => system.Read();

    public static LogicState Inspect(Logic logic, SystemSnapshot now)
    {
        if (Resolve(logic, now, out var display, out var output) is { } problem) return new LogicState(problem, false, problem);

        var hdrMatches = display is null || display.HdrOn == (logic.Hdr!.Action != HdrAction.Off);
        var audioMatches = output is null || output.IsDefault;
        var active = hdrMatches && audioMatches;
        var text = display is not null && output is null && logic.Hdr!.Action == HdrAction.Toggle ? display.HdrText
            : active ? "Đang dùng" : logic.Description;
        return new LogicState(null, active, text);
    }

    /// <summary>Chạy mọi bước. Nếu thiếu thiết bị thì không đổi gì cả.</summary>
    public RunResult Run(Logic logic)
    {
        var done = new List<string>();
        try
        {
            if (Resolve(logic, system.Read(), out var display, out var output) is { } problem) return new RunResult(problem);

            // Âm thanh đi trước vì gần như tức thì, còn HDR làm màn hình chớp.
            if (output is not null)
            {
                if (!output.IsDefault && !system.SetAudio(output)) return Fail($"Windows không chuyển âm thanh sang {output.Name}", done);
                done.Add("âm thanh");
            }
            if (display is not null)
            {
                var on = logic.Hdr!.Action switch { HdrAction.On => true, HdrAction.Off => false, _ => !display.HdrOn };
                if (on != display.HdrOn && !system.SetHdr(display, on)) return Fail($"Windows không {(on ? "bật" : "tắt")} HDR trên {display.Name}", done);
            }
            return new RunResult(null as string);
        }
        catch (Exception e) { return Fail(e.Message.TrimEnd('.'), done); }
    }

    static RunResult Fail(string error, List<string> done) =>
        new(done.Count == 0 ? $"{error}." : $"{error}. Phần đã đổi: {string.Join(", ", done)}.");

    /// <summary>Trả về lý do nếu thiếu thiết bị, hoặc null khi đủ.</summary>
    static string? Resolve(Logic logic, SystemSnapshot now, out DisplayTarget? display, out AudioOutput? output)
    {
        display = null;
        output = null;
        if (logic.Hdr is null && logic.Audio is null) return "Logic chưa có thay đổi nào";

        if (logic.Hdr is { } hdr)
        {
            display = Find(now.Displays, d => d.DevicePath == hdr.DevicePath, d => d.Name == hdr.DisplayName);
            if (display is null) return $"Chưa thấy màn hình {hdr.DisplayName}";
            if (!display.HdrSupported) return $"{display.Name}: {display.HdrText}";
        }
        if (logic.Audio is { } audio)
        {
            output = Find(now.Outputs, o => o.Id == audio.DeviceId, o => o.Name == audio.DeviceName);
            if (output is null) return $"Chưa kết nối {audio.DeviceName}";
        }
        return null;
    }

    /// <summary>Windows có thể cấp mã mới khi thiết bị đổi cổng, nên tìm theo tên nếu chỉ có đúng một thiết bị trùng tên.</summary>
    static T? Find<T>(IReadOnlyList<T> items, Func<T, bool> sameId, Func<T, bool> sameName) where T : class
    {
        if (items.FirstOrDefault(sameId) is { } exact) return exact;
        var named = items.Where(sameName).Take(2).ToList();
        return named.Count == 1 ? named[0] : null;
    }
}
