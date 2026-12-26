using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;

namespace QuickTool;

enum SendResult { Done, Replaced, NoAnswer }

/// <summary>Chỉ để một bản QuickTool chạy. Bản mở sau gửi lệnh cho bản đang chạy, hoặc thay thế nó nếu khác phiên bản.</summary>
sealed class OneInstance(string name) : IDisposable
{
    public const string ShowCommand = "show", RunCommand = "run ";
    const string Accepted = "ok", Leaving = "bye";

    static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    static readonly string Version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    readonly string _pipeName = $"{name}.{Process.GetCurrentProcess().SessionId}";
    readonly Mutex _mutex = new(false, @"Local\" + name);

    /// <summary>Trả về true nếu chưa có bản nào chạy.</summary>
    public bool Claim() => Take(TimeSpan.Zero);

    bool Take(TimeSpan timeout)
    {
        try { return _mutex.WaitOne(timeout); }
        catch (AbandonedMutexException) { return true; } // Bản trước bị tắt đột ngột.
    }

    public SendResult Send(string command)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(Patience);
            // Người dùng vừa bấm vào bản này, nên Windows chỉ cho nó đưa cửa sổ lên trước. Nhường quyền đó cho bản đang chạy.
            AllowSetForegroundWindow(-1);
            using var reader = new StreamReader(pipe, leaveOpen: true);
            using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            writer.WriteLine($"{Version}\t{command}");
            if (reader.ReadLine() is not Leaving) return SendResult.Done;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { return SendResult.NoAnswer; }
        return Take(Patience) ? SendResult.Replaced : SendResult.NoAnswer;
    }

    /// <summary>Nhận lệnh từ các bản mở sau. <paramref name="handle"/> và <paramref name="leave"/> được gọi ở luồng nền.</summary>
    public async void Listen(Action<string> handle, Action leave)
    {
        while (true)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync().ConfigureAwait(false);
                using var reader = new StreamReader(pipe, leaveOpen: true);
                await using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
                if ((await reader.ReadLineAsync().ConfigureAwait(false))?.Split('\t', 2) is not [var version, var command]) continue;

                var stay = version == Version;
                await writer.WriteLineAsync(stay ? Accepted : Leaving).ConfigureAwait(false);
                if (!stay)
                {
                    leave();
                    return;
                }
                handle(command);
            }
            catch (IOException) { } // Bản kia thoát giữa chừng, chờ lần sau.
        }
    }

    /// <summary>Phải gọi ở luồng đã gọi <see cref="Claim"/>.</summary>
    public void Dispose()
    {
        try { _mutex.ReleaseMutex(); }
        catch (ApplicationException) { } // Bản này chưa từng giữ mutex.
        _mutex.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int process);
}
