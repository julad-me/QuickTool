using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Media;

namespace QuickTool;

/// <summary>Tạo lối tắt ngoài desktop để chạy một cài đặt hoặc một logic. Lối tắt này cũng kéo được vào taskbar.</summary>
static class DesktopShortcut
{
    /// <param name="iconFolder">Nơi giữ file biểu tượng. Lối tắt trỏ tới đó nên không được xóa.</param>
    /// <returns>Đường dẫn của lối tắt vừa tạo.</returns>
    public static string Create(string id, string name, string glyph, string iconFolder)
    {
        Directory.CreateDirectory(iconFolder);
        var icon = Path.Combine(iconFolder, FileName(id) + ".ico");
        Icon.SaveFile(icon, glyph, Colors.White, Color.FromRgb(0x00, 0x5F, 0xB8));

        var link = (IShellLink)new ShellLink();
        link.SetPath(Environment.ProcessPath!);
        link.SetArguments($"{StartOptions.RunArgument} \"{id}\"");
        link.SetDescription(DescriptionOf(name));
        link.SetIconLocation(icon, 0);
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), FileName(name) + ".lnk");
        ((IPersistFile)link).Save(path, true);
        return path;
    }

    /// <summary>Cho các lối tắt của app khi còn mang tên cũ trỏ sang file này, kể cả những cái đã kéo vào taskbar.</summary>
    public static void TakeOver(string oldExe, string oldFolder, string folder)
    {
        const int readOnly = 0;
        var pinned = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        string[] places = [Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), pinned];
        foreach (var path in places.Where(Directory.Exists).SelectMany(p => Directory.GetFiles(p, "*.lnk")))
        {
            try
            {
                var link = (IShellLink)new ShellLink();
                ((IPersistFile)link).Load(path, readOnly);
                var text = new StringBuilder(1024);
                link.GetPath(text, text.Capacity, 0, 0);
                if (!Path.GetFileName(text.ToString()).Equals(oldExe, StringComparison.OrdinalIgnoreCase)) continue;

                link.SetPath(Environment.ProcessPath!);
                link.SetDescription(DescriptionOf(Path.GetFileNameWithoutExtension(path)));
                link.GetIconLocation(text, text.Capacity, out var index);
                link.SetIconLocation(text.Replace(oldFolder, folder).ToString(), index);
                ((IPersistFile)link).Save(path, true);
            }
            catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException) { } // Một lối tắt hỏng không được cản app mở lên.
        }
    }

    static string DescriptionOf(string name) => $"QuickTool: {name}";

    static string FileName(string text) => string.Join('-', text.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim(' ', '.');

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink;

    // Những hàm không dùng vẫn được khai báo để giữ đúng vị trí trong bảng hàm.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, nint details, uint flags);
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory();
        void SetWorkingDirectory();
        void GetArguments();
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey();
        void SetHotkey();
        void GetShowCmd();
        void SetShowCmd();
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
