using System;
using System.Windows;
using System.Windows.Threading;
using Slutty.App.Models;
using Slutty.App.ViewModels;
using Slutty.App.Views;

namespace Slutty.App.Services;

public sealed class OverlayWindowManager : IDisposable
{
    private readonly OverlayWindowViewModel _viewModel = new();
    private readonly DispatcherTimer _animationTimer;
    private OverlayWindow? _overlayWindow;
    private double _targetBubbleLeft = 96;
    private double _targetBubbleTop = 96;
    private double _targetCompanionLeft = 66;
    private double _targetCompanionTop = 96;
    private double _targetCompanionScale = 1.0;
    private DateTimeOffset? _returnToIdleAt;

    public bool IsVisible => _overlayWindow is not null;

    public OverlayWindowManager()
    {
        _animationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _animationTimer.Tick += OnAnimationTick;
    }

    public void Show()
    {
        if (_overlayWindow is not null)
        {
            return;
        }

        _overlayWindow = new OverlayWindow
        {
            DataContext = _viewModel
        };
        _overlayWindow.Show();
        if (!_animationTimer.IsEnabled)
        {
            _animationTimer.Start();
        }
    }

    public void UpdateCompanionState(CompanionVoiceState voiceState, string bubbleText)
    {
        _viewModel.StatusText = voiceState.ToString().ToLowerInvariant();
        _viewModel.BubbleText = bubbleText;
    }

    public void UpdateAudioLevel(float level)
    {
        _targetCompanionScale = 1.0 + Math.Clamp(level, 0f, 1f) * 0.85;
    }

    public void UpdatePointHint(PointHint? pointHint)
    {
        _viewModel.PointHintText = pointHint is null
            ? "no point target"
            : $"point target: {pointHint.Label} at {pointHint.X:0},{pointHint.Y:0} on {pointHint.ScreenName}";

        if (pointHint is null)
        {
            _viewModel.IsTargetVisible = false;
            _targetBubbleLeft = 96;
            _targetBubbleTop = 96;
            _targetCompanionLeft = 66;
            _targetCompanionTop = 96;
            _targetCompanionScale = 1.0;
            _returnToIdleAt = null;
            return;
        }

        var virtualScreenLeft = SystemParameters.VirtualScreenLeft;
        var virtualScreenTop = SystemParameters.VirtualScreenTop;
        var normalizedX = pointHint.SourceWidth <= 0 ? 0.5 : Math.Clamp(pointHint.X / pointHint.SourceWidth, 0.0, 1.0);
        var normalizedY = pointHint.SourceHeight <= 0 ? 0.5 : Math.Clamp(pointHint.Y / pointHint.SourceHeight, 0.0, 1.0);

        var targetGlobalLeft = pointHint.WindowLeft + (normalizedX * pointHint.SourceWidth);
        var targetGlobalTop = pointHint.WindowTop + (normalizedY * pointHint.SourceHeight);
        var targetLeft = (targetGlobalLeft - virtualScreenLeft) - 18;
        var targetTop = (targetGlobalTop - virtualScreenTop) - 18;

        _viewModel.TargetLeft = targetLeft;
        _viewModel.TargetTop = targetTop;
        _targetCompanionLeft = Math.Max(16, targetLeft - 28);
        _targetCompanionTop = Math.Max(16, targetTop - 6);
        _targetBubbleLeft = Math.Max(24, _targetCompanionLeft + 30);
        _targetBubbleTop = Math.Max(24, _targetCompanionTop - 12);
        _viewModel.IsTargetVisible = true;
        _returnToIdleAt = DateTimeOffset.Now.AddSeconds(2.5);
        if (!_animationTimer.IsEnabled)
        {
            _animationTimer.Start();
        }
    }

    public void Hide()
    {
        if (_overlayWindow is null)
        {
            return;
        }

        _overlayWindow.Close();
        _overlayWindow = null;
        _animationTimer.Stop();
    }

    public void Dispose()
    {
        _animationTimer.Tick -= OnAnimationTick;
        Hide();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (_returnToIdleAt.HasValue && DateTimeOffset.Now >= _returnToIdleAt.Value)
        {
            _targetBubbleLeft = 96;
            _targetBubbleTop = 96;
            _targetCompanionLeft = 66;
            _targetCompanionTop = 96;
            _targetCompanionScale = 1.0;
            _viewModel.IsTargetVisible = false;
            _returnToIdleAt = null;
        }

        _viewModel.CompanionLeft = Lerp(_viewModel.CompanionLeft, _targetCompanionLeft, 0.18);
        _viewModel.CompanionTop = Lerp(_viewModel.CompanionTop, _targetCompanionTop, 0.18);
        _viewModel.BubbleLeft = Lerp(_viewModel.BubbleLeft, _targetBubbleLeft, 0.18);
        _viewModel.BubbleTop = Lerp(_viewModel.BubbleTop, _targetBubbleTop, 0.18);
        _viewModel.CompanionScale = Lerp(_viewModel.CompanionScale, _targetCompanionScale, 0.22);
    }

    private static double Lerp(double current, double target, double factor)
    {
        return current + ((target - current) * factor);
    }
}
