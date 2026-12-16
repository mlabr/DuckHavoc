using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.Json;

namespace DuckHavoc.Models;

internal enum DuckType { Green, Blue, Red, Gold, White }

internal readonly record struct DuckProfile(double Speed, double TurnFactor, int Points, int Weight);

internal sealed class GameSettings
{
    // Rozměry plátna a formát dodaných snímků jsou společné pro všechny partie.
    public const int Width = 800;
    public const int Height = 600;
    public const int HudHeight = 50;
    public const int SkyHeight = Height - HudHeight;
    public const int FrameSize = 320;
    public const int Anchor = FrameSize / 2;
    public const int AlphaThreshold = 100;
    public const double MaxDeltaTime = 0.05;
    public const double SpawnMargin = 65;
    public const double LaunchHeight = 65;
    public const double TurnMargin = 140;
    public const double TopTurnMargin = 135;
    public const double FallDelay = 0.16;
    public const double TumbleEnd = 0.30;
    public const double TextRise = 30;
    public static ReadOnlySpan<int> FlightCycle => [0, 1, 2, 3, 4, 3, 2, 1];
    public static ReadOnlySpan<uint> Colors => [0x21B768, 0x288AFF, 0xFF4338, 0xFFC32E, 0xFAFFFF];
    public static readonly (DuckType Type, double X)[] OpeningDucks =
    [
        (DuckType.Green, 150),
        (DuckType.Blue, 400),
        (DuckType.Red, 650)
    ];

    public bool HipEnabled { get; }
    public int HipLatencyMs { get; }
    public IPAddress Address { get; } = IPAddress.Loopback;
    public int Port { get; }

    // Časy jsou v sekundách, vzdálenosti v logických pixelech.
    public double RoundTimeSeconds { get; }
    public double WaveDuration { get; }
    public double WaveSpeedBonus { get; }
    public int[] WaveCounts { get; } = [3, 4, 5, 7, 8, 10];
    public double DuckScale { get; }
    public double Radius => Anchor * DuckScale;
    public double FrameDuration { get; }
    public double InitialSpawnDelay { get; }
    public double SpawnInterval { get; }
    public double VerticalSpeed { get; }
    public double MinTurnInterval { get; }
    public double MaxTurnInterval { get; }
    public double VerticalTurnChance { get; }
    public double MinFlightTime { get; }
    public double MaxFlightTime { get; }
    public double GoldFlightTime { get; }
    public double HitRadius { get; }
    public bool AllowMultipleHits { get; }
    public bool ShowHitArea { get; }
    public double ScareRadius { get; }
    public double ScareDuration { get; }
    public double ScareSpeedFactor { get; }
    public double Gravity { get; }
    public double MissPenalty { get; }
    public double ComboTimeout { get; }
    public int MaxMultiplier { get; }
    public double TextDuration { get; }
    public DuckProfile[] Profiles { get; }
    public bool HasWarning { get; private set; }

    public static GameSettings Load(string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "settings.json");
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new JsonException("Očekáván objekt nastavení.");
            return new GameSettings(document.RootElement);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning("Nelze načíst {0}: {1}", path, ex.Message);
            return new GameSettings(default) { HasWarning = true };
        }
    }

    private GameSettings(JsonElement root)
    {
        HipEnabled = Flag(root, "hipEnabled", true);
        HipLatencyMs = (int)Number(root, "hipLatencyMs", 0, 0, 1000, true);
        Port = (int)Number(root, "port", 45101, 1, 65535, true);
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("ip", out var ip))
        {
            if (ip.ValueKind == JsonValueKind.String && IPAddress.TryParse(ip.GetString(), out var address))
                Address = address;
            else
                HasWarning = true;
        }

        RoundTimeSeconds = Number(root, "roundTimeSeconds", 60, 1, 3600);
        WaveDuration = Number(root, "waveDuration", 10, 0.1, 3600);
        WaveSpeedBonus = Number(root, "waveSpeedBonus", 18, 0, 500);
        DuckScale = Number(root, "duckScale", 0.32, 0.02, 1.5);
        FrameDuration = Number(root, "frameDuration", 0.065, 0.001, 10);
        InitialSpawnDelay = Number(root, "initialSpawnDelay", 0.5, 0, 60);
        SpawnInterval = Number(root, "spawnInterval", 0.24, 0.01, 60);
        VerticalSpeed = Number(root, "verticalSpeed", 150, 1, 2000);
        MinTurnInterval = Number(root, "minTurnInterval", 0.51, 0.01, 60);
        MaxTurnInterval = Number(root, "maxTurnInterval", Math.Max(0.93, MinTurnInterval), MinTurnInterval, 60);
        VerticalTurnChance = Number(root, "verticalTurnChance", 0.15, 0, 1);
        MinFlightTime = Number(root, "minFlightTime", 5.3, 0.1, 3600);
        MaxFlightTime = Number(root, "maxFlightTime", Math.Max(8.2, MinFlightTime), MinFlightTime, 3600);
        GoldFlightTime = Number(root, "goldFlightTime", 3, 0.1, 3600);
        HitRadius = Number(root, "hitRadius", 25, 0, Width);
        AllowMultipleHits = Flag(root, "allowMultipleHits", true);
        ShowHitArea = Flag(root, "showHitArea", false);
        ScareRadius = Number(root, "scareRadius", 195, 0, 1000);
        ScareDuration = Number(root, "scareDuration", 0.42, 0, 60);
        ScareSpeedFactor = Number(root, "scareSpeedFactor", 1.65, 1, 10);
        Gravity = Number(root, "gravity", 1450, 1, 10000);
        MissPenalty = Number(root, "missPenalty", 1, 0, 3600);
        ComboTimeout = Number(root, "comboTimeout", 1.5, 0, 60);
        MaxMultiplier = (int)Number(root, "maxMultiplier", 5, 1, 100, true);
        TextDuration = Number(root, "textDuration", 0.85, 0.01, 10);

        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("waveCounts", out var waves))
        {
            if (waves.ValueKind == JsonValueKind.Array && waves.GetArrayLength() is > 0 and <= 100)
            {
                var counts = new int[waves.GetArrayLength()];
                int i = 0;
                foreach (var item in waves.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out int count) || count is < 1 or > 100)
                        break;
                    counts[i++] = count;
                }
                if (i == counts.Length)
                    WaveCounts = counts;
                else
                    HasWarning = true;
            }
            else
                HasWarning = true;
        }

        var ducks = Section(root, "ducks");
        Profiles =
        [
            Profile("green", 195, 1, 100, 40),
            Profile("blue", 285, 1.4, 200, 22),
            Profile("red", 195, 0.42, 300, 18),
            Profile("gold", 310, 1, 1000, 7),
            Profile("white", 195, 1, -500, 13)
        ];
        if (Array.TrueForAll(Profiles, p => p.Weight == 0))
        {
            HasWarning = true;
            Profiles[0] = Profiles[0] with { Weight = 1 };
        }

        DuckProfile Profile(string key, double speed, double turn, int points, int weight)
        {
            var profile = Section(ducks, key);
            return new DuckProfile(
                Number(profile, "speed", speed, 1, 2000),
                Number(profile, "turnFactor", turn, 0.01, 100),
                (int)Number(profile, "points", points, points < 0 ? -100000 : 1, points < 0 ? -1 : 100000, true),
                (int)Number(profile, "weight", weight, 0, 100000, true));
        }
    }

    private JsonElement Section(JsonElement parent, string key)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(key, out var value))
            return default;
        if (value.ValueKind == JsonValueKind.Object)
            return value;
        HasWarning = true;
        return default;
    }

    private double Number(JsonElement parent, string key, double fallback, double min, double max, bool integer = false)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(key, out var value))
            return fallback;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double n)
            && n >= min && n <= max && (!integer || Math.Truncate(n) == n))
            return n;
        HasWarning = true;
        return fallback;
    }

    private bool Flag(JsonElement root, string key, bool fallback)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(key, out var value))
            return fallback;
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return value.GetBoolean();
        HasWarning = true;
        return fallback;
    }
}
