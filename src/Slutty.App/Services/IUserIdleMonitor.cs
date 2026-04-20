using System;

namespace Slutty.App.Services;

public interface IUserIdleMonitor : IDisposable
{
    event EventHandler? UserBecameIdle;

    void Start();
}
