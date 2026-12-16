using System;

namespace DuckHavoc.Models;

internal enum DuckType { Green, Blue, Red, Gold, White }

internal readonly record struct DuckProfile(
    uint Color, double Speed, double TurnFactor, int Points, int Weight);

internal static class GameSettings
{
    // Všechny časy jsou v sekundách, vzdálenosti v logických pixelech.
    public const int Width = 800;
    public const int Height = 600;
    public const int HudHeight = 50;
    public const int SkyHeight = Height - HudHeight;
    public const double RoundDuration = 60;
    public const double MaxDeltaTime = 0.05;
    public const double WaveDuration = 10;
    public const double WaveSpeedBonus = 18;
    public static ReadOnlySpan<int> WaveCounts => [3, 4, 5, 7, 8, 10];
    public static readonly (DuckType Type, double X)[] OpeningDucks =
    [
        (DuckType.Green, 150),
        (DuckType.Blue, 400),
        (DuckType.Red, 650)
    ];

    // Pořadí odpovídá DuckType. Váhy se při losování automaticky sečtou.
    public static readonly DuckProfile[] Profiles =
    [
        //Color, Speed, TurnFactor, Points, Weight
        new(0x21B768, 195, 1.00,  100, 40), // zelená
        new(0x288AFF, 285, 1.40,  200, 22), // modrá
        new(0xFF4338, 195, 0.42,  300, 18), // červená
        new(0xFFC32E, 310, 1.00, 1000,  7), // zlatá
        new(0xFAFFFF, 195, 1.00, -500, 13)  // bílá
    ];

    public const int FrameSize = 320;
    public const int Anchor = FrameSize / 2;
    public const int AlphaThreshold = 100;
    public const double DuckScale = 0.32;
    public const double Radius = Anchor * DuckScale;
    public const double FrameDuration = 0.065;
    public static ReadOnlySpan<int> FlightCycle => [0, 1, 2, 3, 4, 3, 2, 1];

    public const double InitialSpawnDelay = 0.5;
    public const double SpawnInterval = 0.24;
    public const double SpawnMargin = 65;
    public const double LaunchHeight = 65;
    public const double VerticalSpeed = 150;//330
    public const double MinTurnInterval = 0.51;
    public const double MaxTurnInterval = 0.93;
    public const double VerticalTurnChance = 0.15;
    public const double TurnMargin = 140;
    public const double TopTurnMargin = 135;
    public const double MinFlightTime = 5.3;
    public const double MaxFlightTime = 8.2;
    public const double GoldFlightTime = 3;

    // Pro původní bodový zásah nastav HitRadius na 0 a AllowMultipleHits na false.
    public const double HitRadius = 25;
    public static readonly bool AllowMultipleHits = true;
    public static readonly bool ShowHitArea = false;
    public const double ScareRadius = 195;
    public const double ScareDuration = 0.42;
    public const double ScareSpeedFactor = 1.65;
    public const double FallDelay = 0.16;
    public const double TumbleEnd = 0.30;
    public const double Gravity = 1450;

    public const double MissPenalty = 1;
    public const double ComboTimeout = 1.5;
    public const int MaxMultiplier = 5;
    public const double TextDuration = 0.85;
    public const double TextRise = 30;
}
