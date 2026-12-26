namespace DTool;

/// <summary>Giữ danh sách logic và chạy chúng ngoài luồng giao diện. Chỉ gọi từ luồng giao diện.</summary>
public sealed class Controller(ISystemSettings system, LogicStore store)
{
    readonly LogicEngine _engine = new(system);
    readonly SemaphoreSlim _oneAtATime = new(1);

    public IReadOnlyList<Logic> Logics { get; private set; } = [];

    /// <summary>Báo khi danh sách logic thay đổi hoặc một logic vừa chạy xong.</summary>
    public event Action? Changed;

    /// <summary>Đọc logic đã lưu, hoặc tạo bộ ban đầu. Trả về lời cảnh báo nếu có.</summary>
    public async Task<string?> LoadAsync()
    {
        string? warning = null;
        var saved = store.Load(out var broken);
        if (broken is not null) warning = $"File logic bị hỏng. DTool đã tạo lại từ đầu và giữ file cũ tại {broken}";
        if (saved is not null)
        {
            Logics = saved;
        }
        else
        {
            try { Save(Logic.Defaults(await ReadAsync())); }
            catch (Exception e) { warning ??= $"Không đọc được thiết bị: {e.Message}"; }
        }
        Changed?.Invoke();
        return warning;
    }

    public Task<SystemSnapshot> ReadAsync() => Task.Run(_engine.Read);

    public SystemSnapshot Read() => _engine.Read();

    public void Save(IReadOnlyList<Logic> logics)
    {
        store.Save(logics);
        Logics = logics;
        Changed?.Invoke();
    }

    public async Task<RunResult> RunAsync(Logic logic)
    {
        // Bấm liên tiếp thì chạy lần lượt, để hai lần đổi HDR không chồng lên nhau.
        await _oneAtATime.WaitAsync();
        try { return await Task.Run(() => _engine.Run(logic)); }
        finally
        {
            _oneAtATime.Release();
            Changed?.Invoke();
        }
    }
}
