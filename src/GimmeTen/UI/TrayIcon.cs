using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GimmeTen.Services;
using Microsoft.Win32;

namespace GimmeTen.UI;

/// <summary>What the icon and its menu show.</summary>
/// <param name="Part">How much of the time until the break is left, 1 to 0.</param>
internal sealed record TrayState(string Status, double Part, bool Paused, bool CanStart, bool CanPostpone);

/// <summary>The icon next to the clock: a ring that empties until the break.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon = new();
    private readonly ToolStripMenuItem _status, _start, _postpone, _hour, _tomorrow, _resume;
    private (int Step, bool Paused, bool Light, int Size) _drawn = (-1, false, false, 0);

    public event Action? StartWanted, PostponeWanted, PauseHourWanted, PauseUntilTomorrowWanted, ResumeWanted, SettingsWanted, QuitWanted;

    public TrayIcon()
    {
        var menu = new ContextMenuStrip { Renderer = new DarkRenderer(), ShowImageMargin = false, Font = new Font("Segoe UI", 9.75f), Padding = new Padding(4, 6, 4, 6) };
        ToolStripMenuItem Add(string text, Action? action)
        {
            var item = new ToolStripMenuItem(text) { Padding = new Padding(6, 5, 6, 5), ForeColor = DarkRenderer.Text };
            if (action != null) item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }
        _status = Add("Gimme Ten", null);
        _status.Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        _start = Add("Start now", () => StartWanted?.Invoke());
        _postpone = Add("In 5 minutes", () => PostponeWanted?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        _hour = Add("Pause for 1 hour", () => PauseHourWanted?.Invoke());
        _tomorrow = Add("Pause until tomorrow", () => PauseUntilTomorrowWanted?.Invoke());
        _resume = Add("Resume", () => ResumeWanted?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        Add("Settings", () => SettingsWanted?.Invoke());
        Add("Quit", () => QuitWanted?.Invoke());

        _icon.ContextMenuStrip = menu;
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) SettingsWanted?.Invoke(); };
    }

    public void Show(TrayState state)
    {
        _status.Text = state.Status;
        _start.Enabled = state.CanStart;
        _postpone.Visible = state.CanPostpone;
        _hour.Visible = _tomorrow.Visible = !state.Paused;
        _resume.Visible = state.Paused;

        string tip = "Gimme Ten\n" + state.Status;
        if (tip.Length > 127) tip = tip[..127]; // Windows takes no more
        if (_icon.Text != tip) _icon.Text = tip;

        // Sixty steps are all that can be seen at this size, so the icon is redrawn about once a minute.
        var look = ((int)Math.Ceiling(Math.Clamp(state.Part, 0, 1) * 60), state.Paused, TaskbarIsLight(), SystemInformation.SmallIconSize.Width);
        if (look != _drawn)
        {
            _drawn = look;
            var old = _icon.Icon;
            _icon.Icon = Draw(look.Item1 / 60.0, look.Paused, look.Item3, look.Width);
            if (old != null) { NativeMethods.DestroyIcon(old.Handle); old.Dispose(); }
        }
        _icon.Visible = true;
    }

    private static bool TaskbarIsLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    internal static Bitmap DrawBitmap(double part, bool paused, bool light, int size)
    {
        var colour = light ? Color.FromArgb(0x1B, 0x1B, 0x1F) : Color.White;
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float thick = size * 0.14f, inset = thick / 2 + size * 0.03f;
        var ring = new RectangleF(inset, inset, size - 2 * inset, size - 2 * inset);
        using var empty = new Pen(Color.FromArgb(90, colour), thick);
        using var full = new Pen(colour, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new SolidBrush(colour);
        g.DrawEllipse(empty, ring);
        if (paused)
        {
            float w = size * 0.11f, h = size * 0.34f, y = (size - h) / 2;
            g.FillRectangle(fill, size / 2f - w * 1.45f, y, w, h);
            g.FillRectangle(fill, size / 2f + w * 0.45f, y, w, h);
            return bitmap;
        }
        if (part > 0) g.DrawArc(full, ring, -90, (float)(360 * part));
        float dot = size * 0.26f;
        g.FillEllipse(fill, (size - dot) / 2, (size - dot) / 2, dot, dot);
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

    /// <summary>The menu in the colours of the app.</summary>
    private sealed class DarkRenderer() : ToolStripProfessionalRenderer(new DarkColors())
    {
        public static readonly Color Text = Color.FromArgb(0xF5, 0xF5, 0xF7);
        private static readonly Color Dim = Color.FromArgb(0xA1, 0xA1, 0xA6);

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : Dim;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor, e.TextFormat);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using var brush = new SolidBrush(Color.FromArgb(0x2C, 0x2E, 0x38));
            e.Graphics.FillRectangle(brush, 2, 0, e.Item.Width - 4, e.Item.Height);
        }
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Back = Color.FromArgb(0x17, 0x18, 0x1F), Line = Color.FromArgb(0x33, 0x35, 0x3F);
        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuBorder => Line;
        public override Color SeparatorDark => Line;
        public override Color SeparatorLight => Back;
    }
}
