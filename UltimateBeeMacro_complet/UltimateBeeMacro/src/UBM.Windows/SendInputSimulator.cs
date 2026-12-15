using System.Runtime.InteropServices;
using UBM.Core.Input;

namespace UBM.Windows;

/// <summary>
/// Simulation d'entrées via l'API Windows SendInput (entrées système normales, aucune injection dans le jeu).
/// NON TESTÉE : ce fichier compile mais n'a pas pu être exécuté (environnement Linux). À valider sur Windows.
/// </summary>
public sealed class SendInputSimulator : IInputSimulator
{
    private readonly HashSet<ushort> _keys = new();
    private readonly HashSet<MouseButton> _buttons = new();
    private readonly object _lock = new();

    private const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x2, KEYEVENTF_SCANCODE = 0x8;
    private const uint MOUSEEVENTF_MOVE = 0x1, LDOWN = 0x2, LUP = 0x4, RDOWN = 0x8, RUP = 0x10, MDOWN = 0x20, MUP = 0x40;

    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public InputUnion u; }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint mapType);

    private static ushort Vk(string key) => key.ToLowerInvariant() switch
    {
        "space" => 0x20, "shift" => 0x10, "ctrl" => 0x11, "esc" => 0x1B, "enter" => 0x0D, "," => 0xBC, "." => 0xBE,
        var s when s.Length == 1 && char.IsLetterOrDigit(s[0]) => char.ToUpperInvariant(s[0]),
        _ => throw new ArgumentException($"Touche inconnue : {key}")
    };

    private static void Send(INPUT i) => SendInput(1, new[] { i }, Marshal.SizeOf<INPUT>());

    private void Key(ushort vk, bool up)
    {
        var scan = (ushort)MapVirtualKey(vk, 0);
        Send(new INPUT { type = INPUT_KEYBOARD, u = new InputUnion { ki = new KEYBDINPUT { wVk = 0, wScan = scan, dwFlags = KEYEVENTF_SCANCODE | (up ? KEYEVENTF_KEYUP : 0) } } });
    }

    public void KeyDown(string key) { var vk = Vk(key); lock (_lock) { _keys.Add(vk); Key(vk, false); } }
    public void KeyUp(string key) { var vk = Vk(key); lock (_lock) { _keys.Remove(vk); Key(vk, true); } }

    private static void Mouse(uint flags, int dx = 0, int dy = 0) =>
        Send(new INPUT { type = INPUT_MOUSE, u = new InputUnion { mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = flags } } });

    public void MouseDown(MouseButton b) { lock (_lock) { _buttons.Add(b); Mouse(b == MouseButton.Left ? LDOWN : b == MouseButton.Right ? RDOWN : MDOWN); } }
    public void MouseUp(MouseButton b) { lock (_lock) { _buttons.Remove(b); Mouse(b == MouseButton.Left ? LUP : b == MouseButton.Right ? RUP : MUP); } }
    public void MouseMoveRelative(int dx, int dy) => Mouse(MOUSEEVENTF_MOVE, dx, dy);

    public void ReleaseAll()
    {
        lock (_lock)
        {
            foreach (var vk in _keys.ToList()) Key(vk, true);
            foreach (var b in _buttons.ToList()) Mouse(b == MouseButton.Left ? LUP : b == MouseButton.Right ? RUP : MUP);
            _keys.Clear(); _buttons.Clear();
        }
    }
}
