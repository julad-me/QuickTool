using System.Text;
using DTool;

Console.OutputEncoding = Encoding.UTF8;
if (!Console.IsInputRedirected) Console.InputEncoding = Encoding.Unicode; // Để gõ được tên thiết bị có dấu.

const string Usage = """
    dtool-probe                    mở menu
    dtool-probe status                   xem màn hình và đầu ra âm thanh
    dtool-probe hdr on|off|toggle [số]   đổi HDR; cần số khi có nhiều màn hình HDR
    dtool-probe audio <tên hoặc số>      chuyển đầu ra âm thanh, ví dụ: dtool-probe audio headphone
    dtool-probe test                     đổi qua lại 20 lần rồi trả về như cũ
    """;

var hdrTimeout = TimeSpan.FromSeconds(10);
var audioTimeout = TimeSpan.FromSeconds(3);

if (args.Length == 0) return Menu();
return Guard(() => Execute(args));

int Execute(string[] command)
{
    switch (command[0].ToLowerInvariant(), command.Length)
    {
        case ("status", 1): return Status();
        case ("hdr", 2 or 3): return Hdr(command[1].ToLowerInvariant(), command.ElementAtOrDefault(2));
        case ("audio", >= 2): return Audio(string.Join(' ', command[1..]));
        case ("test", 1): return Test();
        default:
            Console.WriteLine(Usage);
            return 2;
    }
}

int Status()
{
    Console.WriteLine("Màn hình:");
    // Hai phần đọc độc lập, để lỗi ở phần này không che mất phần kia.
    var code = Guard(() =>
    {
        var displays = Displays.List();
        for (var i = 0; i < displays.Count; i++)
            Console.WriteLine($"  {i + 1}. {displays[i].Name}: {displays[i].HdrText}");
        return 0;
    });
    Console.WriteLine("Đầu ra âm thanh:");
    return code | Guard(() =>
    {
        var outputs = AudioOutputs.List();
        for (var i = 0; i < outputs.Count; i++)
            Console.WriteLine($"  {i + 1}. {outputs[i].Name}{(outputs[i].IsDefault ? " (đang dùng)" : "")}");
        if (outputs.Count == 0) Console.WriteLine("  (không có)");
        return 0;
    });
}

int Hdr(string action, string? number)
{
    if (action is not ("on" or "off" or "toggle")) throw new UserError($"Không hiểu \"{action}\". Dùng on, off hoặc toggle.");

    var displays = Displays.List();
    DisplayTarget display;
    if (number is not null)
    {
        if (!int.TryParse(number, out var n) || n < 1 || n > displays.Count) throw new UserError($"Không có màn hình số {number}. Chạy \"dtool-probe status\" để xem số.");
        display = displays[n - 1];
        if (!display.HdrSupported) throw new UserError($"{display.Name}: {display.HdrText}");
    }
    else
    {
        var capable = displays.Where(d => d.HdrSupported).ToList();
        display = capable.Count switch
        {
            0 => throw new UserError("Không có màn hình nào hỗ trợ HDR."),
            1 => capable[0],
            _ => throw new UserError("Có nhiều màn hình HDR, hãy thêm số. Chạy \"dtool-probe status\" để xem số."),
        };
    }

    var on = action == "toggle" ? !display.HdrOn : action == "on";
    if (!Displays.SetHdr(display, on, hdrTimeout)) throw new UserError($"Đã gửi lệnh nhưng HDR trên {display.Name} không đổi.");
    Console.WriteLine($"{display.Name}: HDR đã {(on ? "bật" : "tắt")}");
    return 0;
}

int Audio(string query)
{
    var outputs = AudioOutputs.List();
    AudioOutput output;
    if (int.TryParse(query, out var n) && n >= 1 && n <= outputs.Count)
    {
        output = outputs[n - 1];
    }
    else
    {
        var matches = outputs.Where(o => o.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        output = matches.Count switch
        {
            0 => throw new UserError($"Không thấy đầu ra nào có tên chứa \"{query}\". Thiết bị có thể chưa được cắm."),
            1 => matches[0],
            _ => throw new UserError($"\"{query}\" khớp với nhiều đầu ra: {string.Join("; ", matches.Select(m => m.Name))}"),
        };
    }

    if (!AudioOutputs.SetDefault(output.Id, audioTimeout)) throw new UserError($"Đã gửi lệnh nhưng Windows không chuyển sang {output.Name}.");
    Console.WriteLine($"Âm thanh đã chuyển sang {output.Name}");
    return 0;
}

int Test() => new SelfTest().Run(Path.Combine(AppContext.BaseDirectory, "dtool-ketqua.txt")) ? 0 : 1;

int Menu()
{
    while (true)
    {
        Console.WriteLine();
        Status();
        Console.WriteLine("""

            h [số]   bật/tắt HDR
            a <số>   chuyển đầu ra âm thanh
            t        thử 20 lần (màn hình sẽ chớp nhiều lần trong khoảng 1-2 phút, Ctrl+C để dừng)
            q        thoát
            """);
        Console.Write("> ");
        var line = Console.ReadLine();
        if (line is null) return 0;
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (words)
        {
            case ["q"]: return 0;
            case ["h"]: Guard(() => Hdr("toggle", null)); break;
            case ["h", var number]: Guard(() => Hdr("toggle", number)); break;
            case ["a", .. { Length: > 0 } name]: Guard(() => Audio(string.Join(' ', name))); break;
            case ["t"]: Guard(Test); break;
            case []: break;
            default: Console.WriteLine("Không hiểu lệnh này."); break;
        }
    }
}

static int Guard(Func<int> run)
{
    try { return run(); }
    catch (Exception e)
    {
        Console.WriteLine($"Lỗi: {e.Message}");
        return 1;
    }
}

sealed class UserError(string message) : Exception(message);
