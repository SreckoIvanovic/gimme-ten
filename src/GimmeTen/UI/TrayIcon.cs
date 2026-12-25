using System.Drawing;
using System.Windows.Forms;
using GimmeTen.Services;
using Microsoft.Win32;

namespace GimmeTen.UI;

/// <summary>What the icon and its menu show.</summary>
/// <param name="Part">How much of the time until the break is left, 1 to 0.</param>
/// <param name="WaitsFor">What holds back the break, or null when nothing does.</param>
internal sealed record TrayState(string Status, double Part, bool Paused, bool CanStart, bool CanPostpone, Busy? WaitsFor = null);

/// <summary>The icon next to the clock: a small window whose blind comes down until the break.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon = new();
    private readonly ToolStripMenuItem _status, _never, _start, _postpone, _hour, _tomorrow, _resume, _quit, _stayOff;
    private Busy? _waitsFor;
    private (int Step, bool Paused, bool Light, int Size) _drawn = (-1, false, false, 0);

    public event Action? StartWanted, PostponeWanted, PauseHourWanted, PauseUntilTomorrowWanted, ResumeWanted, SettingsWanted, QuitWanted, StayOffWanted;
    /// <summary>No break should ever wait for this again.</summary>
    public event Action<Busy>? NeverWaitWanted;

    /// <param name="startsWithWindows">Asked every time the menu opens, because it can be changed outside of the app.</param>
    public TrayIcon(Func<Task<bool>> startsWithWindows)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Padding = new Padding(4, 6, 4, 6) };
        ToolStripMenuItem Add(string text, Action? action)
        {
            var item = new ToolStripMenuItem(text) { Padding = new Padding(6, 5, 6, 5) };
            if (action != null) item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }
        _status = Add("Gimme Ten", null);
        _status.Enabled = false;
        _never = Add(Texts.NeverWait, () => { if (_waitsFor is { } what) NeverWaitWanted?.Invoke(what); });
        _never.Visible = false;
        menu.Items.Add(new ToolStripSeparator());
        _start = Add("Start now", () => StartWanted?.Invoke());
        _postpone = Add("In 5 minutes", () => PostponeWanted?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        _hour = Add("Pause for 1 hour", () => PauseHourWanted?.Invoke());
        _tomorrow = Add("Pause until tomorrow", () => PauseUntilTomorrowWanted?.Invoke());
        _resume = Add("Resume", () => ResumeWanted?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        Add("Settings", () => SettingsWanted?.Invoke());
        _quit = Add("Quit", () => QuitWanted?.Invoke());
        _stayOff = Add("Quit and stay off", () => StayOffWanted?.Invoke());
        _stayOff.Visible = false;
        Dress(menu);
        menu.Opening += async (_, _) =>
        {
            Dress(menu);
            // An app that starts with Windows comes back by itself, so the menu says how long each kind of quitting lasts.
            bool comesBack = await startsWithWindows();
            _quit.Text = comesBack ? "Quit until Windows starts again" : "Quit";
            _stayOff.Visible = comesBack;
        };

        _icon.ContextMenuStrip = menu;
        void Open(object? sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) SettingsWanted?.Invoke(); }
        _icon.MouseClick += Open;
        _icon.MouseDoubleClick += Open; // the second click has taken the window from the front again
    }

    internal ContextMenuStrip Menu => _icon.ContextMenuStrip!;

    /// <summary>In our colours, or in those of a contrast theme like every other menu, and with letters as large as they should be.</summary>
    private static void Dress(ContextMenuStrip menu)
    {
        Look.Update();
        if (Look.Contrast == null) menu.Renderer = new ThemeRenderer();
        else menu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
        foreach (ToolStripItem item in menu.Items) item.ForeColor = Look.Contrast == null ? ThemeRenderer.Text : Color.Empty;
        float size = (float)(9.75 * Look.TextScale);
        if (menu.Font.Size != size) menu.Font = new Font("Segoe UI", size);
    }

    /// <summary>The menu.</summary>
    internal void Fill(TrayState state)
    {
        _status.Text = state.Status;
        _waitsFor = state.WaitsFor;
        _never.Visible = _waitsFor?.Program != null; // what has no name can't be told apart
        _never.AccessibleName = Texts.NeverWaitWhen(_waitsFor?.ToString() ?? "");
        _start.Enabled = state.CanStart;
        _postpone.Visible = state.CanPostpone;
        _hour.Visible = _tomorrow.Visible = !state.Paused;
        _resume.Visible = state.Paused;
    }

    public void Show(TrayState state)
    {
        Fill(state);
        string tip = "Gimme Ten\n" + state.Status;
        if (tip.Length > 127) tip = tip[..127]; // Windows takes no more
        if (_icon.Text != tip) _icon.Text = tip;

        // It can only be in as many places as there are pixels, so it is redrawn every few minutes.
        int size = SystemInformation.SmallIconSize.Width;
        var look = (Step: (int)Math.Ceiling(Math.Clamp(state.Part, 0, 1) * size), state.Paused, Light: TaskbarIsLight(), Size: size);
        if (look != _drawn)
        {
            _drawn = look;
            var old = _icon.Icon;
            _icon.Icon = Draw((double)look.Step / size, look.Paused, look.Light, size);
            if (old != null) { NativeMethods.DestroyIcon(old.Handle); old.Dispose(); }
        }
        _icon.Visible = true;
    }

    private static bool TaskbarIsLight() => SystemInformation.HighContrast ? SystemColors.Window.GetBrightness() > 0.5 :
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    internal static Bitmap DrawBitmap(double part, bool paused, bool light, int size)
    {
        // Whole pixels only, everything here is straight.
        int line = Math.Max(1, size / 16), slat = 2 * line, edge = line, inside = size - 2 * edge - 2 * line;
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        var colour = light ? Color.FromArgb(0x14, 0x19, 0x1B) : Color.White;
        using var full = new SolidBrush(colour);
        using var frame = new SolidBrush(Color.FromArgb(120, colour));

        // The window: a box at the top with the blind rolled up in it, and a thin frame around the rest.
        int left = edge + line, top = edge + slat, room = size - edge - line - top;
        g.FillRectangle(full, edge, edge, size - 2 * edge, slat);
        g.FillRectangle(frame, edge, top, line, room + line);
        g.FillRectangle(frame, size - edge - line, top, line, room + line);
        g.FillRectangle(frame, left, top + room, inside, line);
        if (paused)
        {
            int bar = Math.Max(2, size / 8), high = room - 4 * line, y = top + 2 * line;
            g.FillRectangle(full, size / 2 - line / 2 - bar - (line + 1) / 2, y, bar, high);
            g.FillRectangle(full, size - (size / 2 - line / 2 - bar - (line + 1) / 2) - bar, y, bar, high);
            return bitmap;
        }
        // Slats from the lowest one up, with a gap after each, so that they come out of the box as they move down.
        int down = (int)Math.Round((1 - part) * room);
        for (int y = top + down; y > top; y -= slat + line)
        {
            int from = Math.Max(top, y - slat);
            g.FillRectangle(full, left, from, inside, y - from);
        }
        return bitmap;
    }

    private static Icon Draw(double part, bool paused, bool light, int size)
    {
        using var bitmap = DrawBitmap(part, paused, light, size);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }

    private static Color Colour(string key)
    {
        var c = Look.Colour(key);
        return Color.FromArgb(c.R, c.G, c.B);
    }

    /// <summary>The menu in the colours of the app.</summary>
    private sealed class ThemeRenderer() : ToolStripProfessionalRenderer(new ThemeColors())
    {
        public static Color Text => Colour("Chalk");
        private static Color Dim => Colour("Haze");

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : Dim;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor, e.TextFormat);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using var brush = new SolidBrush(Colour("Rail"));
            e.Graphics.FillRectangle(brush, 2, 0, e.Item.Width - 4, e.Item.Height);
        }
    }

    private sealed class ThemeColors : ProfessionalColorTable
    {
        private static Color Back => Colour("Slat");
        private static Color Line => Colour("Rail");
        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuBorder => Line;
        public override Color SeparatorDark => Line;
        public override Color SeparatorLight => Back;
    }
}
