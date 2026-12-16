using System;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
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
    private static readonly ImmutableSolidColorBrush Rule = new(0xFF35556A);

    private readonly HudLabel _points = new(92, game => $"Body  {game.Score.Points}");
    private readonly HudLabel _timer = new(245, game => (Math.Ceiling(game.Remaining * 10) / 10).ToString("0.0", Czech) + " s");
    private readonly HudLabel _combo = new(408, game => $"Combo {game.Score.Combo}   ×{game.Score.Multiplier}");
    private readonly HudLabel _wave = new(563, game => $"Vlna {game.Wave}");
    private readonly HudLabel _white = new(706, _ => $"Bílá  −{Math.Abs(Profiles[(int)DuckType.White].Points)}");

    public void DrawHud(DrawingContext context, GameEngine game)
    {
        context.FillRectangle(Grass, new Rect(0, SkyHeight, Width, HudHeight));
        context.FillRectangle(Track, new Rect(0, SkyHeight, Width, 4));
        context.FillRectangle(Yellow, new Rect(0, SkyHeight, Width * game.Remaining / RoundDuration, 4));

        _points.Draw(context, game, game.Score.Points);
        _timer.Draw(context, game, (int)Math.Ceiling(game.Remaining * 10));
        if (game.Score.Combo >= 2)
            _combo.Draw(context, game, game.Score.Combo);
        _wave.Draw(context, game, game.Wave);
        _white.Draw(context, game, 0);
    }

    // Novou sazbu vytvoříme jen při změně hodnoty, čas tedy nejvýše desetkrát za sekundu.
    private sealed class HudLabel(double x, Func<GameEngine, string> format) : IDisposable
    {
        private int _value;
        private TextLayout? _layout;

        public void Draw(DrawingContext context, GameEngine game, int value)
        {
            if (_layout == null || value != _value)
            {
                _layout?.Dispose();
                _layout = new TextLayout(format(game), Bold, 18, Brushes.White);
                _value = value;
            }
            DrawCentered(context, _layout, x, SkyHeight + HudHeight / 2 + 2);
        }

        public void Dispose() => _layout?.Dispose();
    }

    private static void DrawCentered(DrawingContext context, TextLayout text, double x, double y) =>
        text.Draw(context, new Point(x - text.Width / 2, y - text.Height / 2));

    public void DrawResults(DrawingContext context, ScoreManager score)
    {
        context.FillRectangle(Shade, new Rect(0, 0, Width, Height));
        context.DrawRectangle(Panel, null, new Rect(172, 118, 456, 364), 20, 20);
        context.FillRectangle(Rule, new Rect(220, 247, 360, 1));
        context.FillRectangle(Rule, new Rect(220, 406, 360, 1));

        using var title = new TextLayout("KONEC KOLA", Bold, 19, Brushes.White);
        using var points = new TextLayout($"{score.Points} bodů", Bold, 46, Yellow);
        using var prompt = new TextLayout("Mezerníkem spustíš další kolo", Bold, 18, Brushes.White);
        DrawCentered(context, title, Width / 2, 157);
        DrawCentered(context, points, Width / 2, 205);
        DrawStat("Bodované kachny", score.Hits.ToString(), 277);
        DrawStat("Úspěšné výstřely / celkem", $"{score.SuccessfulShots} / {score.Shots}", 310);
        DrawStat("Úspěšnost", score.Accuracy.ToString("0.#", Czech) + " %", 343);
        DrawStat("Nejvyšší combo", score.BestCombo >= 2 ? score.BestCombo.ToString() : "—", 376);
        DrawCentered(context, prompt, Width / 2, 443);

        void DrawStat(string label, string value, double y)
        {
            using var name = new TextLayout(label, Typeface.Default, 18, Brushes.White);
            using var number = new TextLayout(value, Bold, 18, Brushes.White);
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
