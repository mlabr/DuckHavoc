using System;
using Avalonia;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Models;

internal enum DuckState { Spawning, Flying, Scared, Escaping, Hit, Falling, Removed }

// Odkaz na kachnu slouží jen k identifikaci. Polohu i vzhled uchováváme hodnotou.
internal readonly record struct DuckPose(Duck Source, Point Position, int Frame, bool Mirrored, Matrix Transform);

internal sealed class Duck
{
    private readonly GameSettings _settings;
    private readonly double _escapeAt;
    private readonly int _phase;
    private Vector _direction = new(0, -1);
    private double _turnAt;
    private double _hitAt;
    private double _fallSpeed;
    private int _wingFrame;

    public DuckType Type { get; }
    public Point Position { get; private set; }
    public DuckState State { get; private set; } = DuckState.Spawning;
    public bool IsActive => State is DuckState.Spawning or DuckState.Flying
        or DuckState.Scared or DuckState.Escaping;
    public bool Mirrored { get; private set; }
    public bool WasHit { get; private set; }
    public int Frame { get; private set; }

    public Duck(DuckType type, double x, double now, Random random, GameSettings settings)
    {
        _settings = settings;
        Type = type;
        Position = new Point(x, Math.Max(Height, SkyHeight + _settings.Radius));
        _phase = random.Next(FlightCycle.Length);
        _escapeAt = now + (type == DuckType.Gold
            ? _settings.GoldFlightTime
            : _settings.MinFlightTime + random.NextDouble() * (_settings.MaxFlightTime - _settings.MinFlightTime));
        Animate(now);
    }

    // Počátek lokálních souřadnic leží v kotvě. Pro kreslení i zásah
    // používáme stejnou transformaci a stejný (případně zrcadlený) snímek.
    public Matrix Transform
    {
        get
        {
            if (_direction.Y <= 0 || !IsActive)
                return new Matrix(_settings.DuckScale, 0, 0, _settings.DuckScale, Position.X, Position.Y);

            double turn = Mirrored ? -_settings.DuckScale : _settings.DuckScale;
            return new Matrix(0, turn, -turn, 0, Position.X, Position.Y);
        }
    }

    public DuckPose CapturePose() => new(this, Position, Frame, Mirrored, Transform);

    public bool IntersectsShot(Point shot, double radius, SpriteManager sprites, in DuckPose pose)
    {
        // Kachna mezitím mohla odletět. Jednou připsaný zásah se ale nesmí opakovat.
        if (WasHit || Math.Abs(shot.X - pose.Position.X) > _settings.Radius + radius ||
            Math.Abs(shot.Y - pose.Position.Y) > _settings.Radius + radius)
            return false;

        Matrix toMask = pose.Transform.Invert() * Matrix.CreateTranslation(Anchor, Anchor);
        Point center = toMask.Transform(shot);
        if (radius <= 0)
            return sprites.IsOpaque(pose.Frame, pose.Mirrored, (int)Math.Floor(center.X), (int)Math.Floor(center.Y));

        // Při vzletu a odletu se počítá pouze viditelná část snímku.
        Rect sky = new Rect(0, 0, Width, SkyHeight).TransformToAABB(toMask);
        return sprites.IntersectsCircle(pose.Frame, pose.Mirrored, center, radius / _settings.DuckScale, sky);
    }

    public void Hit(double now)
    {
        WasHit = true;
        if (State == DuckState.Removed)
            return;
        State = DuckState.Hit;
        _hitAt = now;
        Frame = 15;
    }

    public void Scare(Point shot, double now)
    {
        if (State is not (DuckState.Flying or DuckState.Scared))
            return;

        Vector away = Position - shot;
        if (_settings.ScareDuration == 0 || _settings.ScareRadius == 0 || away.Length > _settings.ScareRadius)
            return;

        State = DuckState.Scared;
        _turnAt = now + _settings.ScareDuration;
        SetDirection(away.X < 0 ? -1 : 1, away.Y < 0 ? -1 : 1);
    }

    public void Update(double now, double dt, double speedBonus, Random random)
    {
        if (!IsActive)
        {
            UpdateFall(now, dt);
            return;
        }

        if (now >= _escapeAt)
        {
            State = DuckState.Escaping;
            _direction = new Vector(0, -1);
        }
        else if (State == DuckState.Spawning
            ? Position.Y <= SkyHeight - Math.Max(LaunchHeight, _settings.Radius)
            : now >= _turnAt)
        {
            Steer(now, random);
        }

        double speed = State switch
        {
            DuckState.Spawning or DuckState.Escaping => _settings.VerticalSpeed,
            DuckState.Scared => (_settings.Profiles[(int)Type].Speed + speedBonus) * _settings.ScareSpeedFactor,
            _ => _settings.Profiles[(int)Type].Speed + speedBonus
        };
        Position += _direction * (speed * dt);
        if (State == DuckState.Escaping && Position.Y <= -_settings.Radius)
            State = DuckState.Removed;
        else if (State is DuckState.Flying or DuckState.Scared)
            Bounce();

        Animate(now);
    }

    private void Steer(double now, Random random)
    {
        int x = random.Next(2) == 0 ? -1 : 1;
        int y = random.Next(-1, 2);
        if (random.NextDouble() < _settings.VerticalTurnChance)
            (x, y) = (0, -1);

        // V blízkosti kraje se kachna stáčí zpět do volného prostoru.
        if (Position.Y < TopTurnMargin)
        {
            y = 1;
            if (x == 0) x = 1;
        }
        if (Position.Y > SkyHeight - TurnMargin) y = -1;
        if (Position.X < TurnMargin) x = 1;
        if (Position.X > Width - TurnMargin) x = -1;

        State = DuckState.Flying;
        SetDirection(x, y);
        double interval = _settings.MinTurnInterval + random.NextDouble() * (_settings.MaxTurnInterval - _settings.MinTurnInterval);
        _turnAt = now + interval * _settings.Profiles[(int)Type].TurnFactor;
    }

    private void Bounce()
    {
        double x = Math.Clamp(Position.X, _settings.Radius, Width - _settings.Radius);
        double y = Math.Clamp(Position.Y, _settings.Radius, SkyHeight - _settings.Radius);
        if (x == Position.X && y == Position.Y)
            return;

        int dx = Math.Sign(_direction.X);
        int dy = Math.Sign(_direction.Y);
        if (x != Position.X) dx = -dx;
        if (y != Position.Y) dy = -dy;
        if (dx == 0 && dy > 0) dx = x < Width / 2 ? 1 : -1;
        Position = new Point(x, y);
        SetDirection(dx, dy);
    }

    private void SetDirection(int x, int y)
    {
        _direction = new Vector(x, y).Normalize();
        if (x != 0)
            Mirrored = x < 0;
        Frame = FlightRow + _wingFrame;
    }

    private int FlightRow => _direction.X == 0 ? 10 : _direction.Y == 0 ? 0 : 5;

    private void Animate(double now)
    {
        _wingFrame = FlightCycle[((int)(now / _settings.FrameDuration) + _phase) % FlightCycle.Length];
        Frame = FlightRow + _wingFrame;
    }

    private void UpdateFall(double now, double dt)
    {
        double fallAt = _hitAt + FallDelay;
        if (now < fallAt)
            return;

        State = DuckState.Falling;
        Frame = now < _hitAt + TumbleEnd ? 16 : 17;
        dt = Math.Min(dt, now - fallAt);
        Position = Position.WithY(Position.Y + _fallSpeed * dt + _settings.Gravity * dt * dt / 2);
        _fallSpeed += _settings.Gravity * dt;
        if (Position.Y >= SkyHeight + _settings.Radius)
            State = DuckState.Removed;
    }
}
