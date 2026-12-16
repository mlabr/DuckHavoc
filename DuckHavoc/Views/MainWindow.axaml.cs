using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using DuckHavoc.Models;
using DuckHavoc.ViewModels;

namespace DuckHavoc.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _saveZoomTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private int _savedZoom = GameSettings.MinZoomPercent;
    private bool _zoomKeyDown;

    public MainWindow()
    {
        InitializeComponent();
        ZoomSlider.Minimum = GameSettings.MinZoomPercent;
        ZoomSlider.Maximum = GameSettings.MaxZoomPercent;
        _saveZoomTimer.Tick += (_, _) => SaveZoom();
        Deactivated += (_, _) => _zoomKeyDown = false;
        Opened += (_, _) =>
        {
            if (DataContext is MainViewModel model)
                _savedZoom = model.Game.Settings.ZoomPercent;
            ZoomSlider.Value = _savedZoom;
            ApplyZoom();
            ZoomSlider.ValueChanged += (_, _) =>
            {
                ApplyZoom();
                _saveZoomTimer.Stop();
                _saveZoomTimer.Start();
            };
        };
        Closed += (_, _) => SaveZoom();
    }

    private int ZoomPercent => (int)Math.Round(ZoomSlider.Value);

    private void ApplyZoom()
    {
        int percent = ZoomPercent;
        double scale = percent / 100.0;
        GameHost.LayoutTransform = new ScaleTransform(scale, scale);
        ZoomValue.Text = $"{percent} %";
        ResizeForProjection();
    }

    private void ResizeForProjection()
    {
        double targetWidth = Math.Ceiling(Surface.Width * ZoomPercent / 100.0) + (ZoomPanel.IsVisible ? ZoomPanel.Width : 0);
        double targetHeight = Math.Ceiling(Surface.Height * ZoomPercent / 100.0);
        double width = targetWidth;
        double height = targetHeight;

        // Při zvětšení ponecháme začátek projekce na místě, pokud se celé okno vejde.
        // Větší obraz lze posouvat bez změny zvoleného měřítka.
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen)
        {
            PixelRect area = screen.WorkingArea;
            double dpi = screen.Scaling;
            double borderX = FrameSize is { } frame ? Math.Max(0, frame.Width - ClientSize.Width) : 20;
            double borderY = FrameSize is { } size ? Math.Max(0, size.Height - ClientSize.Height) : 45;
            width = Math.Min(width, Math.Floor(area.Width / dpi - borderX));
            height = Math.Min(height, Math.Floor(area.Height / dpi - borderY));
            int right = area.Right - (int)Math.Ceiling((width + borderX) * dpi);
            int bottom = area.Bottom - (int)Math.Ceiling((height + borderY) * dpi);
            Position = new PixelPoint(Math.Clamp(Position.X, area.X, Math.Max(area.X, right)),
                Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, bottom)));
        }
        // Při neceločíselném měřítku může Avalonia zaokrouhlit obsah o pixel výš.
        // Posuvníky povolíme jen tehdy, když velikost okna skutečně omezil monitor.
        Viewport.HorizontalScrollBarVisibility = width < targetWidth ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        Viewport.VerticalScrollBarVisibility = height < targetHeight ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        Width = width;
        Height = height;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            // Na české klávesnici leží + a - na jiných klávesách než na anglické.
            int step = e.KeySymbol switch
            {
                "+" => 1,
                "-" or "−" => -1,
                _ when e.Key == Key.Add => 1,
                _ when e.Key == Key.Subtract => -1,
                null or "" when e.Key == Key.OemPlus => 1,
                null or "" when e.Key == Key.OemMinus => -1,
                _ => 0
            };
            if (step != 0)
            {
                ZoomSlider.Value = Math.Clamp(ZoomPercent + step * ZoomSlider.SmallChange,
                    ZoomSlider.Minimum, ZoomSlider.Maximum);
                e.Handled = true;
                return;
            }
        }

        if (e.Key != Key.Z || e.KeyModifiers != KeyModifiers.None)
            return;

        e.Handled = true;
        if (_zoomKeyDown)
            return;
        _zoomKeyDown = true;
        if (ZoomPanel.IsKeyboardFocusWithin)
            Surface.Focus();
        ZoomPanel.IsVisible = !ZoomPanel.IsVisible;
        ResizeForProjection();
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key == Key.Z)
            _zoomKeyDown = false;
    }

    private void SaveZoom()
    {
        _saveZoomTimer.Stop();
        int percent = ZoomPercent;
        bool saved = percent == _savedZoom || GameSettings.TrySaveZoom(percent);
        ZoomSaveError.IsVisible = !saved;
        if (saved)
            _savedZoom = percent;
    }
}
