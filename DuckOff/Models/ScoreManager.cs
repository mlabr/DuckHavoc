using System;
using static DuckOff.Models.GameSettings;

namespace DuckOff.Models;

internal sealed class ScoreManager
{
    private double _comboDeadline;

    public int Points { get; private set; }
    public int Shots { get; private set; }
    public int Hits { get; private set; }
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public int Multiplier => Math.Clamp(Combo, 1, MaxMultiplier);
    public double Accuracy => Shots == 0 ? 0 : 100.0 * Hits / Shots;

    public void ExpireCombo(double now)
    {
        if (now > _comboDeadline)
            Combo = 0;
    }

    public int RecordShot(DuckType? target, double now)
    {
        Shots++;
        ExpireCombo(now);
        if (target is null or DuckType.White)
        {
            Combo = 0;
        }
        else
        {
            Hits++;
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            _comboDeadline = now + ComboTimeout;
        }

        int gain = target is { } type ? Profiles[(int)type].Points * Multiplier : 0;
        Points += gain;
        return gain;
    }
}
