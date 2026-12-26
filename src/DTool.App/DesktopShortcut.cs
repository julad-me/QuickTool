using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows.Media;

namespace DTool;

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
        link.SetDescription($"DTool: {name}");
        link.SetIconLocation(icon, 0);
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), FileName(name) + ".lnk");
        ((IPersistFile)link).Save(path, true);
        return path;
    }

    static string FileName(string text) => string.Join('-', text.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim(' ', '.');

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink;

    // Những hàm không dùng vẫn được khai báo để giữ đúng vị trí trong bảng hàm.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLink
    {
        void GetPath();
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
        void GetIconLocation();
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
