using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// One break: a card with a movement, a plant that grows while the user is away, then the plant they earned.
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
    private readonly string movement;
    private readonly int scene;
    private readonly DateTime opened = DateTime.Now;
    private readonly TimeSpan breakLength;
    private readonly int idleSeconds;
    private readonly bool soundOn;
    private readonly Func<TimeSpan> getIdleTime;

    private readonly Timer timer = new Timer { Interval = 50 };
    private readonly MouseOnlyButton skipButton = new MouseOnlyButton();
    private readonly List<Form> otherScreens = new List<Form>();

    private Phase phase = Phase.Card;
    private DateTime phaseStart;
    private bool returned;
    private Point restingMouse;
    private Bitmap backdrop;
    private bool cursorHidden;

    public bool Completed => phase == Phase.Reward;

    // True when the break ran out and nobody touched the PC while the plant was showing.
    public bool EndedUnattended { get; private set; }

    public BreakForm(Garden garden, int seed, int scene, string movement, TimeSpan breakLength, int idleSeconds, bool soundOn, Func<TimeSpan> getIdleTime)
    {
        this.garden = garden;
        this.scene = scene;
        this.movement = movement;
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

        skipButton.Text = "Skip";
        skipButton.Visible = false;
        skipButton.FlatStyle = FlatStyle.Flat;
        skipButton.FlatAppearance.BorderColor = Color.FromArgb(150, 150, 150);
        skipButton.ForeColor = Color.White;
        skipButton.BackColor = BackColor;
        skipButton.Font = new Font("Segoe UI", 14);
        skipButton.Size = new Size(140, 48);
        skipButton.Click += (sender, e) => Close();
        Controls.Add(skipButton);

        // Last, because resizing the form places the button.
        Bounds = Screen.PrimaryScreen.Bounds;

        timer.Tick += (sender, e) => Advance();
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
                    skipButton.Visible = true;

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
        backdrop?.Dispose();
        backdrop = null;
        skipButton.Location = new Point((ClientSize.Width - skipButton.Width) / 2, (int)(ClientSize.Height * 0.68));
        Invalidate();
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

        switch (phase)
        {
            case Phase.Card:
                BreakScene.DrawCard(g, ClientSize, scene, movement, garden.SkippedToday(), earlierPlants);
                break;
            case Phase.Away:
                BreakScene.DrawAway(g, ClientSize, scene, phaseStart + breakLength, earlierPlants);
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
            skipButton.Font.Dispose();
            foreach (Form cover in otherScreens)
                cover.Dispose();
        }

        base.Dispose(disposing);
    }
}
