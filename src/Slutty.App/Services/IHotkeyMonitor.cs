using System;

namespace Slutty.App.Services;

public interface IHotkeyMonitor : IDisposable
{
    event EventHandler? PushToTalkPressed;
    event EventHandler? PushToTalkReleased;

    void Start();
}
