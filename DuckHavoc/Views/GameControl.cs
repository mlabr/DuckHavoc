using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using DuckHavoc.Models;
using DuckHavoc.ViewModels;

namespace DuckHavoc.Views;

public sealed class GameControl : Control
{
    private static readonly Rect SpriteRect = new(-GameSettings.Anchor, -GameSettings.Anchor,
        GameSettings.FrameSize, GameSettings.FrameSize);
    private static readonly ImmutablePen HitAreaPen = new(0xCC121E37, 1.5);
    private Point? _pointer;
    private readonly Stopwatch _clock = new();
    private readonly List<FloatingText> _effects = new(8);
    private TopLevel? _window;
    private GameEngine? _game;
    private SpriteManager? _sprites;
    private GameOverlay? _overlay;
    private Action<TimeSpan>? _tick;
    private bool _framePending;

    public GameControl()
    {
        Width = GameSettings.Width;
        Height = GameSettings.Height;
        ClipToBounds = true;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.MediumQuality);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Design.IsDesignMode || _window != null || TopLevel.GetTopLevel(this) is not { } window)
            return;

        _window = window;
        _sprites = new SpriteManager();
        _overlay = new GameOverlay();
        window.Closed += OnClosed;
        window.KeyDown += OnWindowKeyDown;

        // Po opětovném připojení ignorujeme případný dobíhající snímek staré smyčky.
        var sprites = _sprites;
        _tick = _ =>
        {
            if (sprites != _sprites)
                return;
            _framePending = false;
            UpdateFrame();
        };
        StartRound();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_window != null)
            StartRound();
    }

    private void StartRound()
    {
        _game = (DataContext as MainViewModel)?.Game;
        _effects.Clear();
        if (_game == null)
            return;

        _game.Reset();
        _clock.Restart();
        RequestFrame();
        InvalidateVisual();
    }

    private void RequestFrame()
    {
        if (_framePending || _window == null || _tick == null)
            return;

        _framePending = true;
        _window.RequestAnimationFrame(_tick);
    }

    private void UpdateFrame()
    {
        if (_game == null)
            return;
        _game.Update(_clock.Elapsed.TotalSeconds);
        for (int i = _effects.Count - 1; i >= 0; i--)
            if (_effects[i].IsExpired(_game.Elapsed))
                _effects.RemoveAt(i);

        InvalidateVisual();
        if (!_game.Ended)
            RequestFrame();
        else
            _clock.Stop();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (GameSettings.ShowHitArea)
            _pointer = e.GetPosition(this);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_game == null || _game.Ended || _sprites == null ||
            e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            return;

        // Viewbox zachovává poměr stran a GetPosition vrací souřadnice před škálováním.
        var result = _game.Shoot(e.GetPosition(this), _clock.Elapsed.TotalSeconds, _sprites);
        if (result is { } shot)
        {
            _effects.Add(new FloatingText(shot));
            e.Handled = true;
        }
        InvalidateVisual();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _game is { Ended: true })
        {
            StartRound();
            e.Handled = true;
        }
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(GameOverlay.Sky, new Rect(Bounds.Size));
        if (_game == null || _sprites == null || _overlay == null)
            return;

        for (int i = 0; i < _game.Ducks.Count; i++)
        {
            Duck duck = _game.Ducks[i];
            using (context.PushTransform(duck.Transform))
                context.DrawImage(_sprites.GetImage(duck), SpriteRect);
        }

        if (!_game.Ended && _pointer is { } center && center.Y < GameSettings.SkyHeight)
        {
            using var clip = context.PushClip(new Rect(0, 0, GameSettings.Width, GameSettings.SkyHeight));
            context.DrawEllipse(null, HitAreaPen, center, GameSettings.HitRadius, GameSettings.HitRadius);
        }

        _overlay.DrawHud(context, _game);
        foreach (FloatingText effect in _effects)
            effect.Draw(context, _game.Elapsed);
        if (_game.Ended)
            _overlay.DrawResults(context, _game.Score);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnClosed(object? sender, EventArgs e) => Stop();

    private void Stop()
    {
        if (_window == null)
            return;
        _window.Closed -= OnClosed;
        _window.KeyDown -= OnWindowKeyDown;
        _clock.Reset();
        _framePending = false;
        _tick = null;
        _window = null;
        _game = null;
        _pointer = null;
        _effects.Clear();
        _overlay?.Dispose();
        _overlay = null;
        _sprites?.Dispose();
        _sprites = null;
    }
}
