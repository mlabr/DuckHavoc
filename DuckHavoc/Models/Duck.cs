using System;
using Avalonia;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Models;

internal enum DuckState { Spawning, Flying, Scared, Escaping, Hit, Falling, Removed }

internal sealed class Duck
{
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
    public int Frame { get; private set; }

    public Duck(DuckType type, double x, double now, Random random)
    {
        Type = type;
        Position = new Point(x, Math.Max(Height, SkyHeight + Radius));
        _phase = random.Next(FlightCycle.Length);
        _escapeAt = now + (type == DuckType.Gold
            ? GoldFlightTime
            : MinFlightTime + random.NextDouble() * (MaxFlightTime - MinFlightTime));
        Animate(now);
    }

    // Počátek lokálních souřadnic leží v kotvě. Pro kreslení i zásah
    // používáme stejnou transformaci a stejný (případně zrcadlený) snímek.
    public Matrix Transform
    {
        get
        {
            if (_direction.Y <= 0 || !IsActive)
                return new Matrix(DuckScale, 0, 0, DuckScale, Position.X, Position.Y);

            double turn = Mirrored ? -DuckScale : DuckScale;
            return new Matrix(0, turn, -turn, 0, Position.X, Position.Y);
        }
    }

    public bool IntersectsShot(Point shot, double radius, SpriteManager sprites)
    {
        if (!IsActive || Math.Abs(shot.X - Position.X) > Radius + radius ||
            Math.Abs(shot.Y - Position.Y) > Radius + radius)
            return false;

        Matrix toMask = Transform.Invert() * Matrix.CreateTranslation(Anchor, Anchor);
        Point center = toMask.Transform(shot);
        if (radius <= 0)
            return sprites.IsOpaque(Frame, Mirrored, (int)Math.Floor(center.X), (int)Math.Floor(center.Y));

        // Při vzletu a odletu se počítá pouze viditelná část snímku.
        Rect sky = new Rect(0, 0, Width, SkyHeight).TransformToAABB(toMask);
        return sprites.IntersectsCircle(Frame, Mirrored, center, radius / DuckScale, sky);
    }

    public void Hit(double now)
    {
        State = DuckState.Hit;
        _hitAt = now;
        Frame = 15;
    }

    public void Scare(Point shot, double now)
    {
        if (State is not (DuckState.Flying or DuckState.Scared))
            return;

        Vector away = Position - shot;
        if (away.Length > ScareRadius)
            return;

        State = DuckState.Scared;
        _turnAt = now + ScareDuration;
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
            ? Position.Y <= SkyHeight - Math.Max(LaunchHeight, Radius)
            : now >= _turnAt)
        {
            Steer(now, random);
        }

        double speed = State switch
        {
            DuckState.Spawning or DuckState.Escaping => VerticalSpeed,
            DuckState.Scared => (Profiles[(int)Type].Speed + speedBonus) * ScareSpeedFactor,
            _ => Profiles[(int)Type].Speed + speedBonus
        };
        Position += _direction * (speed * dt);
        if (State == DuckState.Escaping && Position.Y <= -Radius)
            State = DuckState.Removed;
        else if (State is DuckState.Flying or DuckState.Scared)
            Bounce();

        Animate(now);
    }

    private void Steer(double now, Random random)
    {
        int x = random.Next(2) == 0 ? -1 : 1;
        int y = random.Next(-1, 2);
        if (random.NextDouble() < VerticalTurnChance)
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
        double interval = MinTurnInterval + random.NextDouble() * (MaxTurnInterval - MinTurnInterval);
        _turnAt = now + interval * Profiles[(int)Type].TurnFactor;
    }

    private void Bounce()
    {
        double x = Math.Clamp(Position.X, Radius, Width - Radius);
        double y = Math.Clamp(Position.Y, Radius, SkyHeight - Radius);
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
        _wingFrame = FlightCycle[((int)(now / FrameDuration) + _phase) % FlightCycle.Length];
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
        Position = Position.WithY(Position.Y + _fallSpeed * dt + Gravity * dt * dt / 2);
        _fallSpeed += Gravity * dt;
        if (Position.Y >= SkyHeight + Radius)
            State = DuckState.Removed;
    }
}
