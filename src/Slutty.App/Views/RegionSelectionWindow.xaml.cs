using System.Windows;
using System.Windows.Controls;
using WpfPoint = System.Windows.Point;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfMouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;
using WpfKey = System.Windows.Input.Key;
using DrawingRectangle = System.Drawing.Rectangle;

namespace Slutty.App.Views;

public partial class RegionSelectionWindow : Window
{
    private WpfPoint _startPoint;
    private bool _isSelecting;

    public RegionSelectionWindow()
    {
        InitializeComponent();
        KeyDown += OnKeyDown;
    }

    public DrawingRectangle? SelectedRegion { get; private set; }

    private void OnMouseLeftButtonDown(object sender, WpfMouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(this);
        _isSelecting = true;
        SelectionRectangle.Visibility = Visibility.Visible;
        Canvas.SetLeft(SelectionRectangle, _startPoint.X);
        Canvas.SetTop(SelectionRectangle, _startPoint.Y);
        SelectionRectangle.Width = 0;
        SelectionRectangle.Height = 0;
        CaptureMouse();
    }

    private void OnMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (!_isSelecting)
        {
            return;
        }

        var current = e.GetPosition(this);
        var left = Math.Min(current.X, _startPoint.X);
        var top = Math.Min(current.Y, _startPoint.Y);
        var width = Math.Abs(current.X - _startPoint.X);
        var height = Math.Abs(current.Y - _startPoint.Y);

        Canvas.SetLeft(SelectionRectangle, left);
        Canvas.SetTop(SelectionRectangle, top);
        SelectionRectangle.Width = width;
        SelectionRectangle.Height = height;
    }

    private void OnMouseLeftButtonUp(object sender, WpfMouseButtonEventArgs e)
    {
        if (!_isSelecting)
        {
            return;
        }

        _isSelecting = false;
        ReleaseMouseCapture();

        var current = e.GetPosition(this);
        var left = Math.Min(current.X, _startPoint.X) + SystemParameters.VirtualScreenLeft;
        var top = Math.Min(current.Y, _startPoint.Y) + SystemParameters.VirtualScreenTop;
        var width = Math.Abs(current.X - _startPoint.X);
        var height = Math.Abs(current.Y - _startPoint.Y);

        if (width < 8 || height < 8)
        {
            DialogResult = false;
            Close();
            return;
        }

        SelectedRegion = new DrawingRectangle((int)left, (int)top, (int)width, (int)height);
        DialogResult = true;
        Close();
    }

    private void OnKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == WpfKey.Escape)
        {
            DialogResult = false;
            Close();
        }
    }
}
