using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

// A plant that is fully determined by its seed, so a finished one can be redrawn from a single number.
// Coordinates are in plant units: the base is (0, 0), y points up and a full plant is about 1 unit tall.
class Plant
{
    // Everything that blooms does so after this point, so the best part comes at the end of the break.
    private const double BloomStart = 0.82;

    private class Shape
    {
        public bool IsPetal;
        public double X, Y;          // start of a stem, or the point a petal grows from
        public double X2, Y2;        // end of a stem
        public double Angle;         // petal direction in radians, 0 = right, PI/2 = up
        public double Length, Width; // petal size; Width is also the stem thickness
        public Color Color;
        public double Start, End;    // growth progress (0..1) during which this shape appears
    }

    private class Palette
    {
        public string Name;
        public Color Stem, Leaf, Bloom, Bloom2, Center;
    }

    private static readonly Palette[] Palettes =
    {
        MakePalette("Coral", 0x5B8C5A, 0x7DBE72, 0xFF7F6B, 0xFFB199, 0xFFE08A),
        MakePalette("Moonlit", 0x5E7F8C, 0x7FB3B8, 0xDDE7FF, 0xA9BEFF, 0xFFF3B0),
        MakePalette("Violet", 0x5A7D5A, 0x83B874, 0xB48CFF, 0xD9C2FF, 0xFFD166),
        MakePalette("Sunset", 0x7A6A45, 0xA7B35C, 0xFF9F43, 0xFF5E78, 0x7A3B2E),
        MakePalette("Rose", 0x4F8060, 0x74B48A, 0xFF6FA5, 0xFFC1DA, 0xFFE9A8),
        MakePalette("Lagoon", 0x3F8576, 0x5CC4A4, 0x4DD8E6, 0xA5F2E3, 0xFFF1A6),
    };

    // One break in twelve grows a golden plant.
    private static readonly Palette Golden =
        MakePalette("Golden", 0xA98338, 0xD9B64C, 0xFFD700, 0xFFF2A8, 0xFFFFFF);

    private readonly List<Shape> shapes = new List<Shape>();
    private readonly Random random;
    private readonly Palette palette;

    public int Seed { get; }
    public string Name { get; }

    public Plant(int seed)
    {
        Seed = seed;
        random = new Random(seed);

        int kind = random.Next(5);
        int paletteIndex = random.Next(Palettes.Length);
        palette = random.Next(12) == 0 ? Golden : Palettes[paletteIndex];

        string kindName;
        switch (kind)
        {
            case 0: kindName = "blossom tree"; BuildTree(); break;
            case 1: kindName = "fern"; BuildFern(); break;
            case 2: kindName = "sunflower"; BuildSunflower(); break;
            case 3: kindName = "bellflower"; BuildBellflower(); break;
            default: kindName = "wildflowers"; BuildWildflowers(); break;
        }

        Name = palette.Name + " " + kindName;
    }

    public void Draw(Graphics g, float baseX, float baseY, float size, double progress)
    {
        foreach (Shape shape in shapes)
        {
            double grown = (progress - shape.Start) / (shape.End - shape.Start);
            if (grown <= 0)
                continue;

            grown = Math.Min(grown, 1);
            grown = grown * (2 - grown); // ease out

            float x = baseX + (float)shape.X * size;
            float y = baseY - (float)shape.Y * size;

            if (shape.IsPetal)
                DrawPetal(g, shape, x, y, size * (float)grown);
            else
                DrawStem(g, shape, x, y, size, (float)grown);
        }
    }

    private static void DrawStem(Graphics g, Shape shape, float x, float y, float size, float grown)
    {
        float dx = (float)(shape.X2 - shape.X) * size * grown;
        float dy = -(float)(shape.Y2 - shape.Y) * size * grown;

        using var pen = new Pen(shape.Color, Math.Max(1f, (float)shape.Width * size))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(pen, x, y, x + dx, y + dy);
    }

    private static void DrawPetal(Graphics g, Shape shape, float x, float y, float size)
    {
        float length = (float)shape.Length * size;
        float half = (float)shape.Width * size / 2;
        if (length < 0.5f)
            return;

        float cos = (float)Math.Cos(shape.Angle);
        float sin = -(float)Math.Sin(shape.Angle);

        PointF At(float along, float side) =>
            new PointF(x + along * cos - side * sin, y + along * sin + side * cos);

        using var path = new GraphicsPath();
        path.AddBezier(At(0, 0), At(length * 0.3f, half * 1.33f), At(length * 0.8f, half * 1.33f), At(length, 0));
        path.AddBezier(At(length, 0), At(length * 0.8f, -half * 1.33f), At(length * 0.3f, -half * 1.33f), At(0, 0));

        using var brush = new SolidBrush(shape.Color);
        g.FillPath(brush, path);
    }

    private void BuildTree()
    {
        Branch(0, 0, Math.PI / 2, 0.27, 0.035, 0, 0);
    }

    private void Branch(double x, double y, double angle, double length, double width, double start, int depth)
    {
        double x2 = x + Math.Cos(angle) * length;
        double y2 = y + Math.Sin(angle) * length;
        double end = start + 0.14;
        Stem(x, y, x2, y2, width, start, end);

        if (depth >= 2)
            Petal(x2, y2, angle + Between(-1.2, 1.2), 0.05, 0.028, palette.Leaf, end, end + 0.08);

        if (depth == 5)
        {
            double open = Between(BloomStart, 0.93);
            Flower(x2, y2, 5, 0.032, 0.022, open, open + 0.06);
            return;
        }

        double spread = Between(0.3, 0.5);
        Branch(x2, y2, angle + spread, length * Between(0.7, 0.84), width * 0.66, end - 0.01, depth + 1);
        Branch(x2, y2, angle - spread, length * Between(0.7, 0.84), width * 0.66, end - 0.01, depth + 1);
    }

    private void BuildFern()
    {
        int fronds = random.Next(5, 8);
        for (int i = 0; i < fronds; i++)
        {
            double lean = -1 + 2.0 * i / (fronds - 1);
            double angle = Math.PI / 2 - lean * 0.75 + Between(-0.08, 0.08);
            double bend = -lean * Between(0.05, 0.09);
            double start = Between(0, 0.2);
            double step = Between(0.055, 0.068);
            double x = 0, y = 0;

            const int joints = 16;
            for (int j = 0; j < joints; j++)
            {
                double x2 = x + Math.Cos(angle) * step;
                double y2 = y + Math.Sin(angle) * step;
                double from = start + 0.55 * j / joints;
                Stem(x, y, x2, y2, 0.009 * (1 - 0.7 * j / joints), from, from + 0.05);

                double leaf = 0.13 * Math.Sin(Math.PI * (j + 2) / (joints + 3));
                Petal(x2, y2, angle + 1.05, leaf, leaf * 0.26, palette.Leaf, from + 0.03, from + 0.16);
                Petal(x2, y2, angle - 1.05, leaf, leaf * 0.26, palette.Leaf, from + 0.03, from + 0.16);

                x = x2;
                y = y2;
                angle += bend;
            }

            double open = Between(BloomStart, 0.92);
            Flower(x, y, 6, 0.05, 0.026, open, open + 0.07);
        }
    }

    private void BuildSunflower()
    {
        double lean = Between(-0.05, 0.05);
        double x = 0, y = 0, angle = Math.PI / 2;

        const int joints = 10;
        for (int j = 0; j < joints; j++)
        {
            double x2 = x + Math.Cos(angle) * 0.068;
            double y2 = y + Math.Sin(angle) * 0.068;
            double from = 0.45 * j / joints;
            Stem(x, y, x2, y2, 0.02, from, from + 0.06);

            if (j >= 2 && j <= 7)
            {
                double side = j % 2 == 0 ? 1 : -1;
                Petal(x2, y2, Math.PI / 2 - side * Between(0.8, 1.15), 0.2, 0.1, palette.Leaf, from + 0.06, from + 0.3);
            }

            x = x2;
            y = y2;
            angle += lean;
        }

        for (int ring = 0; ring < 2; ring++)
        {
            const int petals = 18;
            for (int i = 0; i < petals; i++)
            {
                double open = BloomStart + ring * 0.04 + 0.05 * i / petals;
                Petal(x, y, 2 * Math.PI * (i + ring * 0.5) / petals, 0.27 - ring * 0.04, 0.06,
                    ring == 0 ? palette.Bloom : palette.Bloom2, open, open + 0.08);
            }
        }

        // Seeds in the spiral real sunflowers use: each one turns by the golden angle.
        for (int i = 0; i < 150; i++)
        {
            double radius = 0.0095 * Math.Sqrt(i);
            double turn = i * 2.399963;
            double from = 0.5 + 0.3 * i / 150;
            Dot(x + Math.Cos(turn) * radius, y + Math.Sin(turn) * radius, 0.014,
                i % 3 == 0 ? palette.Center : palette.Stem, from, from + 0.03);
        }
    }

    private void BuildBellflower()
    {
        int stalks = random.Next(3, 6);
        for (int i = 0; i < stalks; i++)
        {
            double side = i - (stalks - 1) / 2.0;
            double angle = Math.PI / 2 - side * 0.2;
            double bend = -side * 0.02;
            double step = Between(0.05, 0.066);
            double start = Between(0, 0.15);
            double x = side * 0.03, y = 0;

            const int joints = 14;
            for (int j = 0; j < joints; j++)
            {
                double x2 = x + Math.Cos(angle) * step;
                double y2 = y + Math.Sin(angle) * step;
                double from = start + 0.5 * j / joints;
                Stem(x, y, x2, y2, 0.011 * (1 - 0.5 * j / joints), from, from + 0.06);

                double turn = j % 2 == 0 ? 1 : -1;
                if (j < 5)
                {
                    Petal(x2, y2, angle + turn * 0.7, 0.15, 0.045, palette.Leaf, from + 0.05, from + 0.25);
                }
                else
                {
                    double open = BloomStart + 0.09 * (j - 5) / (joints - 5);
                    double size = 0.085 * (1 - 0.45 * (j - 5) / (joints - 5));
                    double droop = angle + turn * 1.9;
                    for (int p = -1; p <= 1; p++)
                        Petal(x2, y2, droop + p * 0.38, size, size * 0.5,
                            p == 0 ? palette.Bloom2 : palette.Bloom, open, open + 0.08);
                }

                x = x2;
                y = y2;
                angle += bend;
            }
        }
    }

    private void BuildWildflowers()
    {
        int stems = random.Next(6, 10);
        for (int i = 0; i < stems; i++)
        {
            double side = -1 + 2.0 * i / (stems - 1);
            double angle = Math.PI / 2 - side * 0.35;
            double bend = Between(-0.05, 0.05);
            double step = Between(0.06, 0.105);
            double start = Between(0, 0.25);
            double x = side * 0.08, y = 0;

            const int joints = 8;
            for (int j = 0; j < joints; j++)
            {
                double x2 = x + Math.Cos(angle) * step;
                double y2 = y + Math.Sin(angle) * step;
                double from = start + 0.45 * j / joints;
                Stem(x, y, x2, y2, 0.008, from, from + 0.07);

                if (j < 6)
                    Petal(x2, y2, angle + (j % 2 == 0 ? 0.8 : -0.8), 0.09, 0.026, palette.Leaf, from + 0.06, from + 0.2);

                x = x2;
                y = y2;
                angle += bend;
            }

            double open = Between(BloomStart, 0.91);
            Flower(x, y, random.Next(5, 12), Between(0.07, 0.11), 0.045, open, open + 0.08);
        }
    }

    private void Flower(double x, double y, int petals, double length, double width, double start, double end)
    {
        double turn = Between(0, Math.PI);
        for (int i = 0; i < petals; i++)
            Petal(x, y, turn + 2 * Math.PI * i / petals, length, width,
                i % 2 == 0 ? palette.Bloom : palette.Bloom2, start, end);

        Dot(x, y, length * 0.4, palette.Center, start, end);
    }

    private void Stem(double x, double y, double x2, double y2, double width, double start, double end)
    {
        shapes.Add(new Shape { X = x, Y = y, X2 = x2, Y2 = y2, Width = width, Color = palette.Stem, Start = start, End = end });
    }

    private void Petal(double x, double y, double angle, double length, double width, Color color, double start, double end)
    {
        shapes.Add(new Shape { IsPetal = true, X = x, Y = y, Angle = angle, Length = length, Width = width, Color = color, Start = start, End = end });
    }

    private void Dot(double x, double y, double size, Color color, double start, double end)
    {
        // A zero-length stem with round caps draws as a dot.
        shapes.Add(new Shape { X = x, Y = y, X2 = x + 0.0001, Y2 = y, Width = size, Color = color, Start = start, End = end });
    }

    private double Between(double min, double max) => min + random.NextDouble() * (max - min);

    private static Palette MakePalette(string name, int stem, int leaf, int bloom, int bloom2, int center) => new Palette
    {
        Name = name,
        Stem = Rgb(stem),
        Leaf = Rgb(leaf),
        Bloom = Rgb(bloom),
        Bloom2 = Rgb(bloom2),
        Center = Rgb(center)
    };

    private static Color Rgb(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
}
