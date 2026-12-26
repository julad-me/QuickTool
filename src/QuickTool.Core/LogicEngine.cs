namespace QuickTool;

/// <summary>Trạng thái của một logic so với máy hiện tại.</summary>
/// <param name="Problem">Lý do chưa chạy được, hoặc null khi chạy được.</param>
/// <param name="Active">Máy đang đúng như logic này đặt.</param>
public sealed record LogicState(string? Problem, bool Active);

/// <summary>Một thay đổi đã làm xong.</summary>
public sealed record Change(Setting Setting, string? Before, string After);

/// <param name="Error">Null khi mọi bước đều xong.</param>
/// <param name="Changes">Những gì đã thực sự thay đổi, kể cả khi có lỗi giữa chừng.</param>
/// <param name="Restored">True nếu lần chạy này trả máy về như trước khi dùng logic.</param>
public sealed record RunResult(string? Error, IReadOnlyList<Change> Changes, bool Restored = false);

/// <summary>Kiểm tra và chạy logic. Không an toàn khi gọi từ nhiều luồng cùng lúc.</summary>
public sealed class LogicEngine
{
    /// <summary>Giá trị trước khi chạy từng logic, để bấm lần nữa thì trả lại. Chỉ nhớ tới khi tắt app.</summary>
    readonly Dictionary<string, Dictionary<string, string>> _before = [];

    public static LogicState Inspect(Logic logic, IReadOnlyList<Setting> now)
    {
        if (Plan(logic, now, out var plan) is { } problem) return new LogicState(problem, false);
        return new LogicState(null, plan.All(p => p.Setting.Matches(p.Setting.Value, p.Value)));
    }

    /// <summary>Chạy logic, hoặc trả lại như trước nếu máy đang đúng như logic đặt. Thiếu thiết bị thì không đổi gì cả.</summary>
    public RunResult Run(Logic logic, IReadOnlyList<Setting> now)
    {
        if (Plan(logic, now, out var plan) is { } problem) return new RunResult(problem + ".", []);

        var changing = plan.Where(p => !p.Setting.Matches(p.Setting.Value, p.Value)).Select(p => p.Setting.Id).ToHashSet();
        if (changing.Count > 0)
        {
            // Chạy lại sau khi có bước bị đổi lẻ thì vẫn giữ giá trị cũ đã nhớ cho các bước khác.
            var before = _before.GetValueOrDefault(logic.Id, []);
            // Đổi độ phân giải có thể kéo theo tần số quét, nên nhớ cả những cài đặt phụ thuộc.
            foreach (var setting in now.Where(s => s.Value is not null && (changing.Contains(s.Id) || (s.DependsOn is { } parent && changing.Contains(parent)))))
                before[setting.Id] = setting.Value!;
            _before[logic.Id] = before;
            return Apply(plan);
        }

        // Không nhớ giá trị cũ thì chỉ đảo được các nút bật/tắt.
        var back = _before.Remove(logic.Id, out var known)
            ? now.Where(s => known.ContainsKey(s.Id)).Select(s => (s, known[s.Id])).ToList()
            : plan.Where(p => p.Setting.Kind == SettingKind.Toggle).Select(p => (p.Setting, p.Setting.Next!)).ToList();
        return back.Count == 0
            ? new RunResult($"\"{logic.Name}\" đang được dùng rồi, và QuickTool không nhớ trạng thái trước đó để trả lại.", [])
            : Apply(back) with { Restored = true };
    }

    /// <summary>Đặt từng cài đặt theo thứ tự an toàn, bỏ qua những cái đã đúng.</summary>
    public static RunResult Apply(IEnumerable<(Setting Setting, string Value)> plan)
    {
        var done = new List<Change>();
        foreach (var (planned, value) in plan.OrderBy(p => p.Setting.ApplyOrder))
        {
            try
            {
                // Bước trước có thể đã làm đổi bước này, ví dụ đổi độ phân giải thì tần số quét đổi theo.
                var setting = SettingsHub.Reread(planned) ?? planned;
                if (setting.Matches(setting.Value, value)) continue;
                if (setting.Kind == SettingKind.Choice && setting.Options.All(o => o.Value != value))
                    return Fail($"{setting.Name} không có {setting.TextOf(value)}", done);
                if (!SettingsHub.Change(setting, value)) return Fail($"Windows không đổi {setting.Name} sang {setting.TextOf(value)}", done);
                done.Add(new Change(setting, setting.Value, value));
            }
            catch (Exception e) { return Fail($"{planned.Name}: {e.Message.TrimEnd('.')}", done); }
        }
        return new RunResult(null, done);
    }

    static RunResult Fail(string error, List<Change> done) =>
        new(done.Count == 0 ? $"{error}." : $"{error}. Phần đã đổi: {string.Join(", ", done.Select(c => c.Setting.Name))}.", done);

    /// <summary>Tìm cài đặt và giá trị cho từng bước. Trả về lý do nếu thiếu, hoặc null khi đủ.</summary>
    static string? Plan(Logic logic, IReadOnlyList<Setting> now, out List<(Setting Setting, string Value)> plan)
    {
        plan = [];
        if (logic.Steps.Count == 0) return "Logic chưa có thay đổi nào";
        foreach (var step in logic.Steps)
        {
            if (now.FirstOrDefault(s => s.Id == step.Setting) is not { } setting) return $"Chưa thấy {step.Name}";
            if (setting.Problem is { } problem) return $"{setting.Name}: {problem}";

            var value = step.Value;
            if (setting.Kind == SettingKind.Choice && setting.Options.All(o => o.Value != value))
            {
                // Windows có thể cấp mã mới khi thiết bị đổi cổng, nên tìm theo tên nếu chỉ có đúng một cái trùng tên.
                var named = setting.Options.Where(o => o.FullName == step.Label).Take(2).ToList();
                if (named.Count == 1) value = named[0].Value;
                else if (logic.Steps.All(s => s.Setting != setting.DependsOn)) return $"{setting.Name}: chưa có {step.Label}";
            }
            plan.Add((setting, value));
        }
        return null;
    }
}
