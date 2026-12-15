using System.Runtime.InteropServices;
using UBM.Core.Vision;

namespace UBM.Windows;

/// <summary>Capture GDI (BitBlt) de la fenêtre Roblox ou de l'écran principal. NON TESTÉE (Windows uniquement).</summary>
public sealed class ScreenCapture : IFrameSource
{
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount; public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string title);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint rop);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);

    public string WindowTitle { get; set; } = "Roblox";

    public Frame? Capture()
    {
        var hwnd = FindWindow(null, WindowTitle); int w, h;
        if (hwnd != IntPtr.Zero && GetClientRect(hwnd, out var r)) { w = r.Right - r.Left; h = r.Bottom - r.Top; } else { hwnd = IntPtr.Zero; w = GetSystemMetrics(0); h = GetSystemMetrics(1); }
        if (w <= 0 || h <= 0) return null;
        IntPtr src = GetDC(hwnd), mem = CreateCompatibleDC(src), bmp = CreateCompatibleBitmap(src, w, h), old = SelectObject(mem, bmp);
        try
        {
            if (!BitBlt(mem, 0, 0, w, h, src, 0, 0, 0x00CC0020 /*SRCCOPY*/)) return null;
            var bi = new BITMAPINFOHEADER { biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
            var data = new byte[w * h * 4];
            return GetDIBits(mem, bmp, 0, (uint)h, data, ref bi, 0) == 0 ? null : new Frame(w, h, data, DateTime.UtcNow);
        }
        finally { SelectObject(mem, old); DeleteObject(bmp); DeleteDC(mem); ReleaseDC(hwnd, src); }
    }
}
