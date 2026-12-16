using System;
using System.Collections.Generic;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Models;

internal sealed class ScoreManager
{
    private double _comboDeadline;

    public int Points { get; private set; }
    public int Shots { get; private set; }
    public int SuccessfulShots { get; private set; }
    public int Hits { get; private set; }
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public int Multiplier => Math.Clamp(Combo, 1, MaxMultiplier);
    public double Accuracy => Shots == 0 ? 0 : 100.0 * SuccessfulShots / Shots;

    public void ExpireCombo(double now)
    {
        if (now > _comboDeadline)
            Combo = 0;
    }

    public int RecordShot(List<DuckType> targets, double now)
    {
        Shots++;
        // Bílá ruší celý výstřel ještě před změnou skóre, statistik a rekordu comba.
        if (targets.Count == 0 || targets.Contains(DuckType.White))
        {
            Combo = 0;
            int penalty = targets.Count == 0 ? 0 : Profiles[(int)DuckType.White].Points;
            Points += penalty;
            return penalty;
        }

        ExpireCombo(now);
        SuccessfulShots++;
        Hits += targets.Count;
        // U souběžných zásahů získá dražší kachna vyšší násobitel bez ohledu na pořadí kreslení.
        targets.Sort(static (a, b) => Profiles[(int)a].Points.CompareTo(Profiles[(int)b].Points));
        int gain = 0;
        foreach (DuckType type in targets)
        {
            Combo++;
            gain += Profiles[(int)type].Points * Multiplier;
        }
        BestCombo = Math.Max(BestCombo, Combo);
        _comboDeadline = now + ComboTimeout;
        Points += gain;
        return gain;
    }
}
