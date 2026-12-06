using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace BlackBars;

/// <summary>EZGG-style look: near-black background, steel gray and signal yellow, slanted shapes.</summary>
internal static class Theme
{
    public static readonly Color Yellow = Color.FromArgb(0xFD, 0xCD, 0x14);
    public static readonly Color YellowHover = Color.FromArgb(0xFF, 0xDB, 0x4D);
    public static readonly Color Gray = Color.FromArgb(0xAF, 0xAF, 0xAF);
    public static readonly Color GrayDim = Color.FromArgb(0x6E, 0x6E, 0x6E);
    public static readonly Color Text = Color.FromArgb(0xE8, 0xE8, 0xE8);
    public static readonly Color Back = Color.FromArgb(0x12, 0x12, 0x12);
    public static readonly Color Panel = Color.FromArgb(0x1C, 0x1C, 0x1C);
    public static readonly Color Field = Color.FromArgb(0x26, 0x26, 0x26);
    public static readonly Color Border = Color.FromArgb(0x3A, 0x3A, 0x3A);
    public static readonly Color LogBack = Color.FromArgb(0x0B, 0x0B, 0x0B);

    public static Font Heavy(float size, FontStyle extra = FontStyle.Regular)
    {
        foreach (var name in new[] { "Segoe UI Black", "Arial Black", "Segoe UI" })
        {
            var f = new Font(name, size, FontStyle.Bold | extra);
            if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            f.Dispose();
        }
        return new Font(FontFamily.GenericSansSerif, size, FontStyle.Bold | extra);
    }

    public static Font Body(float size = 9.5f, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style);

    /// <summary>A parallelogram leaning right, like the strokes in the EZGG logo.</summary>
    public static PointF[] Slant(float x, float y, float w, float h, float lean) => new[]
    {
        new PointF(x + lean, y), new PointF(x + w + lean, y), new PointF(x + w, y + h), new PointF(x, y + h),
    };

    public static void StylePrimary(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = Yellow;
        b.ForeColor = Color.Black;
        b.FlatAppearance.MouseOverBackColor = YellowHover;
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(0xD9, 0xAF, 0x0A);
        b.Font = Heavy(10.5f, FontStyle.Italic);
        b.Cursor = Cursors.Hand;
    }

    public static void StyleSecondary(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = GrayDim;
        b.BackColor = Panel;
        b.ForeColor = Gray;
        b.FlatAppearance.MouseOverBackColor = Field;
        b.FlatAppearance.MouseDownBackColor = Border;
        b.Font = Body(9.5f, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
    }

    public static void StyleCombo(ComboBox c)
    {
        c.FlatStyle = FlatStyle.Flat;
        c.BackColor = Field;
        c.ForeColor = Text;
        c.DrawMode = DrawMode.OwnerDrawFixed;
        c.ItemHeight = Math.Max(c.ItemHeight, 22);
        c.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using var back = new SolidBrush(selected ? Yellow : Field);
            e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, c.Items[e.Index]?.ToString(), c.Font, e.Bounds,
                selected ? Color.Black : Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
    }

    public static void StyleToggle(ButtonBase b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.ForeColor = Text;
        b.Cursor = Cursors.Hand;
        if (b is CheckBox cb)
        {
            cb.FlatAppearance.BorderColor = GrayDim;
            cb.FlatAppearance.CheckedBackColor = Yellow;
            cb.CheckedChanged += (_, _) => cb.ForeColor = cb.Checked ? Text : Gray;
            cb.ForeColor = cb.Checked ? Text : Gray;
        }
        if (b is RadioButton rb)
        {
            rb.FlatAppearance.BorderColor = GrayDim;
            rb.FlatAppearance.CheckedBackColor = Yellow;
            rb.CheckedChanged += (_, _) => rb.ForeColor = rb.Checked ? Yellow : Gray;
            rb.ForeColor = rb.Checked ? Yellow : Gray;
        }
    }

    /// <summary>Dark Windows title bar (Windows 10 20H1+ / 11). Silently ignored on older systems.</summary>
    public static void DarkTitleBar(Form f)
    {
        f.HandleCreated += (_, _) =>
        {
            int on = 1;
            if (DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref on, sizeof(int));
            int caption = ColorTranslator.ToWin32(Back);
            DwmSetWindowAttribute(f.Handle, 35, ref caption, sizeof(int)); // Windows 11 caption color
        };
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}

/// <summary>The banner at the top of the window: "BLACK BARS" logo in EZGG style.</summary>
internal sealed class BrandHeader : Control
{
    public BrandHeader()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Dock = DockStyle.Top;
        Height = 104;
        BackColor = Color.FromArgb(0x0A, 0x0A, 0x0A);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float s = DeviceDpi / 96f;
        float w = Width, h = Height;

        using var yellow = new SolidBrush(Theme.Yellow);
        using var gray = new SolidBrush(Theme.Gray);
        using var dim = new SolidBrush(Color.FromArgb(0x24, 0x24, 0x24));

        // Big faint slanted shapes in the background, right side.
        g.FillPolygon(dim, Theme.Slant(w - 300 * s, 0, 120 * s, h, 60 * s));
        g.FillPolygon(gray, Theme.Slant(w - 150 * s, 0, 34 * s, h, 60 * s));
        g.FillPolygon(yellow, Theme.Slant(w - 104 * s, 0, 120 * s, h, 60 * s));

        // Logo: slanted yellow block + "BLACK BARS" in heavy italic.
        float x = 18 * s, top = 16 * s;
        g.FillPolygon(yellow, Theme.Slant(x, top + 4 * s, 12 * s, 46 * s, 10 * s));
        g.FillPolygon(gray, Theme.Slant(x + 16 * s, top + 4 * s, 6 * s, 46 * s, 10 * s));

        using var logo = Theme.Heavy(26f, FontStyle.Italic);
        float tx = x + 34 * s;
        var fmt = StringFormat.GenericTypographic;
        g.DrawString("BLACK", logo, gray, tx, top, fmt);
        float blackW = g.MeasureString("BLACK", logo, PointF.Empty, fmt).Width;
        g.DrawString("BARS", logo, yellow, tx + blackW + 8 * s, top, fmt);

        // Tagline.
        using var tag = Theme.Body(8.5f, FontStyle.Bold);
        using var tagBrush = new SolidBrush(Theme.GrayDim);
        g.DrawString("CS2   //   AMD   //   MATCHMAKING + FACEIT", tag, tagBrush, tx + 2 * s, top + 56 * s);

        // Yellow underline across the bottom.
        g.FillRectangle(yellow, 0, h - 3 * s, w, 3 * s);
    }
}
