using System;
using System.IO;
using System.Media;
using System.Threading.Tasks;

// Short sounds made in code, so there are no audio files to ship.
static class BreakSounds
{
    private const int SampleRate = 44100;

    private struct Note
    {
        public double At, Frequency, Length, Volume;

        public Note(double at, double frequency, double length, double volume = 1)
        {
            At = at;
            Frequency = frequency;
            Length = length;
            Volume = volume;
        }
    }

    // Each timbre gives the wave at a phase (in cycles) and at a time into the note (0..1).
    private static double Bell(double p, double t) =>
        (Sin(p) + 0.5 * Sin(p * 2.76) * (1 - t) + 0.25 * Sin(p * 5.4) * Math.Pow(1 - t, 3)) * Math.Exp(-5 * t);
    private static double Marimba(double p, double t) =>
        (Sin(p) + 0.4 * Sin(p * 4) * Math.Exp(-20 * t)) * Math.Exp(-7 * t);
    private static double Flute(double p, double t) =>
        (Sin(p) + 0.2 * Sin(p * 2)) * Math.Sin(Math.PI * t);
    private static double Pluck(double p, double t) =>
        (Sin(p) + 0.5 * Sin(p * 2) + 0.33 * Sin(p * 3) + 0.25 * Sin(p * 4)) * 0.6 * Math.Exp(-6 * t);
    private static double Retro(double p, double t) =>
        (p % 1 < 0.5 ? 0.35 : -0.35) * (1 - t);

    private static double Sin(double cycles) => Math.Sin(2 * Math.PI * cycles);

    private static readonly Func<byte[]>[] Openers =
    {
        // Temple bell
        () => Render(Bell, new Note(0, 220, 2.6), new Note(0.02, 331, 2.2, 0.5)),
        // Marimba run
        () => Render(Marimba, new Note(0, 392, 0.7), new Note(0.13, 494, 0.7), new Note(0.26, 587, 0.7), new Note(0.39, 784, 1)),
        // Two-note bird call
        () => Render(Flute, new Note(0, 1319, 0.18), new Note(0.2, 1047, 0.32), new Note(0.8, 1319, 0.18), new Note(1, 1047, 0.32)),
        // Strummed chord
        () => Render(Pluck, new Note(0, 196, 1.8), new Note(0.05, 247, 1.8), new Note(0.1, 294, 1.8), new Note(0.15, 392, 1.8), new Note(0.2, 494, 1.8)),
        // Arcade jingle
        () => Render(Retro, new Note(0, 523, 0.12), new Note(0.12, 659, 0.12), new Note(0.24, 784, 0.12), new Note(0.36, 1047, 0.4)),
        // Slow flute rise
        () => Render(Flute, new Note(0, 440, 0.6), new Note(0.45, 554, 0.6), new Note(0.9, 659, 1)),
    };

    // Picks an opening sound that differs from the previous one.
    public static int PickOpener(Random random, int previous)
    {
        if (previous < 0 || previous >= Openers.Length)
            return random.Next(Openers.Length);

        return (previous + random.Next(1, Openers.Length)) % Openers.Length;
    }

    public static void PlayOpener(int index) => Play(Openers[index]);

    public static void PlayBreakOver() =>
        Play(() => Render(Bell, new Note(0, 523, 1.8, 0.7), new Note(0.35, 659, 1.8, 0.7), new Note(0.7, 784, 2.4, 0.7)));

    private static void Play(Func<byte[]> makeSound)
    {
        Task.Run(() =>
        {
            try
            {
                using var player = new SoundPlayer(new MemoryStream(makeSound()));
                player.PlaySync();
            }
            catch (Exception)
            {
                // No sound device: the break still works silently.
            }
        });
    }

    private static byte[] Render(Func<double, double, double> timbre, params Note[] notes)
    {
        double length = 0;
        foreach (Note note in notes)
            length = Math.Max(length, note.At + note.Length);

        var mix = new double[(int)(length * SampleRate) + 1];
        double peak = 0;

        foreach (Note note in notes)
        {
            int first = (int)(note.At * SampleRate);
            int count = (int)(note.Length * SampleRate);

            for (int i = 0; i < count && first + i < mix.Length; i++)
            {
                double seconds = (double)i / SampleRate;
                double edges = Math.Min(1, Math.Min(seconds, note.Length - seconds) / 0.005); // avoids clicks
                mix[first + i] += timbre(seconds * note.Frequency, seconds / note.Length) * edges * note.Volume;
            }
        }

        foreach (double sample in mix)
            peak = Math.Max(peak, Math.Abs(sample));

        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            int bytes = mix.Length * 2;
            writer.Write("RIFF".ToCharArray());
            writer.Write(36 + bytes);
            writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data".ToCharArray());
            writer.Write(bytes);

            foreach (double sample in mix)
                writer.Write((short)(sample / peak * 0.5 * short.MaxValue));
        }

        return stream.ToArray();
    }
}
