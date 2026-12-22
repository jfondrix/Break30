using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

// What Break30 remembers between breaks. It lives outside the install folder so updates don't touch it.
class Garden
{
    public class GrownPlant
    {
        public int seed { get; set; }
        public DateTime grownAt { get; set; }
    }

    public List<GrownPlant> plants { get; set; } = new List<GrownPlant>();
    public DateTime skippedOn { get; set; }
    public int skippedCount { get; set; }
    public int lastSound { get; set; } = -1;
    public int nextMovement { get; set; }
    public int nextScene { get; set; }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Break30", "garden.json");

    public static Garden Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Garden>(File.ReadAllText(FilePath)) ?? new Garden();
        }
        catch (JsonException)
        {
            // Keep the unreadable file for a manual repair instead of overwriting it with a new garden.
            TryIO(() => File.Copy(FilePath, FilePath + ".bak", true));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
        }

        return new Garden();
    }

    public int SkippedToday() => skippedOn.Date == DateTime.Today ? skippedCount : 0;

    public void AddSkip()
    {
        skippedCount = SkippedToday() + 1;
        skippedOn = DateTime.Today;
        Save();
    }

    public void AddPlant(int seed)
    {
        plants.Add(new GrownPlant { seed = seed, grownAt = DateTime.Now });
        Save();
    }

    public void Save()
    {
        TryIO(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));

            // Write next to the real file first, so a crash halfway can't lose the garden.
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, FilePath, true);
        });
    }

    private static void TryIO(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
        }
    }
}
