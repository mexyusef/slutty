using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Slutty.App.Services;

public sealed class WindowsGlobalHotkeyMonitor : IHotkeyMonitor
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int VkLControl = 0xA2;
    private const int VkRControl = 0xA3;
    private const int VkLMenu = 0xA4;
    private const int VkRMenu = 0xA5;

    private readonly LowLevelKeyboardProc _hookCallback;
    private IntPtr _hookHandle;
    private bool _isPushToTalkCurrentlyPressed;
    private bool _isDisposed;

    public WindowsGlobalHotkeyMonitor()
    {
        _hookCallback = HookCallback;
    }

    public event EventHandler? PushToTalkPressed;

    public event EventHandler? PushToTalkReleased;

    public void Start()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            return;
        }

        _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookCallback, GetModuleHandle(null), 0);
        if (_hookHandle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to install the global push-to-talk keyboard hook.");
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }

        _isDisposed = true;
        GC.SuppressFinalize(this);
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var keyboardMessage = wParam.ToInt32();
            var hookStruct = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);

            if (IsTrackedKey(hookStruct.VirtualKeyCode))
            {
                UpdatePushToTalkState(keyboardMessage);
            }
        }

        return CallNextHookEx(_hookHandle, code, wParam, lParam);
    }

    private void UpdatePushToTalkState(int keyboardMessage)
    {
        if (keyboardMessage is not (WmKeyDown or WmKeyUp or WmSysKeyDown or WmSysKeyUp))
        {
            return;
        }

        var isCtrlPressed = IsVirtualKeyPressed(VkLControl) || IsVirtualKeyPressed(VkRControl);
        var isAltPressed = IsVirtualKeyPressed(VkLMenu) || IsVirtualKeyPressed(VkRMenu);
        var isPushToTalkPressed = isCtrlPressed && isAltPressed;

        if (isPushToTalkPressed && !_isPushToTalkCurrentlyPressed)
        {
            _isPushToTalkCurrentlyPressed = true;
            PushToTalkPressed?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!isPushToTalkPressed && _isPushToTalkCurrentlyPressed)
        {
            _isPushToTalkCurrentlyPressed = false;
            PushToTalkReleased?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool IsTrackedKey(uint virtualKeyCode)
    {
        return virtualKeyCode is VkLControl or VkRControl or VkLMenu or VkRMenu;
    }

    private static bool IsVirtualKeyPressed(int virtualKeyCode)
    {
        return (GetAsyncKeyState(virtualKeyCode) & 0x8000) != 0;
    }

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hmod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
