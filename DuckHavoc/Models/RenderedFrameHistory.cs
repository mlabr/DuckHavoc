using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace DuckHavoc.Models;

// Snímky zapisuje vykreslovací vlákno UI, přijímač HIP čte kopii zvoleného snímku.
internal sealed class RenderedFrameHistory(int latencyMs)
{
    private sealed class Frame
    {
        public long Timestamp;
        public DuckPose[] Poses = [];
        public int Count;
        public ReadOnlySpan<DuckPose> Visible => Poses.AsSpan(0, Count);
    }

    private readonly Lock _gate = new();
    private readonly LinkedList<Frame> _frames = new();
    private readonly long _retention = Stopwatch.Frequency * Math.Max(500, latencyMs) / 1000;
    private readonly long _delay = Stopwatch.Frequency * latencyMs / 1000;

    public long InputTime(long received) => received - _delay;

    // Vrácený pohled používá pouze UI do dalšího vykreslení.
    public ReadOnlySpan<DuckPose> Record(IReadOnlyList<Duck> ducks, long timestamp)
    {
        lock (_gate)
        {
            // Zachováme i snímek, který byl vidět na začátku časového okna.
            // Recyklujeme uzly i pole, takže počet snímků se přizpůsobí frekvenci monitoru.
            LinkedListNode<Frame>? reusable = null;
            while (_frames.First?.Next is { } second && second.Value.Timestamp <= timestamp - _retention)
            {
                reusable = _frames.First;
                _frames.RemoveFirst();
            }

            var node = reusable ?? new LinkedListNode<Frame>(new Frame());
            var frame = node.Value;
            if (frame.Poses.Length < ducks.Count)
                frame.Poses = new DuckPose[Math.Max(16, ducks.Count * 2)];
            if (frame.Count > ducks.Count)
                Array.Clear(frame.Poses, ducks.Count, frame.Count - ducks.Count);

            for (int i = 0; i < ducks.Count; i++)
                frame.Poses[i] = ducks[i].CapturePose();

            frame.Count = ducks.Count;
            frame.Timestamp = timestamp;
            _frames.AddLast(node);
            return frame.Visible;
        }
    }

    public ReadOnlySpan<DuckPose> Latest()
    {
        lock (_gate)
            return _frames.Last is { } last ? last.Value.Visible : [];
    }

    public DuckPose[]? Find(long inputTime)
    {
        lock (_gate)
        {
            for (var node = _frames.Last; node != null; node = node.Previous)
            {
                if (node.Value.Timestamp <= inputTime)
                    return node.Value.Visible.ToArray();
            }
            return null;
        }
    }

    public void Clear()
    {
        lock (_gate)
            _frames.Clear();
    }
}
