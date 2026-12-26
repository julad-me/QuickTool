using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickTool;

/// <summary>Một biểu tượng trong font của Windows, hoặc vài chữ in đậm như "HDR".</summary>
public sealed class Icon : TextBlock
{
    static readonly FontFamily Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets"), Letters = new("Segoe UI Variable Text, Segoe UI");

    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(Icon), new PropertyMetadata("", (d, _) => ((Icon)d).Update()));

    public static readonly DependencyProperty SizeProperty =
        DependencyProperty.Register(nameof(Size), typeof(double), typeof(Icon), new PropertyMetadata(16.0, (d, _) => ((Icon)d).Update()));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }

    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    public Icon()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
    }

    /// <summary>Tên của nút đã nói đủ, trình đọc màn hình không cần đọc ký tự lạ này.</summary>
    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    void Update()
    {
        Text = Glyph;
        var letters = IsLetters(Glyph);
        FontFamily = letters ? Letters : Symbols;
        FontWeight = letters ? FontWeights.Bold : FontWeights.Normal;
        FontSize = letters ? Size * 0.8 : Size;
    }

    static bool IsLetters(string glyph) => glyph.Length > 0 && glyph[0] < 0xE000;

    /// <summary>Vẽ biểu tượng ra ảnh vuông.</summary>
    /// <param name="plate">Màu của ô bo góc phía sau, hoặc null để nền trong suốt.</param>
    public static BitmapSource Draw(string glyph, int size, Color color, Color? plate = null)
    {
        var visual = new DrawingVisual();
        TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Grayscale);
        using (var context = visual.RenderOpen())
        {
            if (plate is { } back) context.DrawRoundedRectangle(new SolidColorBrush(back), null, new Rect(0, 0, size, size), size * 0.22, size * 0.22);
            var letters = IsLetters(glyph);
            var typeface = new Typeface(letters ? Letters : Symbols, FontStyles.Normal, letters ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
            var height = size * (letters ? 0.46 : 1.0) * (plate is null ? 1 : letters ? 0.8 : 0.58);
            var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, height, new SolidColorBrush(color), 1);
            context.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
        }
        var image = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        return image;
    }

    /// <summary>Tạo HICON từ ảnh. Nơi gọi phải hủy nó bằng DestroyIcon.</summary>
    public static nint ToHandle(BitmapSource image)
    {
        const uint iconVersion = 0x00030000;
        var bytes = ToPng(image);
        return CreateIconFromResourceEx(bytes, (uint)bytes.Length, true, iconVersion, image.PixelWidth, image.PixelHeight, 0);
    }

    /// <summary>Ghi file .ico có nhiều cỡ, dùng cho lối tắt ngoài desktop.</summary>
    public static void SaveFile(string path, string glyph, Color color, Color plate)
    {
        int[] sizes = [16, 24, 32, 48, 64, 256];
        var images = sizes.Select(size => ToPng(Draw(glyph, size, color, plate))).ToList();
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0);
        writer.Write((ushort)1); // Loại file: biểu tượng.
        writer.Write((ushort)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            writer.Write((byte)sizes[i]); // 256 được ghi là 0, đúng quy ước của định dạng này.
            writer.Write((byte)sizes[i]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) writer.Write(image);
    }

    static byte[] ToPng(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern nint CreateIconFromResourceEx(byte[] bytes, uint size, bool icon, uint version, int width, int height, uint flags);
}
