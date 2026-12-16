using System;
using System.Collections.Generic;
using Avalonia;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Models;

internal readonly record struct ShotResult(Point Position, double Time, int Combo, int Points);

internal sealed class GameEngine
{
    private readonly Random _random;
    private readonly List<Duck> _ducks = new(16);
    private readonly List<DuckType> _hitTypes = new(10);
    private double _lastTick;
    private double _nextSpawn;
    private double _deadline;

    public IReadOnlyList<Duck> Ducks => _ducks;
    public ScoreManager Score { get; private set; } = new();
    public double Elapsed { get; private set; }
    public double Remaining => Math.Max(0, _deadline - Elapsed);
    public bool Ended => Remaining <= 0;
    public int Wave => Math.Min((int)(Elapsed / WaveDuration) + 1, WaveCounts.Length);

    public GameEngine(Random? random = null)
    {
        _random = random ?? Random.Shared;
        Reset();
    }

    public void Reset()
    {
        _ducks.Clear();
        _hitTypes.Clear();
        Score = new ScoreManager();
        _lastTick = Elapsed = 0;
        _deadline = RoundDuration;
        _nextSpawn = Math.Max(InitialSpawnDelay, SpawnInterval);
        for (int i = 0; i < Math.Min(WaveCounts[0], OpeningDucks.Length); i++)
        {
            var (type, x) = OpeningDucks[i];
            _ducks.Add(new Duck(type, Math.Clamp(x, Radius, Width - Radius), 0, _random));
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
        double bonus = (Wave - 1) * WaveSpeedBonus;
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

        if (active < WaveCounts[Wave - 1] && now >= _nextSpawn)
        {
            double margin = Math.Max(SpawnMargin, Radius);
            double x = margin + _random.NextDouble() * (Width - 2 * margin);
            _ducks.Add(new Duck(ChooseType(), x, now, _random));
            _nextSpawn = now + SpawnInterval;
        }
    }

    private DuckType ChooseType()
    {
        int total = 0;
        foreach (DuckProfile profile in Profiles)
            total += profile.Weight;

        int roll = _random.Next(total);
        for (int i = 0; i < Profiles.Length; i++)
        {
            roll -= Profiles[i].Weight;
            if (roll < 0)
                return (DuckType)i;
        }
        throw new InvalidOperationException("Zkontroluj váhy druhů kachen v GameSettings.");
    }

    public ShotResult? Shoot(Point point, double now, SpriteManager sprites)
    {
        if (Ended || point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= SkyHeight)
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
            if (!duck.IntersectsShot(point, HitRadius, sprites))
                continue;

            _hitTypes.Add(duck.Type);
            hitPosition = duck.Position;
            duck.Hit(now);
            if (!AllowMultipleHits)
                break;
        }

        if (_hitTypes.Count == 0)
            _deadline -= MissPenalty;
        int points = Score.RecordShot(_hitTypes, now);
        foreach (Duck duck in _ducks)
            duck.Scare(point, now);

        // Při vícenásobném zásahu zobrazíme jediný součet uprostřed kruhu.
        return new ShotResult(_hitTypes.Count == 1 ? hitPosition : point, now, Score.Combo, points);
    }
}
