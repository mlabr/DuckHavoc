using System;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using DuckHavoc.Controllers;
using DuckHavoc.Models;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Views;

internal sealed class GameOverlay : IDisposable
{
    internal static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");
    internal static readonly Typeface Bold = new(FontFamily.Default, weight: FontWeight.Bold);
    internal static readonly ImmutableSolidColorBrush Sky = new(0xFF7BCAF0);
    private static readonly ImmutableSolidColorBrush Grass = new(0xFF2B8947);
    private static readonly ImmutableSolidColorBrush Track = new(0xFF115C37);
    private static readonly ImmutableSolidColorBrush Yellow = new(0xFFFFDE48);
    private static readonly ImmutableSolidColorBrush Shade = new(0xAF0A1A30);
    private static readonly ImmutableSolidColorBrush Panel = new(0xFF102B41);
    private static readonly ImmutableSolidColorBrush ResultsPanel = new(0xFF28445A);
    private static readonly ImmutableSolidColorBrush ResultsText = new(0xFFB1C6D1);
    private static readonly ImmutableSolidColorBrush Rule = new(0xFF35556A);

    private readonly HudLabel _points = new(92, game => $"Body  {game.Score.Points}");
    private readonly HudLabel _timer = new(245, game => (Math.Ceiling(game.Remaining * 10) / 10).ToString("0.0", Czech) + " s");
    private readonly HudLabel _combo = new(408, game => $"Combo {game.Score.Combo}   ×{game.Score.Multiplier}");
    private readonly HudLabel _wave = new(563, game => $"Vlna {game.Wave}");
    private readonly HudLabel _white = new(706, game => $"Bílá  −{Math.Abs(game.Settings.Profiles[(int)DuckType.White].Points)}");

    private const int HudCenter = HudTop + HudHeight / 2 + 2;

    private static void DrawHudBar(DrawingContext context, double fraction)
    {
        context.FillRectangle(Grass, new Rect(0, HudTop, SurfaceWidth, HudHeight));
        context.FillRectangle(Track, new Rect(0, HudTop, SurfaceWidth, 4));
        context.FillRectangle(Yellow, new Rect(0, HudTop, SurfaceWidth * fraction, 4));
    }

    public static void DrawReadyHud(DrawingContext context, GameSettings settings)
    {
        DrawHudBar(context, 1);
        string time = settings.RoundTimeSeconds.ToString("0.##", Czech);
        string miss = settings.MissPenalty == 0 ? "bez postihu" : $"−{settings.MissPenalty.ToString("0.##", Czech)} s";
        Label(context, $"Kolo  {time} s", SurfaceWidth / 6, HudCenter, 18, Brushes.White);
        Label(context, $"Minutí  {miss}", SurfaceWidth / 2, HudCenter, 18, Brushes.White);
        Label(context, $"Combo až  ×{settings.MaxMultiplier}", SurfaceWidth * 5 / 6, HudCenter, 18, Brushes.White);
    }

    public void DrawHud(DrawingContext context, GameEngine game)
    {
        DrawHudBar(context, game.Remaining / game.Settings.RoundTimeSeconds);

        _points.Draw(context, game, game.Score.Points);
        _timer.Draw(context, game, (int)Math.Ceiling(game.Remaining * 10));
        if (game.Score.Combo >= 2)
            _combo.Draw(context, game, game.Score.Combo);
        _wave.Draw(context, game, game.Wave);
        _white.Draw(context, game, game.Settings.Profiles[(int)DuckType.White].Points);
    }

    // Novou sazbu vytvoříme jen při změně hodnoty, čas tedy nejvýše desetkrát za sekundu.
    private sealed class HudLabel(double x, Func<GameEngine, string> format) : IDisposable
    {
        private long _value;
        private TextLayout? _layout;

        public void Draw(DrawingContext context, GameEngine game, long value)
        {
            if (_layout == null || value != _value)
            {
                _layout?.Dispose();
                _layout = new TextLayout(format(game), Bold, 18, Brushes.White);
                _value = value;
            }
            DrawCentered(context, _layout, MarginSize + x, HudCenter);
        }

        public void Dispose() => _layout?.Dispose();
    }

    private static void DrawCentered(DrawingContext context, TextLayout text, double x, double y) =>
        text.Draw(context, new Point(x - text.Width / 2, y - text.Height / 2));

    private static readonly ImmutableSolidColorBrush Hover = new(0xFFFFED89);
    private static readonly ImmutableSolidColorBrush Danger = new(0xFF921C31);
    private static readonly ImmutablePen Outline = new(Panel, 3);
    private static readonly ImmutablePen LogoOutline = new(Panel, 9, lineJoin: PenLineJoin.Round);
    private static readonly Typeface Heavy = new(FontFamily.Default, weight: FontWeight.Black);
    private readonly Geometry _duck = LogoWord("DUCK");
    private readonly Geometry _havoc = LogoWord("HAVOC");

    private static Geometry LogoWord(string word) =>
        new FormattedText(word, Czech, FlowDirection.LeftToRight, Heavy, 82, Brushes.White)
            .BuildGeometry(default)!;

    public void DrawReady(DrawingContext context, GameSettings settings, SpriteManager sprites, bool hover)
    {
        double left = (Width - _duck.Bounds.Width - _havoc.Bounds.Width - 24) / 2;
        DrawWord(_duck, left, Brushes.White);
        DrawWord(_havoc, left + _duck.Bounds.Width + 24, Yellow);
        string hint = settings.AllowMultipleHits
            ? "Tref víc kachen najednou. Bílé se vyhni!"
            : "Sbírej body za barevné kachny. Bílé se vyhni!";
        Label(context, hint, 400, 172, 21, Panel);

        ReadOnlySpan<int> frames = [3, 4, 2, 3, 1];
        for (int i = 0; i < frames.Length; i++)
        {
            double x = 120 + 140 * i;
            int value = settings.Profiles[i].Points;
            context.DrawImage(sprites.GetImage((DuckType)i, frames[i], i >= 3), new Rect(x - 64, 202, 128, 128));
            Label(context, value.ToString("+0;−0;0", Czech), x, 329, 24, value < 0 ? Danger : Panel);
        }

        DrawButton(context, GameController.StartArea, "START", hover);
        context.DrawRectangle(Shade, null, new Rect(290, 473, 220, 32), 10, 10);
        Label(context, "nebo stiskni mezerník", 400, 489, 17, Brushes.White);
        if (settings.HasWarning)
        {
            context.DrawRectangle(Danger, null, new Rect(155, 511, 490, 30), 8, 8);
            Label(context, "Zkontroluj settings.json. Hra použila náhradní hodnoty.", 400, 526, 16, Brushes.White);
        }

        void DrawWord(Geometry word, double x, IBrush color)
        {
            Rect bounds = word.Bounds;
            double offset = x - bounds.Left + 0.13 * bounds.Center.Y;
            double top = 100 - bounds.Center.Y;
            using (context.PushTransform(new Matrix(1, 0, -0.13, 1, offset, top + 6)))
                context.DrawGeometry(Panel, LogoOutline, word);
            using (context.PushTransform(new Matrix(1, 0, -0.13, 1, offset, top)))
            {
                context.DrawGeometry(Panel, LogoOutline, word);
                context.DrawGeometry(color, null, word);
            }
        }
    }

    internal static void DrawHipError(DrawingContext context, string message)
    {
        context.FillRectangle(Panel, new Rect(0, 0, Width, 30));
        Label(context, message, Width / 2, 15, 15, Yellow);
    }

    private static void DrawButton(DrawingContext context, Rect area, string title, bool hover)
    {
        context.DrawRectangle(Panel, null, area.Translate(new Vector(0, 5)), 14, 14);
        context.DrawRectangle(hover ? Hover : Yellow, Outline, area, 14, 14);
        using var caption = new TextLayout(title, Heavy, 25, Panel);
        DrawCentered(context, caption, area.Center.X, area.Center.Y);
    }

    private static void Label(DrawingContext context, string value, double x, double y, double size, IBrush color)
    {
        using var label = new TextLayout(value, Bold, size, color);
        DrawCentered(context, label, x, y);
    }

    public void DrawResults(DrawingContext context, ScoreManager score, bool hover)
    {
        context.FillRectangle(Shade, new Rect(0, 0, Width, Height));
        context.DrawRectangle(ResultsPanel, null, new Rect(172, 92, 456, 416), 20, 20);
        context.FillRectangle(Rule, new Rect(220, 218, 360, 1));
        Label(context, "KONEC KOLA", Width / 2, 133, 19, ResultsText);
        string unit = Math.Abs(score.Points) switch { 1 => "bod", 2 or 3 or 4 => "body", _ => "bodů" };
        string points = $"{score.Points} {unit}";
        Label(context, points, Width / 2, 179, Math.Min(46, 580.0 / points.Length), Yellow);
        DrawStat("Bodované kachny", score.Hits.ToString(), 248);
        DrawStat("Úspěšné výstřely / celkem", $"{score.SuccessfulShots} / {score.Shots}", 282);
        DrawStat("Úspěšnost", score.Accuracy.ToString("0.#", Czech) + " %", 316);
        DrawStat("Nejvyšší combo", score.BestCombo >= 2 ? score.BestCombo.ToString() : "—", 350);
        DrawButton(context, GameController.ReplayArea, "DALŠÍ KOLO", hover);
        Label(context, "nebo stiskni mezerník", 400, 478, 15, ResultsText);

        void DrawStat(string label, string value, double y)
        {
            using var name = new TextLayout(label, Typeface.Default, 18, ResultsText);
            using var number = new TextLayout(value, Bold, 18, ResultsText);
            name.Draw(context, new Point(220, y - name.Height / 2));
            number.Draw(context, new Point(580 - number.Width, y - number.Height / 2));
        }
    }

    public void Dispose()
    {
        _points.Dispose();
        _timer.Dispose();
        _combo.Dispose();
        _wave.Dispose();
        _white.Dispose();
    }
}
