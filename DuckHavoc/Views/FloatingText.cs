using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using DuckHavoc.Models;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Views;

internal sealed class FloatingText
{
    private static readonly Typeface Comic = ChooseComicFont();
    private static readonly ImmutableSolidColorBrush Yellow = new(0xFFFFE63E);
    private static readonly ImmutableSolidColorBrush Red = new(0xFFFF6B60);
    private static readonly ImmutablePen Border = new(0xFF121E37, 4, lineJoin: PenLineJoin.Round);
    private static readonly ImmutablePen SmallBorder = new(0xFF121E37, 3, lineJoin: PenLineJoin.Round);
    private static readonly Geometry Feather = Geometry.Parse("M-8,3 L-3,-3 5,-4 9,-2 5,2 1,3 2,1 -2,3 Z");
    private static readonly Geometry Vane = Geometry.Parse("M-8,3 L9,-2 5,2 1,3 2,1 -2,3 Z");
    private static readonly ImmutableSolidColorBrush FeatherShade = new(0xFF91B5CC);
    private const double FeatherDuration = 0.62;
    private readonly Point? _hit;
    private const double MaxScale = 35.0 / 30;
    private readonly double _born;
    private readonly double _duration;
    private readonly Point _origin;
    private readonly Geometry _title;
    private readonly IBrush _titleColor;
    private readonly Geometry? _points;

    public FloatingText(ShotResult shot, GameSettings settings)
    {
        _born = shot.Time;
        _duration = settings.TextDuration;
        if (shot.Points != 0)
            _hit = shot.Position;
        string title = shot.Combo >= 2 ? $"Combo {shot.Combo}"
            : shot.Combo == 1 ? $"+{shot.Points}"
            : shot.Points < 0 ? $"−{Math.Abs(shot.Points)}"
            : settings.MissPenalty == 0 ? "Vedle!"
            : $"−{settings.MissPenalty.ToString("0.##", GameOverlay.Czech)} s";
        _titleColor = shot.Combo > 0 ? Yellow : Red;
        _title = CreateText(title, Comic, 30);
        if (shot.Combo >= 2)
            _points = CreateText($"+{shot.Points}", GameOverlay.Bold, 17);

        // Rezerva na největší fázi pulzu, obrys i celý výstup nápisu.
        double halfWidth = Math.Max(_title.Bounds.Width * MaxScale, _points?.Bounds.Width ?? 0) / 2 + 4;
        double halfHeight = _title.Bounds.Height * MaxScale / 2 + 4;
        double bottom = _points == null ? halfHeight : 30 + _points.Bounds.Height / 2 + 4;
        _origin = new Point(
            Math.Clamp(shot.Position.X, halfWidth, Width - halfWidth),
            Math.Clamp(shot.Position.Y, halfHeight + TextRise, SkyHeight - bottom));
    }

    private static Typeface ChooseComicFont()
    {
        var bold = new Typeface("Comic Sans MS", weight: FontWeight.Bold);
        if (FontManager.Current.TryGetGlyphTypeface(bold, out _))
            return bold;
        var regular = new Typeface("Comic Sans MS");
        return FontManager.Current.TryGetGlyphTypeface(regular, out _) ? regular : GameOverlay.Bold;
    }

    private static Geometry CreateText(string text, Typeface face, int size) =>
        new FormattedText(text, GameOverlay.Czech, FlowDirection.LeftToRight, face, size, Brushes.White)
            .BuildGeometry(default)!;

    public bool IsExpired(double now) =>
        now >= _born + _duration && (_hit == null || now >= _born + FeatherDuration);

    public void DrawFeathers(DrawingContext context, double now)
    {
        double t = (now - _born) / FeatherDuration;
        if (_hit is not { } hit || t < 0 || t >= 1)
            return;

        using var opacity = context.PushOpacity(Math.Min(1, (1 - t) * 3));
        for (int i = 0; i < 5; i++)
        {
            double direction = i * Math.Tau / 5 + _born;
            double x = hit.X + Math.Cos(direction) * 76 * t * (2 - t);
            double y = hit.Y + (Math.Sin(direction) * 54 - 95) * t + 134 * t * t;
            double spin = direction + (i % 2 == 0 ? 6 : -6) * t;
            using var transform = context.PushTransform(Matrix.CreateRotation(spin) * Matrix.CreateTranslation(x, y));
            context.DrawGeometry(Brushes.White, null, Feather);
            context.DrawGeometry(FeatherShade, null, Vane);
        }
    }

    public void Draw(DrawingContext context, double now)
    {
        if (now >= _born + _duration)
            return;
        double t = Math.Clamp((now - _born) / _duration, 0, 1);
        double scale = 1 + (MaxScale - 1) * Math.Sin(Math.PI * Math.Min(1, t * 4));
        double y = _origin.Y - TextRise * t;
        using var opacity = context.PushOpacity(Math.Min(1, 3 * (1 - t)));
        DrawLine(_title, _titleColor, Border, y, scale);
        if (_points != null)
            DrawLine(_points, Brushes.White, SmallBorder, y + 30, 1);

        void DrawLine(Geometry shape, IBrush color, IPen pen, double centerY, double zoom)
        {
            Point center = shape.Bounds.Center;
            using var transform = context.PushTransform(new Matrix(zoom, 0, 0, zoom,
                _origin.X - center.X * zoom, centerY - center.Y * zoom));
            context.DrawGeometry(null, pen, shape);
            context.DrawGeometry(color, null, shape);
        }
    }
}
