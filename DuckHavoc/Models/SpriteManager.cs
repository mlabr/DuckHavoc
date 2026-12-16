using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Models;

internal sealed class SpriteManager : IDisposable
{
    private readonly record struct Crop(int Left, int Right, int Top, int Bottom, int X, int Y);

    // Pravý a dolní okraj do výřezu nepatří. X a Y jsou kotvy v původním PNG.
    private static readonly Crop[] Crops =
    [
        new(23, 286, 102, 300, 152, 165),
        new(301, 561, 102, 262, 428, 165),
        new(574, 840, 103, 210, 704, 165),
        new(855, 1116, 71, 210, 980, 165),
        new(1133, 1395, 5, 210, 1257, 165),

        new(42, 270, 319, 571, 151, 437),
        new(316, 546, 320, 535, 429, 437),
        new(561, 825, 320, 514, 706, 437),
        new(868, 1101, 320, 515, 982, 437),
        new(1150, 1380, 287, 515, 1261, 437),

        new(37, 257, 589, 785, 148, 705),
        new(302, 544, 592, 777, 424, 705),
        new(556, 845, 592, 777, 701, 705),
        new(851, 1114, 592, 778, 981, 705),
        new(1132, 1387, 575, 781, 1258, 705),

        new(12, 290, 840, 1060, 152, 958),
        new(314, 549, 864, 1029, 432, 953),
        new(630, 793, 843, 1092, 710, 965)
    ];

    private static readonly Vector Dpi = new(96, 96);
    private readonly Bitmap[,,] _images = new Bitmap[Colors.Length, Crops.Length, 2];
    // Přebarvení nemění alfu, masky proto sdílejí všechny druhy.
    private readonly bool[,][] _masks = new bool[Crops.Length, 2][];

    public SpriteManager()
    {
        using var stream = AssetLoader.Open(new Uri("avares://DuckHavoc/Assets/ducks.png"));
        using var sheet = new Bitmap(stream);
        if (sheet.PixelSize != new PixelSize(1402, 1122))
            throw new InvalidOperationException("Obrázek ducks.png musí mít velikost 1402 × 1122 px.");

        byte[] source = ReadPixels(sheet);
        byte[] right = new byte[FrameSize * FrameSize * 4];
        byte[] left = new byte[right.Length];
        try
        {
            for (int frame = 0; frame < Crops.Length; frame++)
                PrepareFrame(frame, source, sheet.PixelSize.Width, right, left);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public Bitmap GetImage(DuckType type, int frame, bool mirrored = false) =>
        _images[(int)type, frame, mirrored ? 1 : 0];

    public bool IsOpaque(int frame, bool mirrored, int x, int y) =>
        (uint)x < FrameSize && (uint)y < FrameSize && _masks[frame, mirrored ? 1 : 0][y * FrameSize + x];

    public bool IntersectsCircle(int frame, bool mirrored, Point center, double radius, Rect visible)
    {
        bool[] mask = _masks[frame, mirrored ? 1 : 0];
        int top = Math.Max(0, (int)Math.Floor(Math.Max(visible.Top, center.Y - radius)));
        int bottom = Math.Min(FrameSize, (int)Math.Ceiling(Math.Min(visible.Bottom, center.Y + radius)));

        // Pro každý řádek stačí ověřit úsek masky, do kterého zasahuje kruh.
        // Vzdálenost měříme od nejbližšího okraje pixelu, aby se započítal i částečný překryv.
        for (int y = top; y < bottom; y++)
        {
            double dy = Math.Clamp(center.Y, y, y + 1) - center.Y;
            double halfWidth = Math.Sqrt(Math.Max(0, radius * radius - dy * dy));
            int left = Math.Max(0, (int)Math.Floor(Math.Max(visible.Left, center.X - halfWidth)));
            int right = Math.Min(FrameSize, (int)Math.Ceiling(Math.Min(visible.Right, center.X + halfWidth)));
            if (left < right && mask.AsSpan(y * FrameSize + left, right - left).Contains(true))
                return true;
        }
        return false;
    }

    private static byte[] ReadPixels(Bitmap sheet)
    {
        // Avalonia převede nativní formát platformy na BGRA s oddělenou alfou.
        using var buffer = new WriteableBitmap(sheet.PixelSize, Dpi, PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using var pixels = buffer.Lock();
        sheet.CopyPixels(pixels);
        int stride = sheet.PixelSize.Width * 4;
        byte[] data = new byte[stride * sheet.PixelSize.Height];
        for (int y = 0; y < sheet.PixelSize.Height; y++)
            Marshal.Copy(pixels.Address + y * pixels.RowBytes, data, y * stride, stride);
        return data;
    }

    private void PrepareFrame(int frame, byte[] source, int width, byte[] right, byte[] left)
    {
        Crop crop = Crops[frame];
        var normalMask = _masks[frame, 0] = new bool[FrameSize * FrameSize];
        var mirrorMask = _masks[frame, 1] = new bool[FrameSize * FrameSize];
        Array.Clear(right);
        Array.Clear(left);

        // Výřez připravíme jednou. Pro každou barvu přepíšeme pouze viditelné pixely.
        for (int y = crop.Top; y < crop.Bottom; y++)
        {
            for (int x = crop.Left; x < crop.Right; x++)
            {
                int i = (y * width + x) * 4;
                if (source[i + 3] < AlphaThreshold)
                    continue;

                int row = (Anchor + y - crop.Y) * FrameSize;
                int u = Anchor + x - crop.X;
                normalMask[row + u] = mirrorMask[row + FrameSize - 1 - u] = true;
            }
        }

        for (int kind = 0; kind < Colors.Length; kind++)
        {
            for (int y = crop.Top; y < crop.Bottom; y++)
            {
                int row = (Anchor + y - crop.Y) * FrameSize;
                for (int x = crop.Left; x < crop.Right; x++)
                {
                    int u = Anchor + x - crop.X;
                    if (!normalMask[row + u])
                        continue;

                    int i = (y * width + x) * 4;
                    int dst = (row + u) * 4;
                    int mirrored = (row + FrameSize - 1 - u) * 4;
                    PaintPixel(source, i, right, dst, (DuckType)kind);
                    right.AsSpan(dst, 4).CopyTo(left.AsSpan(mirrored, 4));
                }
            }
            _images[kind, frame, 0] = CreateBitmap(right);
            _images[kind, frame, 1] = CreateBitmap(left);
        }
    }

    private static void PaintPixel(byte[] source, int i, byte[] output, int dst, DuckType type)
    {
        int b = source[i], g = source[i + 1], r = source[i + 2], a = source[i + 3];
        bool white = type == DuckType.White;
        // Zachováme oranžový zobák a nohy, oči a světlé špičky peří.
        bool keep = (r > 170 && g < 170 && b < 65) || r + g + b < 48
            || (!white && r > 190 && g > 180 && b > 150);
        if (!keep)
        {
            double light = Math.Min(1, (r + g + b) / 690.0);
            double factor = white ? 0.72 + light * 0.28 : 0.50 + light * 0.68;
            if (g > r * 1.25 && g > b) factor = 1;
            if (b > r && b > g && b < 100) factor = white ? 0.67 : 0.32;
            uint color = Colors[(int)type];
            r = Math.Min(255, (int)Math.Round((color >> 16) * factor));
            g = Math.Min(255, (int)Math.Round(((color >> 8) & 255) * factor));
            b = Math.Min(255, (int)Math.Round((color & 255) * factor));
        }

        // Výstup má přednásobenou alfu pro správné vyhlazení obrysu při škálování.
        output[dst] = (byte)((b * a + 127) / 255);
        output[dst + 1] = (byte)((g * a + 127) / 255);
        output[dst + 2] = (byte)((r * a + 127) / 255);
        output[dst + 3] = (byte)a;
    }

    private static Bitmap CreateBitmap(byte[] data)
    {
        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, handle.AddrOfPinnedObject(),
                new PixelSize(FrameSize, FrameSize), Dpi, FrameSize * 4);
        }
        finally
        {
            handle.Free();
        }
    }

    public void Dispose()
    {
        foreach (Bitmap? image in _images)
            image?.Dispose();
        Array.Clear(_images);
    }
}
