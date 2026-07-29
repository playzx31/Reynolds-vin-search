using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ReynoldsVinPhoneLookup.App.Views;

/// <summary>
/// A transparent full-virtual-screen overlay for dragging a selection rectangle over whatever
/// is behind it (Reynolds). Returns the selected rectangle in screen coordinates.
/// </summary>
public partial class RegionSelectorOverlay : Window
{
    private Point? _dragStart;

    public (int X, int Y, int Width, int Height)? Result { get; private set; }

    public RegionSelectorOverlay()
    {
        InitializeComponent();
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Result = null;
                DialogResult = false;
            }
        };
    }

    private void SelectionCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(SelectionCanvas);
        Canvas.SetLeft(SelectionRectangle, _dragStart.Value.X);
        Canvas.SetTop(SelectionRectangle, _dragStart.Value.Y);
        SelectionRectangle.Width = 0;
        SelectionRectangle.Height = 0;
        SelectionRectangle.Visibility = Visibility.Visible;
        SelectionCanvas.CaptureMouse();
    }

    private void SelectionCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = e.GetPosition(SelectionCanvas);
        var x = Math.Min(_dragStart.Value.X, current.X);
        var y = Math.Min(_dragStart.Value.Y, current.Y);
        var width = Math.Abs(current.X - _dragStart.Value.X);
        var height = Math.Abs(current.Y - _dragStart.Value.Y);

        Canvas.SetLeft(SelectionRectangle, x);
        Canvas.SetTop(SelectionRectangle, y);
        SelectionRectangle.Width = width;
        SelectionRectangle.Height = height;
    }

    private void SelectionCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        SelectionCanvas.ReleaseMouseCapture();
        if (_dragStart is null)
        {
            return;
        }

        var end = e.GetPosition(SelectionCanvas);
        var x = Math.Min(_dragStart.Value.X, end.X);
        var y = Math.Min(_dragStart.Value.Y, end.Y);
        var width = Math.Abs(end.X - _dragStart.Value.X);
        var height = Math.Abs(end.Y - _dragStart.Value.Y);
        _dragStart = null;

        if (width < 4 || height < 4)
        {
            // Too small to be a real selection; let the user try again instead of accepting a slip.
            SelectionRectangle.Visibility = Visibility.Collapsed;
            return;
        }

        // Canvas coordinates are window-client-relative; the window covers the whole virtual
        // screen at (Left, Top), so adding those gives true screen coordinates.
        Result = ((int)(Left + x), (int)(Top + y), (int)width, (int)height);
        DialogResult = true;
    }
}
