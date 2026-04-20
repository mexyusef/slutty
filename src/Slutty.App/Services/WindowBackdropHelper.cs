using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Slutty.App.Services;

internal static class WindowBackdropHelper
{
    public static void ApplyAcrylic(Window window)
    {
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        ApplySystemBackdrop(hwnd);
        ApplyAccent(hwnd);
    }

    private static void ApplySystemBackdrop(IntPtr hwnd)
    {
        const int dwmWindowAttributeSystemBackdropType = 38;
        const int dwmWindowAttributeUseImmersiveDarkMode = 20;
        const int dwmWindowAttributeCornerPreference = 33;
        const int micaAltBackdrop = 4;
        const int roundedCorners = 2;
        const int useLightMode = 0;
        var backdropType = micaAltBackdrop;
        var cornerPreference = roundedCorners;
        var lightMode = useLightMode;

        DwmSetWindowAttribute(hwnd, dwmWindowAttributeUseImmersiveDarkMode, ref lightMode, sizeof(int));
        DwmSetWindowAttribute(hwnd, dwmWindowAttributeCornerPreference, ref cornerPreference, sizeof(int));
        DwmSetWindowAttribute(hwnd, dwmWindowAttributeSystemBackdropType, ref backdropType, sizeof(int));
    }

    private static void ApplyAccent(IntPtr hwnd)
    {
        var accent = new AccentPolicy
        {
            AccentState = 4,
            AccentFlags = 2,
            GradientColor = unchecked((int)0xD8E3F4FA)
        };

        var accentStructSize = Marshal.SizeOf<AccentPolicy>();
        var accentPtr = Marshal.AllocHGlobal(accentStructSize);

        try
        {
            Marshal.StructureToPtr(accent, accentPtr, false);

            var data = new WindowCompositionAttributeData
            {
                Attribute = 19,
                SizeOfData = accentStructSize,
                Data = accentPtr
            };

            SetWindowCompositionAttribute(hwnd, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(accentPtr);
        }
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }
}
