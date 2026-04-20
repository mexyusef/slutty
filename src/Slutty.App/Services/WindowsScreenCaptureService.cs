using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class WindowsScreenCaptureService : IScreenCaptureService
{
    public string CaptureMode => "Foreground window region capture";

    public string DescribeCurrentStrategy()
    {
        return "Capture the active window bounds from the desktop compositor first. This is the fastest validation path before a fuller Windows Graphics Capture port.";
    }

    public ScreenCaptureResult CaptureForegroundWindow()
    {
        var windowHandle = GetForegroundWindow();
        if (windowHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException("No foreground window is available for capture.");
        }

        if (!GetWindowRect(windowHandle, out var windowRect))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to read the foreground window bounds.");
        }

        var width = Math.Max(1, windowRect.Right - windowRect.Left);
        var height = Math.Max(1, windowRect.Bottom - windowRect.Top);
        var filePath = Path.Combine(Path.GetTempPath(), $"slutty-capture-{DateTime.UtcNow:yyyyMMddHHmmssfff}.png");

        using var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(windowRect.Left, windowRect.Top, 0, 0, new Size(width, height));
        }

        bitmap.Save(filePath, ImageFormat.Png);

        return new ScreenCaptureResult
        {
            WindowTitle = ReadWindowTitle(windowHandle),
            FilePath = filePath,
            WindowLeft = windowRect.Left,
            WindowTop = windowRect.Top,
            Width = width,
            Height = height
        };
    }

    public ScreenCaptureResult CaptureRegion(Rectangle region, string title)
    {
        var width = Math.Max(1, region.Width);
        var height = Math.Max(1, region.Height);
        var filePath = Path.Combine(Path.GetTempPath(), $"slutty-region-{DateTime.UtcNow:yyyyMMddHHmmssfff}.png");

        using var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(region.Left, region.Top, 0, 0, new Size(width, height));
        }

        bitmap.Save(filePath, ImageFormat.Png);

        return new ScreenCaptureResult
        {
            WindowTitle = title,
            FilePath = filePath,
            WindowLeft = region.Left,
            WindowTop = region.Top,
            Width = width,
            Height = height
        };
    }

    private static string ReadWindowTitle(IntPtr windowHandle)
    {
        var titleBuilder = new StringBuilder(512);
        _ = GetWindowText(windowHandle, titleBuilder, titleBuilder.Capacity);
        var title = titleBuilder.ToString().Trim();
        return string.IsNullOrWhiteSpace(title) ? "Untitled foreground window" : title;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
}
