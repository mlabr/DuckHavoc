using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using DuckHavoc.Controllers;
using DuckHavoc.Models;
using DuckHavoc.ViewModels;

namespace DuckHavoc.Views;

public sealed class GameControl : Control
{
    private static readonly Rect SpriteRect = new(-GameSettings.Anchor, -GameSettings.Anchor,
        GameSettings.FrameSize, GameSettings.FrameSize);
    private static readonly ImmutablePen HitAreaPen = new(0xCC121E37, 1.5);
    private readonly RenderedFrameHistory _history = new();
    private readonly List<FloatingText> _effects = new(8);
    private Point? _pointer;
    private TopLevel? _window;
    private GameController? _controller;
    private SpriteManager? _sprites;
    private GameOverlay? _overlay;
    private Action<TimeSpan>? _tick;
    private bool _framePending;

    public IGameInput? Input => _controller;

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

        // Po opětovném připojení ignorujeme dobíhající snímek staré smyčky.
        var sprites = _sprites;
        _tick = _ =>
        {
            if (sprites != _sprites)
                return;
            _framePending = false;
            UpdateFrame();
        };
        BindGame();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_window != null)
            BindGame();
    }

    private void BindGame()
    {
        _controller?.Dispose();
        _controller = null;
        if (DataContext is MainViewModel model && _sprites != null)
        {
            _controller = new GameController(model.Game, _sprites);
            _controller.SceneReset += ResetScene;
            _controller.ShotProcessed += ShowFeedback;
            _controller.HipStatusChanged += InvalidateVisual;
            _ = _controller.RunHipAsync();
        }
        ResetScene();
    }

    private void ResetScene()
    {
        _effects.Clear();
        _history.Clear();
        RequestFrame();
        InvalidateVisual();
    }

    private void ShowFeedback(ShotResult shot)
    {
        if (_controller != null)
            _effects.Add(new FloatingText(shot, _controller.Game.Settings));
        InvalidateVisual();
    }

    private void RequestFrame()
    {
        if (_framePending || _window == null || _tick == null || Input?.Phase != RoundPhase.Playing)
            return;

        _framePending = true;
        _window.RequestAnimationFrame(_tick);
    }

    private void UpdateFrame()
    {
        if (_controller == null)
            return;
        _controller.Tick();
        for (int i = _effects.Count - 1; i >= 0; i--)
            if (_effects[i].IsExpired(_controller.Game.Elapsed))
                _effects.RemoveAt(i);

        InvalidateVisual();
        RequestFrame();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetPointer(e.GetPosition(this));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetPointer(null);
    }

    private void SetPointer(Point? position)
    {
        bool wasOver = IsOverButton;
        _pointer = position;
        if (wasOver != IsOverButton)
            InvalidateVisual();
    }

    private bool IsOverButton => _pointer is { } p && Input?.Phase switch
    {
        RoundPhase.Ready => GameController.StartArea.Contains(p),
        RoundPhase.Finished => GameController.ReplayArea.Contains(p),
        _ => false
    };

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Input is not { } input ||
            e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            return;

        // Viewbox zachovává poměr stran a GetPosition vrací souřadnice před škálováním.
        e.Handled = input.Activate(e.GetPosition(this));
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (Input is not { } input)
            return;
        switch (e.Key)
        {
            case Key.Space when input.Phase != RoundPhase.Playing:
            case Key.R:
                input.StartRound();
                break;
            case Key.S:
                input.ShowStart();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(GameOverlay.Sky, new Rect(Bounds.Size));
        if (_controller == null || _sprites == null || _overlay == null)
            return;

        GameEngine game = _controller.Game;
        var settings = game.Settings;
        if (_controller.Phase == RoundPhase.Ready)
        {
            _overlay.DrawReady(context, settings, _sprites, IsOverButton);
            if (_controller.HipError is { } error)
                GameOverlay.DrawHipError(context, error);
            return;
        }

        // Po skončení zůstane za výsledky poslední skutečně vykreslená scéna.
        bool playing = _controller.Phase == RoundPhase.Playing;
        var poses = playing ? _history.Record(game.Ducks) : _history.GetFrame();
        foreach (var pose in poses)
        {
            using (context.PushTransform(pose.Transform))
                context.DrawImage(_sprites.GetImage(pose.Type, pose.Frame, pose.Mirrored), SpriteRect);
        }

        if (playing && settings.ShowHitArea && _pointer is { } center && center.Y < GameSettings.SkyHeight)
        {
            using var clip = context.PushClip(new Rect(0, 0, GameSettings.Width, GameSettings.SkyHeight));
            context.DrawEllipse(null, HitAreaPen, center, settings.HitRadius, settings.HitRadius);
        }

        _overlay.DrawHud(context, game);
        foreach (FloatingText effect in _effects)
            effect.Draw(context, game.Elapsed);
        if (!playing)
            _overlay.DrawResults(context, game.Score, IsOverButton);
        if (_controller.HipError is { } message)
            GameOverlay.DrawHipError(context, message);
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
        _controller?.Dispose();
        _controller = null;
        _framePending = false;
        _tick = null;
        _window = null;
        _pointer = null;
        _effects.Clear();
        _history.Clear();
        _overlay?.Dispose();
        _overlay = null;
        _sprites?.Dispose();
        _sprites = null;
    }
}
