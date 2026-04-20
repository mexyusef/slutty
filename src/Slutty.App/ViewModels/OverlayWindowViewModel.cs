using Slutty.App.Infrastructure;

namespace Slutty.App.ViewModels;

public sealed class OverlayWindowViewModel : BindableBase
{
    private string _companionLabel = "slutty";
    private string _bubbleText = "overlay scaffold";
    private string _statusText = "idle";
    private string _pointHintText = "no point target";
    private double _bubbleLeft = 96;
    private double _bubbleTop = 96;
    private double _companionLeft = 66;
    private double _companionTop = 96;
    private double _companionScale = 1;
    private double _targetLeft = 0;
    private double _targetTop = 0;
    private bool _isTargetVisible;

    public string CompanionLabel
    {
        get => _companionLabel;
        set => SetProperty(ref _companionLabel, value);
    }

    public string BubbleText
    {
        get => _bubbleText;
        set => SetProperty(ref _bubbleText, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string PointHintText
    {
        get => _pointHintText;
        set => SetProperty(ref _pointHintText, value);
    }

    public double BubbleLeft
    {
        get => _bubbleLeft;
        set => SetProperty(ref _bubbleLeft, value);
    }

    public double BubbleTop
    {
        get => _bubbleTop;
        set => SetProperty(ref _bubbleTop, value);
    }

    public double CompanionLeft
    {
        get => _companionLeft;
        set => SetProperty(ref _companionLeft, value);
    }

    public double CompanionTop
    {
        get => _companionTop;
        set => SetProperty(ref _companionTop, value);
    }

    public double CompanionScale
    {
        get => _companionScale;
        set => SetProperty(ref _companionScale, value);
    }

    public double TargetLeft
    {
        get => _targetLeft;
        set => SetProperty(ref _targetLeft, value);
    }

    public double TargetTop
    {
        get => _targetTop;
        set => SetProperty(ref _targetTop, value);
    }

    public bool IsTargetVisible
    {
        get => _isTargetVisible;
        set => SetProperty(ref _isTargetVisible, value);
    }
}
