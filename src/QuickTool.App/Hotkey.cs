using System.Windows.Input;

namespace QuickTool;

/// <summary>Tổ hợp phím, ví dụ "Ctrl+Alt+H".</summary>
readonly record struct Hotkey(ModifierKeys Modifiers, Key Key)
{
    /// <summary>Những phím có tên trong WPF khác với chữ in trên bàn phím.</summary>
    static readonly (Key Key, string Text)[] SpecialNames =
    [
        (Key.OemTilde, "`"), (Key.OemMinus, "-"), (Key.OemPlus, "="), (Key.OemOpenBrackets, "["), (Key.OemCloseBrackets, "]"),
        (Key.OemPipe, "\\"), (Key.OemSemicolon, ";"), (Key.OemQuotes, "'"), (Key.OemComma, ","), (Key.OemPeriod, "."), (Key.OemQuestion, "/"),
        (Key.Prior, "PageUp"), (Key.Next, "PageDown"), (Key.Return, "Enter"), (Key.Back, "Backspace"), (Key.Snapshot, "PrtScr"),
        (Key.Capital, "CapsLock"), (Key.Scroll, "ScrollLock"),
        .. Enumerable.Range(0, 10).Select(n => (Key.D0 + n, n.ToString())),
        .. Enumerable.Range(0, 10).Select(n => (Key.NumPad0 + n, "Num" + n)),
    ];

    static readonly (ModifierKeys Modifier, string Text)[] ModifierNames =
        [(ModifierKeys.Windows, "Win"), (ModifierKeys.Control, "Ctrl"), (ModifierKeys.Alt, "Alt"), (ModifierKeys.Shift, "Shift")];

    /// <summary>Đủ để không chiếm mất phím gõ chữ: có Ctrl, Alt hoặc Win, hoặc là phím F13 trở lên.</summary>
    public bool IsUsable => Key != Key.None && !IsModifier(Key)
        && ((Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 || Key is >= Key.F13 and <= Key.F24);

    public uint VirtualKey => (uint)KeyInterop.VirtualKeyFromKey(Key);

    public static bool IsModifier(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System or Key.None;

    public static Hotkey? Parse(string text)
    {
        // Dấu cộng ở cuối là chính phím đó, nên không tách theo nó.
        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        var modifiers = ModifierKeys.None;
        foreach (var part in parts[..^1])
        {
            var known = ModifierNames.FirstOrDefault(m => m.Text == part);
            if (known.Text is null) return null;
            modifiers |= known.Modifier;
        }
        var special = SpecialNames.FirstOrDefault(s => s.Text == parts[^1]);
        if (special.Text is not null) return new Hotkey(modifiers, special.Key);
        return Enum.TryParse<Key>(parts[^1], out var key) ? new Hotkey(modifiers, key) : null;
    }

    public override string ToString()
    {
        var (modifiers, key) = this;
        var name = SpecialNames.FirstOrDefault(s => s.Key == key).Text ?? key.ToString();
        return string.Join('+', ModifierNames.Where(m => modifiers.HasFlag(m.Modifier)).Select(m => m.Text).Append(name));
    }
}
