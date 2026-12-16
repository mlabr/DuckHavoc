using System;
using System.Collections.Generic;
using Avalonia;
using DuckHavoc.Models;

namespace DuckHavoc.Views;

// Pouze obrazová data. Snímky nesdílejí měnitelné objekty kachen ani nekopírují bitmapy.
internal readonly record struct DuckPose(DuckType Type, int Frame, bool Mirrored, Matrix Transform);

internal sealed class RenderedFrameHistory
{
    private const int Capacity = 60;
    private readonly DuckPose[][] _frames = new DuckPose[Capacity][];
    private readonly int[] _lengths = new int[Capacity];
    private int _next;
    public int Count { get; private set; }

    public ReadOnlySpan<DuckPose> Record(IReadOnlyList<Duck> ducks)
    {
        var buffer = _frames[_next];
        if (buffer == null || buffer.Length < ducks.Count)
            buffer = _frames[_next] = new DuckPose[Math.Max(16, ducks.Count * 2)];

        for (int i = 0; i < ducks.Count; i++)
        {
            var duck = ducks[i];
            buffer[i] = new DuckPose(duck.Type, duck.Frame, duck.Mirrored, duck.Transform);
        }

        _lengths[_next] = ducks.Count;
        _next = (_next + 1) % _frames.Length;
        Count = Math.Min(Count + 1, _frames.Length);
        return buffer.AsSpan(0, ducks.Count);
    }

    public ReadOnlySpan<DuckPose> GetFrame(int framesBack = 0)
    {
        if ((uint)framesBack >= Count)
            return [];
        int index = (_next - 1 - framesBack + _frames.Length) % _frames.Length;
        return _frames[index].AsSpan(0, _lengths[index]);
    }

    public void Clear() => _next = Count = 0;
}
