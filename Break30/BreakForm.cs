using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// One break: a card with an exercise or a light break, a plant that grows while the user is away, then the plant they earned.
class BreakForm : Form
{
    private const int SkipDelaySeconds = 2;
    private const int RewardSeconds = 5;
    private const int MouseTolerance = 8;

    private enum Phase { Card, Away, Reward }

    // A button that never takes the keyboard, so typing when the card appears can't press it.
    private class MouseOnlyButton : Button
    {
        public MouseOnlyButton()
        {
            SetStyle(ControlStyles.Selectable, false);
        }
    }

    private readonly Garden garden;
    private readonly List<int> earlierPlants;
    private readonly Plant plant;
    private readonly string target;
    private readonly Exercise exercise;
    private readonly Exercise lightBreak;
    private readonly int scene;
    private readonly DateTime opened = DateTime.Now;
    private readonly TimeSpan breakLength;
    private readonly int idleSeconds;
    private readonly bool soundOn;
    private readonly Func<TimeSpan> getIdleTime;

    private readonly Timer timer = new Timer { Interval = 50 };
    private readonly MouseOnlyButton switchButton = new MouseOnlyButton();
    private readonly MouseOnlyButton skipButton = new MouseOnlyButton();
    private readonly List<Form> otherScreens = new List<Form>();

    private Phase phase = Phase.Card;
    private bool light;
    private DateTime phaseStart;
    private bool returned;
    private Point restingMouse;
    private Bitmap backdrop;
    private bool cursorHidden;

    public bool Completed => phase == Phase.Reward;

    // True when the break ran out and nobody touched the PC while the plant was showing.
    public bool EndedUnattended { get; private set; }

    public BreakForm(Garden garden, int seed, int scene, string target, Exercise exercise, Exercise lightBreak, TimeSpan breakLength, int idleSeconds, bool soundOn, Func<TimeSpan> getIdleTime)
    {
        this.garden = garden;
        this.scene = scene;
        this.target = target;
        this.exercise = exercise;
        this.lightBreak = lightBreak;
        light = exercise == null;
        this.breakLength = breakLength;
        this.idleSeconds = idleSeconds;
        this.soundOn = soundOn;
        this.getIdleTime = getIdleTime;

        plant = new Plant(seed);
        earlierPlants = garden.plants.Select(p => p.seed).ToList();

        Text = "Break30";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = BreakScene.AccentColor(scene);
        TopMost = true;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;

        SetUpButton(switchButton, "Light break", 180);
        switchButton.Click += (sender, e) => SwitchActivity();
        SetUpButton(skipButton, "Skip", 140);
        skipButton.Click += (sender, e) => Close();

        // Last, because resizing the form places the buttons.
        Bounds = Screen.PrimaryScreen.Bounds;

        timer.Tick += (sender, e) => Advance();
    }

    private void SetUpButton(Button button, string text, int width)
    {
        button.Text = text;
        button.Visible = false;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.FromArgb(150, 150, 150);
        button.ForeColor = Color.White;
        button.BackColor = BackColor;
        button.Font = new Font("Segoe UI", 14);
        button.Size = new Size(width, 48);
        Controls.Add(button);
    }

    private void SwitchActivity()
    {
        light = !light;
        switchButton.Text = light ? "Exercise" : "Light break";
        ClearBackdrop();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        foreach (Screen screen in Screen.AllScreens.Where(s => !s.Primary))
        {
            var cover = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                Bounds = screen.Bounds,
                BackColor = BackColor,
                TopMost = true,
                ShowInTaskbar = false
            };
            otherScreens.Add(cover);
            cover.Show(this);
        }

        WindowOrder.KeepOnTop(this);
        Activate();
        phaseStart = DateTime.Now;
        timer.Start();
    }

    private void Advance()
    {
        TimeSpan elapsed = DateTime.Now - phaseStart;
        Invalidate();

        WindowOrder.KeepOnTop(this);
        foreach (Form cover in otherScreens)
            WindowOrder.KeepOnTop(cover);

        switch (phase)
        {
            case Phase.Card:
                if (elapsed.TotalSeconds >= SkipDelaySeconds)
                {
                    skipButton.Visible = true;
                    switchButton.Visible = exercise != null;
                }

                // Idle time from before the card appeared doesn't count: the card should be seen first.
                if (elapsed.TotalSeconds >= idleSeconds && getIdleTime().TotalSeconds >= idleSeconds)
                    StartAway();
                break;

            case Phase.Away:
                if (MouseMoved())
                    Close();
                else if (elapsed >= breakLength)
                    StartReward();
                break;

            case Phase.Reward:
                if (MouseMoved())
                    returned = true;

                if (elapsed.TotalSeconds >= RewardSeconds)
                {
                    EndedUnattended = !returned;
                    Close();
                }
                break;
        }
    }

    private void StartAway()
    {
        EnterPhase(Phase.Away);
        skipButton.Visible = false;
        switchButton.Visible = false;
        Cursor.Hide();
        cursorHidden = true;
    }

    private void StartReward()
    {
        garden.AddPlant(plant.Seed);

        if (soundOn)
            BreakSounds.PlayBreakOver();

        EnterPhase(Phase.Reward);
    }

    private void EnterPhase(Phase next)
    {
        phase = next;
        phaseStart = DateTime.Now;
        GetCursorPos(out restingMouse);
        ClearBackdrop();
    }

    private void ClearBackdrop()
    {
        backdrop?.Dispose();
        backdrop = null;
        Invalidate();
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point position);

    // Windows doesn't give out the mouse position while the PC is locked. That must not look like a
    // movement, or locking the PC yourself during a break would end the break.
    private bool MouseMoved() =>
        !WorkstationLock.IsLocked &&
        GetCursorPos(out Point mouse) &&
        (Math.Abs(mouse.X - restingMouse.X) > MouseTolerance ||
         Math.Abs(mouse.Y - restingMouse.Y) > MouseTolerance);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.KeyCode == Keys.Escape)
        {
            if (phase != Phase.Card || skipButton.Visible)
                Close();
        }
        else if (phase == Phase.Reward)
        {
            returned = true;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClearBackdrop();

        const int gap = 20;
        int top = (int)(ClientSize.Height * 0.68);
        int width = exercise == null ? skipButton.Width : switchButton.Width + gap + skipButton.Width;
        int left = (ClientSize.Width - width) / 2;
        switchButton.Location = new Point(left, top);
        skipButton.Location = new Point(left + width - skipButton.Width, top);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            return;

        backdrop ??= DrawBackdrop();
        e.Graphics.DrawImage(backdrop, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);

        if (phase == Phase.Away)
            BreakScene.DrawNewPlant(e.Graphics, ClientSize, plant, Math.Min(1, (DateTime.Now - phaseStart).TotalSeconds / breakLength.TotalSeconds));

        BreakScene.DrawDrifters(e.Graphics, ClientSize, scene, (DateTime.Now - opened).TotalSeconds);

        base.OnPaint(e);
    }

    // The still part of each screen is drawn once and reused for every frame.
    private Bitmap DrawBackdrop()
    {
        var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
        using Graphics g = Graphics.FromImage(bitmap);
        Exercise activity = light ? lightBreak : exercise;

        switch (phase)
        {
            case Phase.Card:
                BreakScene.DrawCard(g, ClientSize, scene, light ? "Light break" : target, activity, garden.SkippedToday(), earlierPlants);
                break;
            case Phase.Away:
                BreakScene.DrawAway(g, ClientSize, scene, activity, phaseStart + breakLength, earlierPlants);
                break;
            case Phase.Reward:
                BreakScene.DrawReward(g, ClientSize, scene, plant, garden.plants.Count, earlierPlants);
                break;
        }

        return bitmap;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();

        if (cursorHidden)
        {
            Cursor.Show();
            cursorHidden = false;
        }

        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            backdrop?.Dispose();
            switchButton.Font.Dispose();
            skipButton.Font.Dispose();
            foreach (Form cover in otherScreens)
                cover.Dispose();
        }

        base.Dispose(disposing);
    }
}
