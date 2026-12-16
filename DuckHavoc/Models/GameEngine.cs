using System;
using System.Collections.Generic;
using Avalonia;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Models;

internal readonly record struct ShotResult(Point Position, double Time, int Combo, long Points);

internal sealed class GameEngine
{
    private readonly Random _random;
    private readonly List<Duck> _ducks = new(16);
    private readonly List<DuckType> _hitTypes = new(10);
    private double _lastTick;
    private double _nextSpawn;
    private double _deadline;

    public GameSettings Settings { get; }
    public IReadOnlyList<Duck> Ducks => _ducks;
    public ScoreManager Score { get; private set; }
    public double Elapsed { get; private set; }
    public double Remaining => Math.Max(0, _deadline - Elapsed);
    public bool Ended => Remaining <= 0;
    public int Wave => Math.Min((int)(Elapsed / Settings.WaveDuration) + 1, Settings.WaveCounts.Length);

    public GameEngine(GameSettings settings, Random? random = null)
    {
        Settings = settings;
        _random = random ?? Random.Shared;
        Score = new ScoreManager(settings);
        _deadline = settings.RoundTimeSeconds;
    }

    public void Clear()
    {
        _ducks.Clear();
        _hitTypes.Clear();
        Score = new ScoreManager(Settings);
        _lastTick = Elapsed = 0;
        _deadline = Settings.RoundTimeSeconds;
    }

    public void StartRound()
    {
        Clear();
        _nextSpawn = Math.Max(Settings.InitialSpawnDelay, Settings.SpawnInterval);
        for (int i = 0; i < Math.Min(Settings.WaveCounts[0], OpeningDucks.Length); i++)
        {
            var (type, x) = OpeningDucks[i];
            _ducks.Add(new Duck(type, Math.Clamp(x, Settings.Radius, Width - Settings.Radius), 0, _random, Settings));
        }
    }

    public void Update(double now)
    {
        if (Ended)
            return;

        // Při zpoždění snímku omezíme jen fyziku. Hodiny kola běží dál.
        Elapsed = Math.Min(now, _deadline);
        Score.ExpireCombo(Elapsed);
        if (Ended)
            return;

        double dt = Math.Clamp(now - _lastTick, 0, MaxDeltaTime);
        _lastTick = now;
        double bonus = (Wave - 1) * Settings.WaveSpeedBonus;
        int active = 0;
        for (int i = _ducks.Count - 1; i >= 0; i--)
        {
            Duck duck = _ducks[i];
            duck.Update(now, dt, bonus, _random);
            if (duck.State == DuckState.Removed)
                _ducks.RemoveAt(i);
            else if (duck.IsActive)
                active++;
        }

        if (active < Settings.WaveCounts[Wave - 1] && now >= _nextSpawn)
        {
            double margin = Math.Max(SpawnMargin, Settings.Radius);
            double x = margin + _random.NextDouble() * (Width - 2 * margin);
            _ducks.Add(new Duck(ChooseType(), x, now, _random, Settings));
            _nextSpawn = now + Settings.SpawnInterval;
        }
    }

    private DuckType ChooseType()
    {
        int total = 0;
        foreach (DuckProfile profile in Settings.Profiles)
            total += profile.Weight;

        int roll = _random.Next(total);
        for (int i = 0; i < Settings.Profiles.Length; i++)
        {
            roll -= Settings.Profiles[i].Weight;
            if (roll < 0)
                return (DuckType)i;
        }
        throw new InvalidOperationException("Zkontroluj váhy druhů kachen v GameSettings.");
    }

    public ShotResult? Shoot(Point point, double now, SpriteManager sprites)
    {
        if (Ended || !double.IsFinite(point.X) || !double.IsFinite(point.Y) ||
            point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= SkyHeight)
            return null;

        // Zásah patří snímku, který hráč vidí, čas comba okamžiku stisku.
        Elapsed = Math.Min(now, _deadline);
        if (Ended)
            return null;

        _hitTypes.Clear();
        Point hitPosition = point;
        for (int i = _ducks.Count - 1; i >= 0; i--)
        {
            Duck duck = _ducks[i];
            if (!duck.IntersectsShot(point, Settings.HitRadius, sprites))
                continue;

            _hitTypes.Add(duck.Type);
            hitPosition = duck.Position;
            duck.Hit(now);
            if (!Settings.AllowMultipleHits)
                break;
        }

        if (_hitTypes.Count == 0)
            _deadline -= Settings.MissPenalty;
        long points = Score.RecordShot(_hitTypes, now);
        foreach (Duck duck in _ducks)
            duck.Scare(point, now);

        // Při vícenásobném zásahu zobrazíme jediný součet uprostřed kruhu.
        return new ShotResult(_hitTypes.Count == 1 ? hitPosition : point, now, Score.Combo, points);
    }
}
