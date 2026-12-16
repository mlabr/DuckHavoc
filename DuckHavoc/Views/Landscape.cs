using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using static DuckHavoc.Models.GameSettings;

namespace DuckHavoc.Views;

internal sealed class Landscape : IDisposable
{
    private enum Terrain { Meadow, Pond, Bank }
    private enum Horizon { Hills, Peaks, Pines, Thicket }
    private enum Edge { Open, Bush, Tree, Reeds }

    private sealed record Palette(uint Sky, uint Haze, uint Far, uint Near, uint Water,
        uint Grass, uint Leaf, uint Shadow, uint Sun);

    private static readonly Palette[] Palettes =
    [
        new(0x62B6EF, 0xA1DEEF, 0x78BBC6, 0x51A59B, 0x379FBA, 0x8AC955, 0x55A445, 0x297558, 0xFFE593),
        new(0x41B8CE, 0xA0E4D9, 0x72C2BD, 0x489F98, 0x2994A5, 0xAFD654, 0x6CB245, 0x257561, 0xFFE09A),
        new(0xAE96D3, 0xFFBB88, 0xC799A2, 0x897DA0, 0x777FB0, 0xC4A84E, 0x857E41, 0x43556A, 0xFFDB80),
        new(0xE08FB3, 0xFFC6AE, 0xD29AAB, 0x947EA0, 0x7787B8, 0xD49D69, 0x9E7067, 0x5D5274, 0xFFE3A0)
    ];

    private static readonly Rect Area = new(0, 0, Width, Height);
    private static readonly ImmutableSolidColorBrush Light = new(0x48FFFFFF);
    private static readonly ImmutableSolidColorBrush Mist = new(0x24FFFFFF);
    private static readonly ImmutableSolidColorBrush Shade = new(0x28142C4B);
    private static readonly Geometry Cloud = Geometry.Parse(
        "M0,0 L13,-10 30,-11 43,-25 67,-25 75,-17 84,-18 98,-6 112,-5 120,0 Z");
    private static readonly Geometry Wisp = Geometry.Parse(
        "M0,0 L18,-5 40,-5 53,-14 69,-14 83,-5 105,-5 122,0 Z");
    private static readonly Geometry Tuft = Geometry.Parse(
        "M-9,0 L-19,-16 -6,-8 -5,-21 1,-11 10,-25 7,-8 19,-14 10,0 Z");
    private static readonly Geometry Stems = Geometry.Parse(
        "M-9,0 L-22,-66 -19,-66 -6,0 Z M0,0 L5,-83 8,-83 3,0 Z M8,0 L23,-57 26,-57 11,0 Z");
    private static readonly Geometry Cattails = Geometry.Parse(
        "M-24,-59 L-28,-78 -25,-82 -20,-80 -16,-61 -19,-57 Z " +
        "M2,-77 L4,-98 8,-101 12,-97 10,-76 6,-73 Z M19,-52 L24,-69 29,-71 32,-67 27,-49 22,-48 Z");
    private static readonly ImmutableSolidColorBrush Brown = new(0xFF844B39);

    // Vlastní generátor nemění náhodnou posloupnost pro lety a výběr kachen.
    private static readonly Random Randomizer = new();
    private readonly Palette _colors;
    private readonly Terrain _terrain;
    private readonly RenderTargetBitmap _backdrop;
    private readonly List<(int X, int Y, double Scale, double Speed)> _clouds = [];
    private readonly List<(int X, int Y, double Scale, bool Reed)> _plants = [];
    private readonly List<(int X, int Y, int Width)> _ripples = [];
    private readonly IBrush _leaf;
    private readonly IBrush _shadow;

    public Landscape(Landscape? previous)
    {
        do
        {
            _colors = Palettes[Randomizer.Next(Palettes.Length)];
            _terrain = (Terrain)Randomizer.Next(3);
        } while (previous != null && previous._colors == _colors && previous._terrain == _terrain);

        _leaf = Ink(_colors.Leaf);
        _shadow = Ink(_colors.Shadow);
        int clouds = Randomizer.Next(4) switch { 0 => 0, 1 => 2, 2 => 3, _ => 4 };
        for (int i = 0; i < clouds; i++)
        {
            double scale = Randomizer.Next(55, 121) / 100.0;
            _clouds.Add((i * Width / clouds + Randomizer.Next(10, 85), Randomizer.Next(46, 147),
                scale, 4 + 4 * scale));
        }

        // Dvojnásobné rozlišení udrží ostré hrany i při největším zvětšení.
        _backdrop = new RenderTargetBitmap(new PixelSize(Width * 2, Height * 2));
        using var context = _backdrop.CreateDrawingContext();
        using var supersampling = context.PushTransform(Matrix.CreateScale(2, 2));
        DrawSky(context);
        DrawHorizon(context, (Horizon)Randomizer.Next(4));
        DrawGround(context);
        Edge left = PickEdge(true);
        Edge right = _terrain == Terrain.Pond && left == Edge.Open ? Edge.Reeds : PickEdge(left != Edge.Tree);
        if (Randomizer.Next(2) == 0)
            (left, right) = (right, left);
        DrawEdge(context, left, false);
        DrawEdge(context, right, true);
    }

    private Edge PickEdge(bool allowTree)
    {
        if (_terrain == Terrain.Pond)
            return Randomizer.Next(3) == 0 ? Edge.Open : Edge.Reeds;
        if (_terrain == Terrain.Bank && Randomizer.Next(3) == 0)
            return Edge.Reeds;
        return (Edge)Randomizer.Next(allowTree ? 3 : 2);
    }

    private static ImmutableSolidColorBrush Ink(uint rgb) => new(0xFF000000 | rgb);

    private static void Polygon(DrawingContext context, IBrush brush, params ReadOnlySpan<Point> vertices)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(vertices[0], true);
            foreach (Point point in vertices[1..])
                path.LineTo(point);
            path.EndFigure(true);
        }
        context.DrawGeometry(brush, null, shape);
    }

    private void DrawSky(DrawingContext context)
    {
        var sky = new ImmutableLinearGradientBrush(
            [new(0, Color.FromUInt32(0xFF000000 | _colors.Sky)), new(1, Color.FromUInt32(0xFF000000 | _colors.Haze))],
            startPoint: RelativePoint.TopLeft, endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));
        context.FillRectangle(sky, Area);
        int sun = Randomizer.Next(4);
        if (sun == 0)
            return;

        int x = Randomizer.Next(145, 216);
        if (sun == 2 || (sun == 3 && Randomizer.Next(2) == 0))
            x = Width - x;
        int y = Height - (sun == 3 ? 82 : Randomizer.Next(129, 166));
        using var offset = context.PushTransform(Matrix.CreateTranslation(x, y));
        var disk = Geometry.Parse("M-39,0 L-35,-17 -24,-31 -9,-38 9,-38 24,-31 35,-17 39,0 " +
            "35,17 24,31 9,38 -9,38 -24,31 -35,17 Z");
        using (context.PushTransform(Matrix.CreateScale(1.32, 1.32)))
            context.DrawGeometry(Mist, null, disk);
        context.DrawGeometry(Ink(_colors.Sun), null, disk);
        Polygon(context, Mist, new(-62, 9), new(-13, 9), new(-6, 13), new(-68, 13));
    }

    private void DrawHorizon(DrawingContext context, Horizon horizon)
    {
        // Siluety jsou nakreslené se základnou na souřadnici 514, těsně pod břehem.
        using var offset = context.PushTransform(Matrix.CreateTranslation(0, Height - 36 - 514));
        var far = Ink(_colors.Far);
        var near = Ink(_colors.Near);
        bool peaks = horizon == Horizon.Peaks;
        for (int x = -105; x < Width;)
        {
            int span = Randomizer.Next(135, 222);
            int top = x + span / 2;
            int y = peaks ? Randomizer.Next(425, 464) : Randomizer.Next(455, 479);
            int left = x - 65, right = x + span + 74;
            Polygon(context, far, new(left, 514), new(top, y), new(right, 514));
            if (peaks)
            {
                Polygon(context, Shade, new(top, y), new(top + 36, 514), new(right, 514));
                double snow = y + (514 - y) * 0.24;
                Polygon(context, Light, new(top, y), new(top + (right - top) * 0.24, snow),
                    new(top + 10, y + 9), new(top, y + 16), new(top - 11, y + 10),
                    new(top - (top - left) * 0.24, snow));
            }
            x += span;
        }

        // Spojitý obrys bližšího pásu krajiny.
        var ridge = new StreamGeometry();
        using (var path = ridge.Open())
        {
            path.BeginFigure(new Point(-30, 514), true);
            for (int x = -30; x < Width + 90;)
            {
                double y = 491 + 8 * Math.Sin(x * 0.019);
                path.LineTo(new Point(x, y));
                if (horizon == Horizon.Pines)
                {
                    int h = Randomizer.Next(14, 45);
                    path.LineTo(new Point(x + 6, y - h * 0.42));
                    path.LineTo(new Point(x + 2, y - h * 0.42));
                    path.LineTo(new Point(x + 11, y - h));
                    path.LineTo(new Point(x + 20, y - h * 0.42));
                    path.LineTo(new Point(x + 16, y - h * 0.42));
                    x += 22;
                }
                else if (horizon == Horizon.Thicket)
                {
                    double tip = y - Randomizer.Next(7, 19);
                    path.LineTo(new Point(x + 8, tip));
                    path.LineTo(new Point(x + 19, tip - 2));
                    x += Randomizer.Next(25, 34);
                }
                else
                    x += Randomizer.Next(44, 87);
            }
            path.LineTo(new Point(Width + 90, 514));
            path.EndFigure(true);
        }
        context.DrawGeometry(near, null, ridge);
    }

    private void DrawGround(DrawingContext context)
    {
        if (_terrain != Terrain.Meadow)
        {
            const int shore = Height - 41;
            context.FillRectangle(Ink(_colors.Water), new Rect(0, shore, Width, Height - shore));
            context.FillRectangle(Light, new Rect(0, shore, Width, 2));
            for (int x = 0; x < Width; x += Randomizer.Next(70, 150))
            {
                int y = Randomizer.Next(shore + 3, shore + 11);
                Polygon(context, Mist, new(x, y), new(x + 80, y), new(x + 65, y + 4), new(x + 5, y + 4));
            }
            for (int i = 0; i < 10; i++)
                _ripples.Add((45 + i * 77 + Randomizer.Next(-22, 22),
                    Randomizer.Next(shore + 6, _terrain == Terrain.Bank ? shore + 16 : Height - 4), Randomizer.Next(19, 64)));
            if (_terrain == Terrain.Pond)
                return;
        }

        int ground = Height - (_terrain == Terrain.Meadow ? 40 : 18);
        var grass = Ink(_colors.Grass);
        context.FillRectangle(grass, new Rect(0, ground, Width, Height - ground));
        for (int x = 0; x < Width; x += 15)
            Polygon(context, grass, new(x - 13, ground + 1), new(x, ground - Randomizer.Next(1, 10)),
                new(x + 14, ground + 1));
        for (int x = Randomizer.Next(87, 152); x < Width - 75; x += Randomizer.Next(60, 142))
        {
            int y = Randomizer.Next(ground + 7, Height);
            _plants.Add((x, y, Randomizer.Next(55, 104) * 0.01, false));
            if (Randomizer.Next(3) == 0)
            {
                Polygon(context, _shadow, new(x + 9, y), new(x + 16, y - 10), new(x + 28, y - 13),
                    new(x + 38, y - 6), new(x + 41, y));
                Polygon(context, Light, new(x + 9, y), new(x + 16, y - 10), new(x + 28, y - 13), new(x + 22, y - 4));
            }
            else if (Randomizer.Next(2) == 0)
            {
                for (int j = 0; j < 2; j++)
                {
                    int stem = x + 14 + j * 9;
                    int tip = y - Randomizer.Next(11, 24);
                    context.FillRectangle(_leaf, new Rect(stem - 1, tip, 2, y - tip));
                    Polygon(context, j == 0 ? Brushes.Gold : Brushes.Cornsilk, new(stem - 5, tip),
                        new(stem, tip - 5), new(stem + 5, tip), new(stem, tip + 5));
                }
            }
        }
    }

    private void DrawEdge(DrawingContext context, Edge edge, bool right)
    {
        if (edge == Edge.Open)
            return;
        if (edge == Edge.Reeds)
        {
            _plants.Add((right ? Width - 37 : 37, Height, Randomizer.Next(78, 105) * 0.01, true));
            return;
        }

        double scale = Randomizer.Next(80, 97) * 0.01;
        using var transform = context.PushTransform(new Matrix(right ? -scale : scale, 0, 0, scale,
            right ? Width : 0, Height));
        if (edge == Edge.Tree)
        {
            Polygon(context, Brown, new(-5, 0), new(7, -58), new(0, -180), new(21, -161),
                new(24, -120), new(72, -168), new(64, -143), new(27, -94), new(35, -20), new(62, 0));
            Polygon(context, Shade, new(13, -147), new(24, -120), new(27, -94), new(35, -20), new(62, 0), new(17, -8));
            using (context.PushTransform(new Matrix(1.28, 0, 0, 1.6, 0, -142)))
                DrawFoliage(context);
        }
        else
            DrawFoliage(context);
    }

    private void DrawFoliage(DrawingContext context)
    {
        Polygon(context, _shadow, new(-10, 0), new(-10, -59), new(24, -72), new(45, -63),
            new(54, -44), new(73, -45), new(88, -32), new(104, -5), new(66, 0), new(46, -5), new(25, 4));
        Polygon(context, _leaf, new(-10, -15), new(-10, -59), new(24, -72), new(45, -63),
            new(54, -44), new(73, -45), new(88, -32), new(71, -18), new(39, -25), new(21, -13));
        Polygon(context, Mist, new(-10, -32), new(-10, -59), new(24, -72), new(45, -63),
            new(27, -44), new(11, -47));
    }

    public void Draw(DrawingContext context, double time)
    {
        context.DrawImage(_backdrop, Area);
        foreach (var cloud in _clouds)
        {
            double x = (cloud.X + cloud.Speed * time + 150) % (Width + 150) - 150;
            using var move = context.PushTransform(new Matrix(cloud.Scale, 0, 0, cloud.Scale, x, cloud.Y));
            context.DrawGeometry(Light, null, cloud.X % 2 == 0 ? Cloud : Wisp);
        }
        foreach (var ripple in _ripples)
        {
            double w = ripple.Width * (0.5 + 0.5 * Math.Sin(2.4 * time + ripple.X));
            context.FillRectangle(Light, new Rect(ripple.X - w / 2, ripple.Y, w, 2));
        }
        foreach (var plant in _plants)
        {
            double sway = Math.Sin(2.1 * time + plant.X * 0.035) * (plant.Reed ? 0.05 : 0.14);
            using var move = context.PushTransform(new Matrix(plant.Scale, 0, sway, plant.Scale, plant.X, plant.Y));
            if (plant.Reed)
            {
                context.DrawGeometry(_shadow, null, Stems);
                context.DrawGeometry(Brown, null, Cattails);
                using var larger = context.PushTransform(Matrix.CreateScale(2, 2.4));
                context.DrawGeometry(_shadow, null, Tuft);
            }
            context.DrawGeometry(_leaf, null, Tuft);
        }
    }

    public void Dispose() => _backdrop.Dispose();
}
