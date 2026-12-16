using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ClikClok.Gui;

/// <summary>Colors and fonts of the window.</summary>
static class Theme
{
    public static readonly Color Back = Color.FromArgb(0xF3, 0xF4, 0xF8);
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(0xE1, 0xE3, 0xEB);
    public static readonly Color Ink = Color.FromArgb(0x16, 0x16, 0x1D);
    public static readonly Color Muted = Color.FromArgb(0x63, 0x66, 0x78);
    public static readonly Color Accent = Color.FromArgb(0xEE, 0x3A, 0x62);
    public static readonly Color AccentDark = Color.FromArgb(0xC8, 0x21, 0x3F);
    public static readonly Color AccentSoft = Color.FromArgb(0xFD, 0xE8, 0xED);
    public static readonly Color Disabled = Color.FromArgb(0xD9, 0xDB, 0xE3);
    public static readonly Color Danger = Color.FromArgb(0xB4, 0x1C, 0x2E);
    public static readonly Color Hover = Color.FromArgb(0xF0, 0xF1, 0xF6);

    public static readonly Font Body = new("Segoe UI", 9.75f);
    public static readonly Font Small = new("Segoe UI", 9f);
    public static readonly Font Strong = new("Segoe UI Semibold", 9.75f);
    public static readonly Font Heading = new("Segoe UI Semibold", 11.25f);
    public static readonly Font Title = new("Segoe UI Semibold", 16f);

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Windows 11: caption in the window's background color and rounded corners; ignored on Windows 10.</summary>
    public static void StyleWindow(Form form)
    {
        var color = Back.R | (Back.G << 8) | (Back.B << 16);
        DwmSetWindowAttribute(form.Handle, 35, ref color, sizeof(int)); // DWMWA_CAPTION_COLOR
        var round = 2;
        DwmSetWindowAttribute(form.Handle, 33, ref round, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

/// <summary>A white rounded panel with a heading; content goes into <see cref="Body"/>.</summary>
sealed class Card : Panel
{
    public FlowLayoutPanel Body { get; }

    public Card(string heading)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.UserPaint, true);
        BackColor = Theme.Back;
        Padding = new Padding(18, 14, 18, 14);
        Margin = new Padding(0, 0, 0, 14);
        Body = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Card,
            Margin = new Padding(0),
        };
        Body.Controls.Add(new Label
        {
            Text = heading, AutoSize = true, Font = Theme.Heading, ForeColor = Theme.Ink, Margin = new Padding(0, 0, 0, 10),
        });
        Controls.Add(Body);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10);
        using var fill = new SolidBrush(Theme.Card);
        using var pen = new Pen(Theme.Border);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
    }
}

/// <summary>Flat rounded button: <see cref="Primary"/> in the accent color, otherwise white with a border.</summary>
class FlatButton : Button
{
    bool hover, pressed;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; init; }

    public FlatButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Font = Theme.Strong;
        Height = 34;
        Margin = new Padding(0, 0, 8, 0);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(TextRenderer.MeasureText(Text, Font).Width + 32, Height);

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill, border, text;
        if (!Enabled)
            (fill, border, text) = Primary ? (Theme.Disabled, Theme.Disabled, Color.White) : (Theme.Card, Theme.Border, Theme.Muted);
        else if (Primary)
            (fill, border, text) = (pressed || hover ? Theme.AccentDark : Theme.Accent, Color.Transparent, Color.White);
        else
            (fill, border, text) = (pressed ? Theme.Border : hover ? Theme.Hover : Theme.Card, Theme.Border, Theme.Ink);
        using var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 7);
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        if (border.A > 0)
            using (var pen = new Pen(border)) g.DrawPath(pen, path);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(Primary ? Color.White : Theme.Accent) { DashStyle = DashStyle.Dot };
            using var inner = Theme.Rounded(new RectangleF(3, 3, Width - 7, Height - 7), 5);
            g.DrawPath(focus, inner);
        }
    }
}

/// <summary>An on/off switch; still a check box for keyboard and screen readers.</summary>
sealed class ToggleSwitch : CheckBox
{
    const int TrackWidth = 36, TrackHeight = 20, Gap = 10;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        AutoSize = true;
        Font = Theme.Strong;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font);
        return new Size(TrackWidth + Gap + text.Width + 2, Math.Max(TrackHeight + 4, text.Height + 4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var top = (Height - TrackHeight) / 2f;
        var track = new RectangleF(1, top, TrackWidth, TrackHeight);
        var on = Checked;
        var color = !Enabled ? Theme.Disabled : on ? Theme.Accent : Color.FromArgb(0xB8, 0xBB, 0xC8);
        using (var path = Theme.Rounded(track, TrackHeight / 2f))
        using (var brush = new SolidBrush(color))
            g.FillPath(brush, path);
        var knob = TrackHeight - 6f;
        var x = on ? track.Right - knob - 3 : track.X + 3;
        using (var white = new SolidBrush(Color.White))
            g.FillEllipse(white, x, top + 3, knob, knob);
        var textRect = new Rectangle(TrackWidth + Gap, 0, Width - TrackWidth - Gap, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.Ink : Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, new Rectangle(textRect.X - 2, 2, textRect.Width, Height - 4));
    }
}

/// <summary>One half of a two-way choice drawn as a segmented control; a radio button underneath.</summary>
sealed class Segment : RadioButton
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool First { get; init; }

    public Segment()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Font = Theme.Strong;
        Height = 36;
        Margin = new Padding(0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Round only the outer corners: draw a wider rounded rect clipped to this half.
        var r = First ? new RectangleF(0.5f, 0.5f, Width + 12, Height - 1.5f) : new RectangleF(-12, 0.5f, Width + 11, Height - 1.5f);
        using var path = Theme.Rounded(r, 8);
        var fill = !Enabled ? Theme.Hover : Checked ? Theme.AccentSoft : Theme.Card;
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        using (var pen = new Pen(Checked && Enabled ? Theme.Accent : Theme.Border)) g.DrawPath(pen, path);
        if (!First)
            using (var pen = new Pen(Checked && Enabled ? Theme.Accent : Theme.Border)) g.DrawLine(pen, 0, 0, 0, Height);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle,
            !Enabled ? Theme.Muted : Checked ? Theme.AccentDark : Theme.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4));
    }
}
