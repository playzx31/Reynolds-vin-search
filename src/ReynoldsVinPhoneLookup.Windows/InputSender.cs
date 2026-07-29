using static ReynoldsVinPhoneLookup.Windows.Win32Interop;

namespace ReynoldsVinPhoneLookup.Windows;

/// <summary>
/// Sends keyboard and mouse input via SendInput. Never touches the clipboard for reading
/// Reynolds data; VINs are typed character-by-character as Unicode input, which works
/// regardless of keyboard layout and doesn't require clipboard access either.
/// </summary>
internal static class InputSender
{
    public static void ClickAt(int screenX, int screenY)
    {
        SetCursorPos(screenX, screenY);

        var down = new INPUT { type = INPUT_MOUSE, U = new InputUnion { mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTDOWN } } };
        var up = new INPUT { type = INPUT_MOUSE, U = new InputUnion { mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTUP } } };
        SendInput(2, new[] { down, up }, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }

    public static void SendCtrlA()
    {
        SendKeyCombo(VK_CONTROL, VK_A);
    }

    public static void SendBackspace() => SendKey(VK_BACK);

    public static void SendEnter() => SendKey(VK_RETURN);

    public static void SendEscape() => SendKey(VK_ESCAPE);

    public static void SendTab() => SendKey(VK_TAB);

    /// <summary>Sends a key by name: ENTER, ESCAPE, TAB, BACKSPACE, or F1-F12. Used for the configurable return-to-search action.</summary>
    public static bool TrySendNamedKey(string keyName)
    {
        var normalized = keyName.Trim().ToUpperInvariant();

        if (normalized.Length >= 2 && normalized[0] == 'F' && int.TryParse(normalized[1..], out var fNumber) && fNumber is >= 1 and <= 12)
        {
            SendKey((ushort)(VK_F1 + (fNumber - 1)));
            return true;
        }

        switch (normalized)
        {
            case "ENTER":
            case "RETURN":
                SendEnter();
                return true;
            case "ESCAPE":
            case "ESC":
                SendEscape();
                return true;
            case "TAB":
                SendTab();
                return true;
            case "BACKSPACE":
                SendBackspace();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Types text as Unicode input, one character at a time (no clipboard involved).</summary>
    public static void TypeText(string text)
    {
        foreach (var c in text)
        {
            var down = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE } } };
            var up = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP } } };
            SendInput(2, new[] { down, up }, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
        }
    }

    private static void SendKey(ushort vk)
    {
        var down = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk } } };
        var up = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYEVENTF_KEYUP } } };
        SendInput(2, new[] { down, up }, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }

    private static void SendKeyCombo(ushort modifierVk, ushort vk)
    {
        var modDown = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = modifierVk } } };
        var keyDown = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk } } };
        var keyUp = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYEVENTF_KEYUP } } };
        var modUp = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = modifierVk, dwFlags = KEYEVENTF_KEYUP } } };
        SendInput(4, new[] { modDown, keyDown, keyUp, modUp }, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }
}
