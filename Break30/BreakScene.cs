using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

// Draws the screens of a break. Everything is a fraction of the screen height, so it fits any monitor.
// The scene number picks the sky and what drifts through it, so consecutive breaks never look alike.
static class BreakScene
{
    private static readonly (Color Top, Color Bottom)[] Skies =
    {
        (Color.FromArgb(43, 20, 92), Color.FromArgb(240, 98, 106)),   // sunset
        (Color.FromArgb(4, 40, 74), Color.FromArgb(20, 160, 160)),    // lagoon
        (Color.FromArgb(94, 20, 66), Color.FromArgb(245, 150, 70)),   // ember
        (Color.FromArgb(12, 20, 60), Color.FromArgb(70, 90, 200)),    // blue night
        (Color.FromArgb(10, 60, 62), Color.FromArgb(150, 190, 80)),   // spring
        (Color.FromArgb(60, 16, 100), Color.FromArgb(214, 90, 190)),  // orchid
        (Color.FromArgb(24, 58, 112), Color.FromArgb(240, 170, 150)), // dawn
    };

    private delegate void Drifter(Graphics g, Size size, int index, double seconds);

    private static readonly Drifter[] Drifters = { DrawFirefly, DrawFallingPetal, DrawBubble, DrawSnowflake, DrawStar };
    private const int DrifterCount = 46;

    public static Color AccentColor(int scene) => Skies[scene % Skies.Length].Top;

    public static void DrawCard(Graphics g, Size size, int scene, string heading, Exercise activity, int skippedToday, IReadOnlyList<int> garden)
    {
        Prepare(g);
        DrawSky(g, size, scene);
        DrawGarden(g, size, garden, false);

        Text(g, heading, size, 0.034f, FontStyle.Regular, Color.FromArgb(220, 255, 255, 255), 0.1f, 0.06f);

        // The amount and the explanation take their room from the name, which fills it on a light break.
        bool hasDetails = !string.IsNullOrWhiteSpace(activity.amount) || !string.IsNullOrWhiteSpace(activity.how);
        Text(g, activity.name, size, 0.13f, FontStyle.Bold, Color.White, 0.16f, hasDetails ? 0.2f : 0.4f);
        Text(g, activity.amount, size, 0.06f, FontStyle.Bold, Color.White, 0.36f, 0.09f);
        Text(g, activity.how, size, 0.034f, FontStyle.Regular, Color.White, 0.45f, 0.11f);

        Text(g, "Leave the computer. The break starts by itself.", size, 0.032f, FontStyle.Regular,
            Color.FromArgb(220, 255, 255, 255), 0.58f, 0.07f);

        if (skippedToday > 0)
            Text(g, "Breaks skipped today: " + skippedToday, size, 0.026f, FontStyle.Regular,
                Color.FromArgb(200, 255, 255, 255), 0.03f, 0.06f);
    }

    public static void DrawAway(Graphics g, Size size, int scene, Exercise activity, DateTime backAt, IReadOnlyList<int> garden)
    {
        Prepare(g);
        DrawSky(g, size, scene);
        DrawGarden(g, size, garden, true);
        Text(g, "Back at " + backAt.ToString("HH:mm"), size, 0.032f, FontStyle.Regular,
            Color.FromArgb(200, 255, 255, 255), 0.03f, 0.05f);

        // Large enough to read while standing back from the desk.
        string reminder = string.IsNullOrWhiteSpace(activity.amount) ? activity.name : activity.name + ": " + activity.amount;
        Text(g, reminder, size, 0.06f, FontStyle.Bold, Color.White, 0.08f, 0.09f);
        Text(g, activity.how, size, 0.03f, FontStyle.Regular, Color.White, 0.17f, 0.05f);
    }

    public static void DrawReward(Graphics g, Size size, int scene, Plant plant, int plantCount, IReadOnlyList<int> garden)
    {
        Prepare(g);
        DrawSky(g, size, scene);
        DrawGarden(g, size, garden, true);
        DrawNewPlant(g, size, plant, 1);

        Text(g, plant.Name, size, 0.05f, FontStyle.Bold, Color.White, 0.03f, 0.08f);
        Text(g, "Plant " + plantCount + " in your garden", size, 0.026f, FontStyle.Regular,
            Color.FromArgb(210, 255, 255, 255), 0.11f, 0.05f);
    }

    public static void DrawNewPlant(Graphics g, Size size, Plant plant, double progress)
    {
        Prepare(g);
        plant.Draw(g, size.Width / 2f, Ground(size), size.Height * 0.7f, progress);
    }

    public static void DrawDrifters(Graphics g, Size size, int scene, double seconds)
    {
        Prepare(g);
        Drifter draw = Drifters[scene % Drifters.Length];
        for (int i = 0; i < DrifterCount; i++)
            draw(g, size, i, seconds);
    }

    private static void DrawSky(Graphics g, Size size, int scene)
    {
        (Color top, Color bottom) = Skies[scene % Skies.Length];
        // One extra pixel on each side, because the gradient wraps around at its edges.
        using var sky = new LinearGradientBrush(new Rectangle(0, -1, size.Width, size.Height + 2), top, bottom, 90f);
        g.FillRectangle(sky, 0, 0, size.Width, size.Height);

        using var soil = new SolidBrush(Color.FromArgb(150, 20, 14, 24));
        g.FillRectangle(soil, 0, Ground(size), size.Width, size.Height - Ground(size));
    }

    // A fixed "random" value from 0 to 1 for each drifter, so its path only depends on time.
    private static double Fixed(int index, int salt)
    {
        double value = Math.Sin(index * 127.1 + salt * 311.7) * 43758.5453;
        return value - Math.Floor(value);
    }

    private static double Wrap(double value) => value - Math.Floor(value);

    private static void DrawFirefly(Graphics g, Size size, int i, double t)
    {
        double x = Fixed(i, 1) + 0.05 * Math.Sin(t * (0.2 + 0.4 * Fixed(i, 2)) + i);
        double y = 0.15 + 0.75 * Fixed(i, 3) + 0.06 * Math.Sin(t * (0.3 + 0.3 * Fixed(i, 4)) + 2 * i);
        double glow = Math.Pow(0.5 + 0.5 * Math.Sin(t * (0.8 + Fixed(i, 5)) + i * 1.7), 2);
        Disc(g, size, x, y, 0.016, Color.FromArgb((int)(60 * glow), 255, 240, 140));
        Disc(g, size, x, y, 0.009, Color.FromArgb((int)(110 * glow), 255, 240, 140));
        Disc(g, size, x, y, 0.004, Color.FromArgb((int)(255 * glow), 255, 250, 200));
    }

    private static void DrawFallingPetal(Graphics g, Size size, int i, double t)
    {
        double y = Wrap(Fixed(i, 1) + t * (0.02 + 0.03 * Fixed(i, 2))) * 1.1 - 0.05;
        double x = Wrap(Fixed(i, 3) + t * 0.008) + 0.03 * Math.Sin(t * 0.7 + i);
        float width = size.Height * (float)(0.012 + 0.01 * Fixed(i, 4));
        float height = width * (float)(0.3 + 0.35 * Math.Abs(Math.Sin(t * 0.9 + i)));

        GraphicsState saved = g.Save();
        g.TranslateTransform((float)(x * size.Width), (float)(y * size.Height));
        g.RotateTransform((float)(t * 40 * (Fixed(i, 5) - 0.5) + i * 50));
        using (var brush = new SolidBrush(Color.FromArgb(200, 255, 190 + i % 3 * 20, 215)))
            g.FillEllipse(brush, -width / 2, -height / 2, width, height);
        g.Restore(saved);
    }

    private static void DrawBubble(Graphics g, Size size, int i, double t)
    {
        double y = 1.05 - Wrap(Fixed(i, 1) + t * (0.015 + 0.03 * Fixed(i, 2))) * 1.15;
        double x = Fixed(i, 3) + 0.012 * Math.Sin(t + i);
        double radius = 0.006 + 0.02 * Fixed(i, 4) * Fixed(i, 5);
        Disc(g, size, x, y, radius, Color.FromArgb(40, 255, 255, 255));
        Disc(g, size, x - radius * 0.2, y - radius * 0.35, radius * 0.25, Color.FromArgb(170, 255, 255, 255));
    }

    private static void DrawSnowflake(Graphics g, Size size, int i, double t)
    {
        double y = Wrap(Fixed(i, 1) + t * (0.025 + 0.035 * Fixed(i, 2))) * 1.1 - 0.05;
        double x = Fixed(i, 3) + 0.02 * Math.Sin(t * 0.6 + i);
        Disc(g, size, x, y, 0.003 + 0.005 * Fixed(i, 4), Color.FromArgb(200, 255, 255, 255));
    }

    private static void DrawStar(Graphics g, Size size, int i, double t)
    {
        // The first star is a shooting star that crosses the sky every seven seconds.
        if (i == 0)
        {
            double pass = Math.Floor(t / 7);
            double along = t / 7 - pass;
            if (along < 0.16)
            {
                float x = size.Width * (float)(0.1 + 0.6 * Fixed((int)pass, 6) + along * 1.5);
                float y = size.Height * (float)(0.05 + 0.3 * Fixed((int)pass, 7) + along);
                using var trail = new Pen(Color.FromArgb(220, 255, 255, 255), size.Height * 0.004f) { StartCap = LineCap.Round, EndCap = LineCap.Triangle };
                g.DrawLine(trail, x, y, x - size.Height * 0.09f, y - size.Height * 0.05f);
            }
            return;
        }

        double twinkle = 0.5 + 0.5 * Math.Sin(t * (0.6 + 1.5 * Fixed(i, 5)) + i);
        Disc(g, size, Fixed(i, 1), 0.75 * Fixed(i, 2), 0.0015 + 0.0025 * Fixed(i, 3),
            Color.FromArgb((int)(60 + 195 * twinkle), 255, 255, 255));
    }

    // Position is a fraction of the screen; the radius is a fraction of the height.
    private static void Disc(Graphics g, Size size, double x, double y, double radius, Color color)
    {
        float r = (float)(radius * size.Height);
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, (float)(x * size.Width) - r, (float)(y * size.Height) - r, 2 * r, 2 * r);
    }

    private static float Ground(Size size) => size.Height * 0.94f;

    // The most recent plants stand along the bottom, newest nearest the middle when a new one joins.
    private static void DrawGarden(Graphics g, Size size, IReadOnlyList<int> garden, bool leaveMiddleFree)
    {
        float ground = Ground(size);
        float plantSize = size.Height * 0.15f;
        float spacing = plantSize * 0.95f;

        float middle = size.Width / 2f;
        float gap = leaveMiddleFree ? size.Height * 0.3f : spacing / 2;
        int perSide = Math.Max(0, (int)((middle - gap - spacing / 2) / spacing) + 1);
        int shown = Math.Min(garden.Count, perSide * 2);

        for (int i = 0; i < shown; i++)
        {
            float distance = gap + (i / 2) * spacing;
            float x = i % 2 == 0 ? middle - distance : middle + distance;
            new Plant(garden[garden.Count - 1 - i]).Draw(g, x, ground, plantSize, 1);
        }
    }

    private static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    // Draws centred text, shrinking it until it fits the band between top and top + height.
    private static void Text(Graphics g, string text, Size size, float fontSize, FontStyle style, Color color, float top, float height)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var area = new RectangleF(size.Width * 0.08f, size.Height * top, size.Width * 0.84f, size.Height * height);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var brush = new SolidBrush(color);

        for (float pixels = Math.Max(8, size.Height * fontSize); ; pixels *= 0.9f)
        {
            using var font = new Font("Segoe UI", pixels, style, GraphicsUnit.Pixel);
            if (pixels > 8 && g.MeasureString(text, font, (int)area.Width, format).Height > area.Height)
                continue;

            g.DrawString(text, font, brush, area, format);
            return;
        }
    }
}
