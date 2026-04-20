using System;
using System.Drawing;
using System.IO;
using System.Windows;
using Forms = System.Windows.Forms;

namespace Slutty.App.Services;

public sealed class TrayIconManager : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Window _mainWindow;
    private bool _allowClose;

    public TrayIconManager(Window mainWindow)
    {
        _mainWindow = mainWindow;
        _mainWindow.Closing += OnMainWindowClosing;
        _mainWindow.StateChanged += OnMainWindowStateChanged;

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "slutty",
            Visible = true,
            Icon = ResolveTrayIcon(),
            ContextMenuStrip = BuildMenu()
        };
        _notifyIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    public void ShowBalloon(string title, string text)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = text;
        _notifyIcon.ShowBalloonTip(2500);
    }

    public void ExitApplication()
    {
        _allowClose = true;
        _notifyIcon.Visible = false;
        _mainWindow.Close();
        System.Windows.Application.Current.Shutdown();
    }

    private Forms.ContextMenuStrip BuildMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show slutty", null, (_, _) => ShowMainWindow());
        menu.Items.Add("Hide window", null, (_, _) => HideMainWindow());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());
        return menu;
    }

    private static Icon ResolveTrayIcon()
    {
        var executablePath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(executablePath) && File.Exists(executablePath))
        {
            return Icon.ExtractAssociatedIcon(executablePath) ?? SystemIcons.Application;
        }

        return SystemIcons.Application;
    }

    private void OnMainWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        HideMainWindow();
    }

    private void OnMainWindowStateChanged(object? sender, EventArgs e)
    {
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            HideMainWindow();
        }
    }

    private void ShowMainWindow()
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void HideMainWindow()
    {
        _mainWindow.Hide();
    }

    public void Dispose()
    {
        _mainWindow.Closing -= OnMainWindowClosing;
        _mainWindow.StateChanged -= OnMainWindowStateChanged;
        _notifyIcon.Dispose();
    }
}
