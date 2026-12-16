using System;
using System.Diagnostics;
using System.Net.Sockets;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using DuckHavoc.Models;
using DuckHavoc.Services;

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
    private HipReceiver? _receiver;
    private long _phaseStarted = Stopwatch.GetTimestamp();
    private bool _disposed;

    public GameEngine Game => game;
    public RenderedFrameHistory History { get; } = new(game.Settings.HipLatencyMs);
    public RoundPhase Phase { get; private set; } = RoundPhase.Ready;
    public static readonly Rect StartArea = new(252, 390, 296, 68);
    public static readonly Rect ReplayArea = new(252, 398, 296, 58);

    public event Action? SceneReset;
    public event Action<ShotResult>? ShotProcessed;
    public event Action? HipStatusChanged;
    public string? HipError { get; private set; }

    public async Task RunHipAsync()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed || !game.Settings.HipEnabled || _receiver != null)
            return;

        _receiver = new HipReceiver(game.Settings);
        try
        {
            await _receiver.ListenAsync(OnHipInput);
        }
        catch (SocketException error)
        {
            if (_disposed)
                return;
            Trace.TraceWarning("Příjem HIP: {0}", error);
            HipError = $"HIP nedostupné (UDP {game.Settings.Port}). Hru lze ovládat myší.";
            HipStatusChanged?.Invoke();
        }
    }

    private void OnHipInput(Point? point, long received)
    {
        // Výběr proběhne před předáním na UI. Čekání ve frontě nesmí posunout snímek.
        long inputTime = History.InputTime(received);
        var visible = point.HasValue ? History.Find(inputTime) : null;
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || inputTime < _phaseStarted)
                return;
            if (Phase == RoundPhase.Playing && point.HasValue && visible == null)
                return;
            ProcessInput(point, visible);
        });
    }

    public void StartRound()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed)
            return;

        game.StartRound();
        History.Clear();
        Phase = RoundPhase.Playing;
        // Přípravu pozadí na UI vlákně nepočítáme do času hráče.
        SceneReset?.Invoke();
        _phaseStarted = Stopwatch.GetTimestamp();
        _clock.Restart();
    }

    public void ShowStart()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed || Phase == RoundPhase.Ready)
            return;

        _clock.Reset();
        game.Clear();
        History.Clear();
        Phase = RoundPhase.Ready;
        _phaseStarted = Stopwatch.GetTimestamp();
        SceneReset?.Invoke();
    }

    public bool Activate(Point point) => ProcessInput(point);

    private bool ProcessInput(Point? point, DuckPose[]? visible = null)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed)
            return false;

        // Kliknutí na tlačítko se do statistiky výstřelů nezapočítá.
        if (Phase != RoundPhase.Playing)
        {
            Rect area = Phase == RoundPhase.Ready ? StartArea : ReplayArea;
            if (point is not { } position || !area.Contains(position))
                return false;
            StartRound();
            return true;
        }

        var result = game.Shoot(point, _clock.Elapsed.TotalSeconds, sprites, visible);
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
            _phaseStarted = Stopwatch.GetTimestamp();
            _clock.Stop();
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _receiver?.Dispose();
        History.Clear();
        _clock.Stop();
        HipStatusChanged = null;
        SceneReset = null;
        ShotProcessed = null;
    }
}
