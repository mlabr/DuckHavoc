using System;
using System.Collections.Generic;

namespace DuckHavoc.Models;

internal sealed class ScoreManager(GameSettings settings)
{
    private readonly Comparison<DuckType> _byPoints = (a, b) =>
        settings.Profiles[(int)a].Points.CompareTo(settings.Profiles[(int)b].Points);
    private double _comboDeadline;

    public long Points { get; private set; }
    public int Shots { get; private set; }
    public int SuccessfulShots { get; private set; }
    public int Hits { get; private set; }
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public int Multiplier => Math.Clamp(Combo, 1, settings.MaxMultiplier);
    public double Accuracy => Shots == 0 ? 0 : 100.0 * SuccessfulShots / Shots;

    public void ExpireCombo(double now)
    {
        if (now > _comboDeadline)
            Combo = 0;
    }

    public long RecordShot(List<DuckType> targets, double now)
    {
        Shots++;
        // Bílá ruší celý výstřel ještě před změnou skóre, statistik a rekordu comba.
        if (targets.Count == 0 || targets.Contains(DuckType.White))
        {
            Combo = 0;
            int penalty = targets.Count == 0 ? 0 : settings.Profiles[(int)DuckType.White].Points;
            Points += penalty;
            return penalty;
        }

        ExpireCombo(now);
        SuccessfulShots++;
        Hits += targets.Count;
        // U souběžných zásahů získá dražší kachna vyšší násobitel bez ohledu na pořadí kreslení.
        if (targets.Count > 1)
            targets.Sort(_byPoints);
        long gain = 0;
        foreach (DuckType type in targets)
        {
            Combo++;
            gain += settings.Profiles[(int)type].Points * Multiplier;
        }
        BestCombo = Math.Max(BestCombo, Combo);
        _comboDeadline = now + settings.ComboTimeout;
        Points += gain;
        return gain;
    }
}
