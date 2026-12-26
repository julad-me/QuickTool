namespace QuickTool;

/// <summary>Kết quả của một lần bấm, để báo cho người dùng.</summary>
/// <param name="Text">Trạng thái mới, hoặc lý do nếu lỗi.</param>
public sealed record Outcome(string Glyph, string Title, string Text, bool Failed = false)
{
    public static Outcome Error(string title, string reason) => new("\uE7BA", title, reason, true);
}

/// <summary>Giữ trạng thái chung và chạy các thay đổi ở luồng nền. Chỉ gọi từ luồng giao diện.</summary>
public sealed class Controller(SettingsHub hub, ConfigStore store)
{
    readonly LogicEngine _engine = new();
    readonly SemaphoreSlim _oneAtATime = new(1);
    readonly HashSet<string> _busy = [], _sliding = [];
    readonly Dictionary<string, int> _nextSlide = [];

    public Config Config { get; private set; } = new();

    /// <summary>Mọi cài đặt máy này có, theo lần đọc gần nhất.</summary>
    public IReadOnlyList<Setting> Settings => hub.Now;

    /// <summary>Những cài đặt vừa đổi qua QuickTool. Khi tạo logic mới, chúng được chọn sẵn.</summary>
    public HashSet<string> RecentlyChanged { get; } = [];

    /// <summary>Hỏi người dùng có giữ chế độ màn hình mới không.</summary>
    public Func<string, Task<bool>> AskToKeep { get; set; } = _ => Task.FromResult(true);

    /// <summary>Cài đặt, cấu hình hoặc trạng thái bận vừa thay đổi.</summary>
    public event Action? Changed;

    /// <summary>Một thanh kéo không đổi được.</summary>
    public event Action<Outcome>? SlideFailed;

    public Setting? Find(string id) => Settings.FirstOrDefault(s => s.Id == id);

    public Logic? FindLogic(string id) => Config.Logics.FirstOrDefault(l => l.Id == id);

    public bool IsBusy(string id) => _busy.Contains(id);

    /// <summary>Đọc cấu hình đã lưu. Trả về lời cảnh báo nếu có.</summary>
    public string? Load()
    {
        (Config, var warning) = store.Load();
        return warning;
    }

    public void Save(Config config)
    {
        store.Save(config);
        Config = config;
        Changed?.Invoke();
    }

    /// <param name="only">Chỉ đọc lại những cài đặt này, hoặc null để đọc tất cả.</param>
    public Task RefreshAsync(IReadOnlyCollection<string>? only = null) => hub.RefreshAsync(() => Changed?.Invoke(), only);

    /// <summary>Bấm một lần vào một cài đặt hoặc một logic.</summary>
    public async Task<Outcome> RunAsync(string id)
    {
        if (FindLogic(id) is { } logic) return await RunAsync(logic);
        if (Find(id) is not { } setting) return Outcome.Error("QuickTool", "Chưa thấy cài đặt này. Có thể thiết bị đang rút.");
        return await ChangeAsync(id, setting.Name, async () =>
        {
            // Đọc lại trước khi đảo, vì trạng thái có thể vừa bị đổi ở nơi khác.
            var now = await Task.Run(() => SettingsHub.Reread(setting)) ?? setting;
            return now.Next is { } next ? await SetAsync(now, next) : Outcome.Error(now.Name, "Chỉ có một lựa chọn nên không có gì để đổi.");
        });
    }

    /// <summary>Đặt một cài đặt thành giá trị cho trước.</summary>
    public Task<Outcome> SetAsync(string id, string value) => Find(id) is { } setting
        ? ChangeAsync(id, setting.Name, () => SetAsync(setting, value))
        : Task.FromResult(Outcome.Error("QuickTool", "Chưa thấy cài đặt này. Có thể thiết bị đang rút."));

    /// <summary>Kéo một thanh. Khi kéo nhanh hơn thiết bị xử lý kịp thì chỉ gửi số mới nhất.</summary>
    public async void Slide(string id, int value)
    {
        _nextSlide[id] = value;
        if (!_sliding.Add(id)) return;
        try
        {
            while (_nextSlide.Remove(id, out var next) && Find(id) is { } setting)
                await Task.Run(() => setting.Apply(next.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            RecentlyChanged.Add(id);
        }
        catch (Exception e) { SlideFailed?.Invoke(Outcome.Error(Find(id)?.Name ?? "QuickTool", e.Message)); }
        finally { _sliding.Remove(id); }
        await RefreshAsync();
    }

    async Task<Outcome> SetAsync(Setting setting, string value)
    {
        if (setting.Problem is { } problem) return Outcome.Error(setting.Name, problem);
        var modes = CurrentModes();
        if (!await Task.Run(() => SettingsHub.Change(setting, value)))
            return Outcome.Error(setting.Name, $"Windows không đổi sang {setting.TextOf(value)}.");

        RecentlyChanged.Add(setting.Id);
        if (!await KeepAsync([new Change(setting, setting.Value, value)], modes)) return new Outcome(setting.CurrentGlyph, setting.Name, "Đã trả lại " + setting.Text);
        var changed = setting with { Value = value };
        return new Outcome(changed.CurrentGlyph, changed.Name, changed.Text);
    }

    Task<Outcome> RunAsync(Logic logic) => ChangeAsync(logic.Id, logic.Name, async () =>
    {
        var modes = CurrentModes();
        var result = await Task.Run(() => _engine.Run(logic, hub.Read()));
        if (result.Error is { } error) return Outcome.Error(logic.Name, error);
        if (!await KeepAsync(result.Changes, modes)) return new Outcome(logic.Glyph, logic.Name, "Đã trả lại chế độ màn hình cũ");
        return new Outcome(logic.Glyph, logic.Name, result.Restored ? "Đã trả lại như trước" : "Đã áp dụng");
    });

    /// <summary>Chạy một thay đổi, lần lượt từng cái để hai lần đổi màn hình không chồng lên nhau.</summary>
    async Task<Outcome> ChangeAsync(string id, string name, Func<Task<Outcome>> change)
    {
        _busy.Add(id);
        Changed?.Invoke();
        await _oneAtATime.WaitAsync();
        try { return await change(); }
        catch (Exception e) { return Outcome.Error(name, e.Message); }
        finally
        {
            _oneAtATime.Release();
            await RefreshAsync();
            _busy.Remove(id);
            Changed?.Invoke();
        }
    }

    /// <summary>Chế độ của các màn hình lúc này. Người dùng đang nhìn thấy hình, nên ghi luôn là đã xác nhận.</summary>
    List<(Setting Setting, string Value)> CurrentModes()
    {
        var modes = Settings.Where(s => s is { NeedsConfirm: true, Value: not null }).Select(s => (s, s.Value!)).ToList();
        Config = modes.Aggregate(Config, (config, m) => config.Keep(ModeKey(m.s, m.Item2)));
        return modes;
    }

    /// <summary>Hỏi lại nếu có chế độ màn hình dùng lần đầu, và trả về như cũ nếu người dùng không giữ.</summary>
    async Task<bool> KeepAsync(IReadOnlyList<Change> changes, List<(Setting Setting, string Value)> before)
    {
        var fresh = changes.Where(c => c.Setting.NeedsConfirm && !Config.KeptModes.Contains(ModeKey(c.Setting, c.After))).ToList();
        if (fresh.Count == 0) return true;
        if (await AskToKeep(string.Join(", ", fresh.Select(c => c.Setting.TextOf(c.After)))))
        {
            Save(fresh.Aggregate(Config, (config, c) => config.Keep(ModeKey(c.Setting, c.After))));
            return true;
        }
        await Task.Run(() => LogicEngine.Apply(before));
        return false;
    }

    static string ModeKey(Setting setting, string value) => $"{setting.Id}={value}";
}
