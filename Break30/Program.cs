using System;
using System.Runtime.InteropServices;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Globalization;

class Program
{
    private static NotifyIcon trayIcon;
    private static bool _running = true;
    private static DateTime? lastTriggered = null;
    private static DateTime pauseUntil = DateTime.MinValue;
    private static Settings settings = new Settings();
    private static Random random = new Random();

    private static Garden garden;
    private static int breakShowing = 0;

    class Settings
    {
        public int breakLengthMinutes { get; set; } = 3;
        public int idleSecondsBeforeFullscreen { get; set; } = 10;
        public bool soundOn { get; set; } = true;
        // Locks Windows after a finished break, so coming back means signing in.
        public bool lockAfterBreak { get; set; } = false;
        // Local time (HH:mm) after which no automatic break reminders are shown.
        // Set to "" or null to keep reminding all day.
        public string stopRemindersAt { get; set; } = "18:30";
        // Local time (HH:mm) from which automatic break reminders start again each day.
        // Set to "" or null to start from midnight.
        public string startRemindersAt { get; set; } = "06:00";
        // Each break suggests one exercise, and one light break to pick instead.
        // Leave them out to get the built-in ones.
        public ExerciseGroup[] exercises { get; set; }
        public string[] lightBreaks { get; set; }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        LoadSettings();
        garden = Garden.Load();
        CreateTrayIcon();
        WorkstationLock.Watch();

        Task.Run(ReminderLoop);

        Application.Run();
    }

    static void LoadSettings()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "settings.json");

        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            settings = JsonSerializer.Deserialize<Settings>(json) ?? new Settings();
        }

        if (settings.exercises == null || settings.lightBreaks == null)
        {
            using Stream builtIn = typeof(Program).Assembly.GetManifestResourceStream("settings.json");
            Settings defaults = JsonSerializer.Deserialize<Settings>(builtIn);
            settings.exercises ??= defaults.exercises;
            settings.lightBreaks ??= defaults.lightBreaks;
        }
    }

    static async Task ReminderLoop()
    {
        while (_running)
        {
            if (DateTime.Now < pauseUntil)
            {
                await Task.Delay(10000);
                continue;
            }

            await WaitUntilNextReminder();

            if (!_running)
                break;

            StartBreak();
        }
    }


    static void StartBreak()
    {
        if (DateTime.Now < pauseUntil)
            return;

        // The tray menu and the reminder loop run on different threads, so only let one break show.
        if (Interlocked.Exchange(ref breakShowing, 1) == 1)
            return;

        try
        {
            (string target, Exercise exercise) = NextExercise();
            int scene = garden.nextScene;
            garden.nextScene = (scene + 1) % 1000;
            garden.lastSound = BreakSounds.PickOpener(random, garden.lastSound);
            garden.Save();

            if (settings.soundOn)
                BreakSounds.PlayOpener(garden.lastSound);

            using var form = new BreakForm(
                garden,
                random.Next(),
                scene,
                target,
                exercise,
                PickLightBreak(),
                TimeSpan.FromMinutes(settings.breakLengthMinutes),
                settings.idleSecondsBeforeFullscreen,
                settings.soundOn,
                GetIdleTime);
            form.ShowDialog();

            if (!form.Completed)
            {
                if (_running)
                    garden.AddSkip();
                return;
            }

            // Coming back exactly on the hour or half hour shouldn't start the next break straight away.
            lastTriggered = CurrentSlot(DateTime.Now);

            if (settings.lockAfterBreak && form.EndedUnattended)
                WorkstationLock.Lock();
        }
        finally
        {
            Interlocked.Exchange(ref breakShowing, 0);
        }
    }

    // The exercise is null when settings.json has none: then every break is a light one.
    static (string Target, Exercise Exercise) NextExercise()
    {
        var groups = settings.exercises
            .Where(g => g?.exercises != null)
            .Select(g => (g.target, choices: g.exercises.Where(e => !string.IsNullOrWhiteSpace(e?.name)).ToArray()))
            .Where(g => g.choices.Length > 0)
            .ToArray();

        if (groups.Length == 0)
            return (null, null);

        var (target, choices) = groups[garden.nextMovement % groups.Length];
        garden.nextMovement = (garden.nextMovement + 1) % groups.Length;
        return (target, choices[random.Next(choices.Length)]);
    }

    static Exercise PickLightBreak()
    {
        string[] choices = settings.lightBreaks.Where(b => !string.IsNullOrWhiteSpace(b)).ToArray();
        return new Exercise { name = choices.Length > 0 ? choices[random.Next(choices.Length)] : "Stand up and look out of the window" };
    }

    static DateTime CurrentSlot(DateTime now) =>
        new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);

    static TimeSpan GetIdleTime()
    {
        LASTINPUTINFO info = new LASTINPUTINFO();
        info.cbSize = (uint)Marshal.SizeOf(info);

        GetLastInputInfo(ref info);

        uint idleTicks = ((uint)Environment.TickCount - info.dwTime);
        return TimeSpan.FromMilliseconds(idleTicks);
    }

    static async Task WaitUntilNextReminder()
    {
        while (_running)
        {
            var now = DateTime.Now;

            if (DateTime.Now < pauseUntil)
                return;

            bool isReminderTime = now.Minute == 0 || now.Minute == 30;

            var slot = CurrentSlot(now);

            if (isReminderTime && lastTriggered != slot)
            {
                lastTriggered = slot;

                if (IsWithinReminderHours(now) && !WorkstationLock.IsLocked)
                    return;
            }

            await Task.Delay(10000);
        }
    }

    static bool IsWithinReminderHours(DateTime now)
    {
        TimeSpan time = now.TimeOfDay;
        bool hasStart = TryGetTime(settings.startRemindersAt, out TimeSpan start);
        bool hasStop = TryGetTime(settings.stopRemindersAt, out TimeSpan stop);

        if (hasStart && hasStop && start > stop)
            return time >= start || time < stop; // window crosses midnight

        return (!hasStart || time >= start) && (!hasStop || time < stop);
    }

    static bool TryGetTime(string value, out TimeSpan time)
    {
        time = TimeSpan.Zero;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        return TimeSpan.TryParseExact(value.Trim(), new[] { @"h\:mm", @"hh\:mm" },
            CultureInfo.InvariantCulture, out time);
    }

    static ToolStripMenuItem CreateTimeSettingMenu(
        string title,
        string[] presets,
        string offLabel,
        TimeSpan pickerDefault,
        Func<string> getValue,
        Action<string> setValue)
    {
        var menu = new ToolStripMenuItem(title);

        foreach (string preset in presets)
        {
            var item = new ToolStripMenuItem(preset) { Tag = preset };
            item.Click += (sender, e) => setValue(preset);
            menu.DropDownItems.Add(item);
        }

        var customItem = new ToolStripMenuItem("Custom...");
        customItem.Click += (sender, e) =>
        {
            TimeSpan initial = TryGetTime(getValue(), out TimeSpan current) ? current : pickerDefault;
            string chosen = AskForTime(title, initial);
            if (chosen != null)
                setValue(chosen);
        };

        var offItem = new ToolStripMenuItem(offLabel) { Tag = "" };
        offItem.Click += (sender, e) => setValue("");

        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(customItem);
        menu.DropDownItems.Add(offItem);

        menu.DropDownOpening += (sender, e) =>
        {
            bool hasTime = TryGetTime(getValue(), out TimeSpan time);
            string current = hasTime ? time.ToString(@"hh\:mm") : "";
            bool matched = false;

            foreach (ToolStripItem entry in menu.DropDownItems)
            {
                if (entry is ToolStripMenuItem menuItem && menuItem.Tag is string tag)
                {
                    menuItem.Checked = tag == current;
                    matched |= menuItem.Checked;
                }
            }

            customItem.Checked = !matched;
            customItem.Text = !matched ? $"Custom ({current})..." : "Custom...";
        };

        return menu;
    }

    static string AskForTime(string title, TimeSpan initial)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            TopMost = true,
            ClientSize = new Size(260, 110)
        };

        var picker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Location = new Point(20, 20),
            Width = 220,
            Value = DateTime.Today.Add(initial)
        };

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(84, 65), Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(165, 65), Width = 75 };

        form.Controls.Add(picker);
        form.Controls.Add(ok);
        form.Controls.Add(cancel);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog() != DialogResult.OK)
            return null;

        return picker.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    static void SetStopRemindersAt(string value)
    {
        settings.stopRemindersAt = value;
        bool saved = SaveSetting("stopRemindersAt", value);

        ShowSettingNotification(
            string.IsNullOrEmpty(value) ? "Reminders will run until midnight." : $"Reminders stop at {value}.",
            saved);
    }

    static void SetStartRemindersAt(string value)
    {
        settings.startRemindersAt = value;
        bool saved = SaveSetting("startRemindersAt", value);

        ShowSettingNotification(
            string.IsNullOrEmpty(value) ? "Reminders will start from midnight." : $"Reminders start at {value}.",
            saved);
    }

    static void SetSoundOn(bool value)
    {
        settings.soundOn = value;
        bool saved = SaveSetting("soundOn", value);

        ShowSettingNotification(value ? "Break sounds are on." : "Break sounds are off.", saved);
    }

    static void SetLockAfterBreak(bool value)
    {
        settings.lockAfterBreak = value;
        bool saved = SaveSetting("lockAfterBreak", value);

        ShowSettingNotification(
            value ? "The PC will lock after each finished break." : "The PC won't lock after a break.", saved);
    }

    static void ShowSettingNotification(string message, bool saved)
    {
        if (!saved)
            message += " (Couldn't save to settings.json, so this lasts until Break30 restarts.)";

        ShowNotification(message);
    }

    static bool SaveSetting(string key, JsonNode value)
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "settings.json");

            JsonObject root = File.Exists(path)
                ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject()
                : new JsonObject();

            root[key] = value;

            File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    static void ShowNotification(string message)
    {
        trayIcon.BalloonTipTitle = "";
        trayIcon.BalloonTipText = message;
        trayIcon.ShowBalloonTip(5000);
    }

    static void CreateTrayIcon()
    {
        trayIcon = new NotifyIcon()
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            Visible = true,
            Text = "Break30"
        };

        var contextMenu = new ContextMenuStrip();

        var startBreakItem = new ToolStripMenuItem(
            "Start Break Now",
            null,
            (sender, e) => StartBreak());

        var pause1HourItem = new ToolStripMenuItem(
            "Pause 1 Hour",
            null,
            (sender, e) =>
            {
                pauseUntil = DateTime.Now.AddHours(1);
                ShowNotification("Paused for 1 hour.");

            });

        var pause2HoursItem = new ToolStripMenuItem(
            "Pause 2 Hours",
            null,
            (sender, e) =>
            {
                pauseUntil = DateTime.Now.AddHours(2);
                ShowNotification("Paused for 2 hours.");
            });

        var exitItem = new ToolStripMenuItem(
            "Exit",
            null,
            (sender, e) => ExitApp());

        contextMenu.Items.Add(startBreakItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(pause1HourItem);
        contextMenu.Items.Add(pause2HoursItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(CreateTimeSettingMenu(
            "Start Reminders At",
            new[] { "05:00", "06:00", "07:00", "08:00", "09:00" },
            "From Midnight",
            new TimeSpan(6, 0, 0),
            () => settings.startRemindersAt,
            SetStartRemindersAt));
        contextMenu.Items.Add(CreateTimeSettingMenu(
            "Stop Reminders At",
            new[] { "17:00", "17:30", "18:00", "18:30", "19:00", "20:00" },
            "Never (until midnight)",
            new TimeSpan(18, 30, 0),
            () => settings.stopRemindersAt,
            SetStopRemindersAt));
        var soundItem = new ToolStripMenuItem("Break Sounds") { Checked = settings.soundOn };
        soundItem.Click += (sender, e) =>
        {
            SetSoundOn(!settings.soundOn);
            soundItem.Checked = settings.soundOn;
        };
        contextMenu.Items.Add(soundItem);

        var lockItem = new ToolStripMenuItem("Lock PC After Break") { Checked = settings.lockAfterBreak };
        lockItem.Click += (sender, e) =>
        {
            SetLockAfterBreak(!settings.lockAfterBreak);
            lockItem.Checked = settings.lockAfterBreak;
        };
        contextMenu.Items.Add(lockItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(exitItem);

        trayIcon.ContextMenuStrip = contextMenu;
    }

    static void ExitApp()
    {
        _running = false;

        if (trayIcon != null)
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
        }

        Application.Exit();
    }
}