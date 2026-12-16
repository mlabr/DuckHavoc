using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Threading;
using DuckHavoc.Models;

namespace DuckHavoc.Controllers;

public enum RoundPhase { Ready, Playing, Finished }

// Vstupy uživatelského rozhraní se předávají na vlákně Avalonie v souřadnicích plátna.
public interface IGameInput
{
    RoundPhase Phase { get; }
    bool Activate(Point point);
    void StartRound();
    void ShowStart();
}

internal sealed class GameController(GameEngine game, SpriteManager sprites) : IGameInput, IDisposable
{
    private readonly Stopwatch _clock = new();
    private bool _disposed;

    public GameEngine Game => game;
    public RoundPhase Phase { get; private set; } = RoundPhase.Ready;
    public static readonly Rect StartArea = new(252, 390, 296, 68);
    public static readonly Rect ReplayArea = new(252, 398, 296, 58);

    public event Action? SceneReset;
    public event Action<ShotResult>? ShotProcessed;

    public void StartRound()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed)
            return;

        game.StartRound();
        Phase = RoundPhase.Playing;
        _clock.Restart();
        SceneReset?.Invoke();
    }

    public void ShowStart()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed || Phase == RoundPhase.Ready)
            return;

        _clock.Reset();
        game.Clear();
        Phase = RoundPhase.Ready;
        SceneReset?.Invoke();
    }

    public bool Activate(Point point)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed)
            return false;

        // Kliknutí na tlačítko se do statistiky výstřelů nezapočítá.
        if (Phase != RoundPhase.Playing)
        {
            Rect area = Phase == RoundPhase.Ready ? StartArea : ReplayArea;
            if (!area.Contains(point))
                return false;
            StartRound();
            return true;
        }

        var result = game.Shoot(point, _clock.Elapsed.TotalSeconds, sprites);
        CheckEnd();
        if (result is not { } shot)
            return false;

        ShotProcessed?.Invoke(shot);
        return true;
    }

    public void Tick()
    {
        if (_disposed || Phase != RoundPhase.Playing)
            return;

        game.Update(_clock.Elapsed.TotalSeconds);
        CheckEnd();
    }

    private void CheckEnd()
    {
        if (game.Ended)
        {
            Phase = RoundPhase.Finished;
            _clock.Stop();
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _clock.Stop();
        SceneReset = null;
        ShotProcessed = null;
    }
}
