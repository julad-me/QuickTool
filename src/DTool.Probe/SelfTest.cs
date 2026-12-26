using System.Diagnostics;

namespace DTool;

/// <summary>Đổi qua lại nhiều lần để biết HDR và âm thanh có chạy ổn định không, rồi trả về trạng thái ban đầu.</summary>
sealed class SelfTest
{
    const int Switches = 20;
    static readonly TimeSpan HdrTimeout = TimeSpan.FromSeconds(10);
    static readonly TimeSpan AudioTimeout = TimeSpan.FromSeconds(3);

    readonly List<string> _lines = [];
    volatile bool _stop;

    /// <summary>Trả về true khi mọi phần đã thử đều đạt và có ít nhất một phần được thử.</summary>
    public bool Run(string reportPath)
    {
        ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; _stop = true; };
        Console.CancelKeyPress += onCancel;
        var results = new List<bool>();
        try
        {
            Log($"DTool, kết quả thử lúc {DateTime.Now:yyyy-MM-dd HH:mm}");
            Log($"Windows: {Environment.OSVersion.Version}");
            Log($"Lệnh HDR: {Displays.ApiName}");
            Log("");
            Section("HDR", results, TestHdr);
            Log("");
            if (!_stop) Section("Âm thanh", results, TestAudio);
            Log("");
            Log(_stop ? "KẾT QUẢ: đã dừng giữa chừng"
                : results.Count == 0 ? "KẾT QUẢ: không có phần nào thử được trên máy này"
                : results.All(ok => ok) ? "KẾT QUẢ: ĐẠT" : "KẾT QUẢ: CHƯA ĐẠT");
        }
        finally { Console.CancelKeyPress -= onCancel; }

        File.WriteAllLines(reportPath, _lines);
        Console.WriteLine($"\nĐã lưu kết quả vào {reportPath}");
        return !_stop && results.Count > 0 && results.All(ok => ok);
    }

    void Section(string name, List<bool> results, Action<List<bool>> test)
    {
        Log($"== {name} ==");
        try { test(results); }
        catch (Exception e)
        {
            Log($"LỖI: {e.Message}");
            results.Add(false);
        }
    }

    void TestHdr(List<bool> results)
    {
        var displays = Displays.List();
        foreach (var d in displays) Log($"- {d.Name}: {d.HdrText}");

        foreach (var display in displays.Where(d => d.HdrSupported))
        {
            if (_stop) return;
            var original = display.HdrOn;
            results.Add(Repeat($"HDR trên {display.Name}",
                i => Displays.SetHdr(display, i % 2 == 0 ? !original : original, HdrTimeout),
                () => Displays.SetHdr(display, original, HdrTimeout), TimeSpan.FromSeconds(1.5)));
        }
        if (displays.Any(d => d.HdrError is not null)) results.Add(false);
        else if (!displays.Any(d => d.HdrSupported)) Log("Bỏ qua: không có màn hình nào hỗ trợ HDR.");
    }

    void TestAudio(List<bool> results)
    {
        var outputs = AudioOutputs.List();
        foreach (var o in outputs) Log($"- {o.Name}{(o.IsDefault ? " (đang dùng)" : "")}");
        if (outputs.Count < 2)
        {
            Log("Bỏ qua: cần ít nhất hai đầu ra đang cắm.");
            return;
        }

        var original = AudioOutputs.Defaults();
        // Đi vòng qua mọi thiết bị, bắt đầu từ thiết bị ngay sau thiết bị đang dùng.
        var start = outputs.FindIndex(o => o.IsDefault);
        results.Add(Repeat("Đổi đầu ra âm thanh",
            i => AudioOutputs.SetDefault(outputs[(start + 1 + i) % outputs.Count].Id, AudioTimeout),
            () => AudioOutputs.Restore(original, AudioTimeout), TimeSpan.FromMilliseconds(300)));
    }

    bool Repeat(string name, Func<int, bool> change, Func<bool> restore, TimeSpan pause)
    {
        var passed = 0;
        var done = 0;
        var slowest = TimeSpan.Zero;
        var restored = false;
        try
        {
            for (var i = 0; i < Switches && !_stop; i++)
            {
                var clock = Stopwatch.StartNew();
                var ok = change(i);
                done++;
                if (ok) passed++;
                if (clock.Elapsed > slowest) slowest = clock.Elapsed;
                Console.Write($"\r{name}: {done}/{Switches}");
                Thread.Sleep(pause);
            }
        }
        finally
        {
            Console.WriteLine();
            try { restored = restore(); }
            catch (Exception e) { Log($"LỖI khi trả về trạng thái cũ: {e.Message}"); }
            Log($"{name}: đúng {passed}/{done} lần, chậm nhất {slowest.TotalMilliseconds:F0} ms");
            Log(restored ? "Đã trả về trạng thái ban đầu." : "CHƯA trả về được trạng thái ban đầu, hãy kiểm tra trong Settings.");
        }
        return passed == Switches && restored;
    }

    void Log(string line)
    {
        Console.WriteLine(line);
        _lines.Add(line);
    }
}
