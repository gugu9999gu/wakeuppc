using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WakeUpPc.Agent.Tray;

// These controls are only created in code, never placed with the WinForms designer.
#pragma warning disable WFO1000

/// <summary>Palette and drawing helpers shared by the status dashboard controls.</summary>
internal static class Ui
{
    public static readonly Color Canvas = Color.FromArgb(0x0B, 0x10, 0x20);
    public static readonly Color Card = Color.FromArgb(0x13, 0x1B, 0x2E);
    public static readonly Color Elevated = Color.FromArgb(0x1D, 0x28, 0x42);
    public static readonly Color Border = Color.FromArgb(0x2A, 0x36, 0x55);
    public static readonly Color Emerald = Color.FromArgb(0x34, 0xD3, 0x99);
    public static readonly Color Sky = Color.FromArgb(0x38, 0xBD, 0xF8);
    public static readonly Color Violet = Color.FromArgb(0xA7, 0x8B, 0xFA);
    public static readonly Color Amber = Color.FromArgb(0xFB, 0xBF, 0x24);
    public static readonly Color Coral = Color.FromArgb(0xF8, 0x71, 0x71);
    public static readonly Color Muted = Color.FromArgb(0x94, 0xA3, 0xB8);
    public static readonly Color Text = Color.FromArgb(0xF1, 0xF5, 0xF9);

    public static Font Font(float size, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style);

    public static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
        (int)(from.R + (to.R - from.R) * amount),
        (int)(from.G + (to.G - from.G) * amount),
        (int)(from.B + (to.B - from.B) * amount));

    public static float Scale(Control c) => c.DeviceDpi / 96f;

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Fills a rounded rectangle inset by half a pixel so a 1px border stays crisp.</summary>
    public static void FillRounded(Graphics g, Rectangle bounds, float radius, Color fill, Color? border = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1, bounds.Height - 1);
        using var path = RoundedRect(r, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (border is { } b)
        {
            using var pen = new Pen(b, 1f);
            g.DrawPath(pen, path);
        }
    }
}

/// <summary>Rounded card. BackColor is the card color so child labels inherit it; corners show the canvas.</summary>
internal sealed class Card : Panel
{
    public string Title { get; init; } = string.Empty;

    public Card()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Ui.Card;
        ForeColor = Ui.Text;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var s = Ui.Scale(this);
        e.Graphics.Clear(Ui.Canvas);
        Ui.FillRounded(e.Graphics, ClientRectangle, 14 * s, Ui.Card, Ui.Border);
        using var font = Ui.Font(9f, FontStyle.Bold);
        TextRenderer.DrawText(e.Graphics, Title, font, new Point((int)(16 * s), (int)(13 * s)), Ui.Muted, TextFormatFlags.NoPrefix);
    }
}

/// <summary>Small rounded status label that sizes itself to its text.</summary>
internal sealed class Pill : Control
{
    private Color _accent = Ui.Muted;

    /// <summary>Keep the right edge fixed when the text (and so the width) changes.</summary>
    public bool AnchorRightEdge { get; init; }

    public Color Accent
    {
        get => _accent;
        set
        {
            if (_accent != value)
            {
                _accent = value;
                Invalidate();
            }
        }
    }

    public Pill()
    {
        DoubleBuffered = true;
        Font = Ui.Font(8.5f, FontStyle.Bold);
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        FitToText();
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        FitToText();
    }

    private void FitToText()
    {
        var width = TextRenderer.MeasureText(Text, Font).Width + (int)(18 * Ui.Scale(this));
        var right = Right;
        Width = width;
        if (AnchorRightEdge)
        {
            Left = right - width;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        Ui.FillRounded(e.Graphics, ClientRectangle, Height / 2f, Ui.Blend(Ui.Elevated, _accent, 0.12), Ui.Blend(Ui.Border, _accent, 0.35));
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, _accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Accent dot with a soft halo, used next to the headline status.</summary>
internal sealed class StatusDot : Control
{
    private Color _accent = Ui.Emerald;

    public Color Accent
    {
        get => _accent;
        set
        {
            if (_accent != value)
            {
                _accent = value;
                Invalidate();
            }
        }
    }

    public StatusDot()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var halo = new SolidBrush(Color.FromArgb(60, _accent));
        using var core = new SolidBrush(_accent);
        g.FillEllipse(halo, 0, 0, Width - 1, Height - 1);
        var inset = Width / 4f;
        g.FillEllipse(core, inset, inset, Width - 1 - inset * 2, Height - 1 - inset * 2);
    }
}

/// <summary>One input signal (mouse move, click, wheel, keyboard): lights up while input is being detected.</summary>
internal sealed class SignalTile : Control
{
    private bool _active;
    private int _rate;

    public string Caption { get; init; } = string.Empty;
    public Color Accent { get; init; } = Ui.Emerald;

    public SignalTile()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
    }

    public void SetSignal(bool active, int ratePerSec)
    {
        if (_active == active && _rate == ratePerSec)
        {
            return;
        }

        _active = active;
        _rate = ratePerSec;
        AccessibleName = $"{Caption} {(active ? "감지됨" : "대기")} 초당 {ratePerSec}회";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var s = Ui.Scale(this);
        g.Clear(BackColor);
        Ui.FillRounded(g, ClientRectangle, 12 * s,
            _active ? Ui.Blend(Ui.Elevated, Accent, 0.20) : Ui.Elevated,
            _active ? Accent : Ui.Border);

        var pad = (int)(14 * s);
        var dot = (int)(8 * s);
        using (var brush = new SolidBrush(_active ? Accent : Ui.Blend(Ui.Elevated, Ui.Muted, 0.6)))
        {
            g.FillEllipse(brush, pad, pad + (int)(3 * s), dot, dot);
        }

        using var small = Ui.Font(8.5f, FontStyle.Bold);
        using var caption = Ui.Font(10.5f, FontStyle.Bold);
        using var rate = Ui.Font(9f);
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        TextRenderer.DrawText(g, _active ? "감지됨" : "대기", small,
            new Point(pad + dot + (int)(6 * s), pad), _active ? Accent : Ui.Muted, flags);
        TextRenderer.DrawText(g, Caption, caption, new Point(pad, pad + (int)(20 * s)), Ui.Text, flags);
        TextRenderer.DrawText(g, $"초당 {_rate}회", rate, new Point(pad, pad + (int)(42 * s)), Ui.Muted, flags);
    }
}

/// <summary>Slim rounded progress bar.</summary>
internal sealed class MeterBar : Control
{
    private double _value;

    public Color Accent { get; init; } = Ui.Sky;

    /// <summary>0..1</summary>
    public double Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, 0, 1);
            if (Math.Abs(clamped - _value) > 0.001)
            {
                _value = clamped;
                Invalidate();
            }
        }
    }

    public MeterBar()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        Ui.FillRounded(e.Graphics, ClientRectangle, Height / 2f, Ui.Elevated);
        var fillWidth = (int)(Width * _value);
        if (fillWidth >= Height)
        {
            Ui.FillRounded(e.Graphics, new Rectangle(0, 0, fillWidth, Height), Height / 2f, Accent);
        }
    }
}

/// <summary>Checkbox drawn as an on/off switch. Keeps CheckBox keyboard and screen-reader behavior.</summary>
internal sealed class ToggleSwitch : CheckBox
{
    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
        ForeColor = Ui.Text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var s = Ui.Scale(this);
        g.Clear(BackColor);

        var trackW = (int)(36 * s);
        var trackH = (int)(20 * s);
        var track = new Rectangle(0, (Height - trackH) / 2, trackW, trackH);
        Ui.FillRounded(g, track, trackH / 2f, Checked ? Ui.Emerald : Ui.Elevated, Checked ? Ui.Emerald : Ui.Border);

        var knob = trackH - (int)(6 * s);
        var knobX = Checked ? track.Right - knob - (int)(3 * s) : track.X + (int)(3 * s);
        using (var brush = new SolidBrush(Checked ? Ui.Canvas : Ui.Muted))
        {
            g.FillEllipse(brush, knobX, track.Y + (trackH - knob) / 2f, knob, knob);
        }

        var textRect = new Rectangle(trackW + (int)(10 * s), 0, Width - trackW - (int)(10 * s), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            ControlPaint.DrawFocusRectangle(g, ClientRectangle, ForeColor, BackColor);
        }
    }
}

/// <summary>Flat rounded button filled with BackColor.</summary>
internal sealed class RoundButton : Button
{
    private bool _hover;
    private bool _pressed;

    public RoundButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
        BackColor = Ui.Elevated;
        ForeColor = Ui.Text;
        Font = Ui.Font(9f, FontStyle.Bold);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        _pressed = true;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Ui.Card);

        var fill = _pressed ? Ui.Blend(BackColor, Color.Black, 0.18)
            : _hover ? Ui.Blend(BackColor, Color.White, 0.10)
            : BackColor;
        var border = Focused && ShowFocusCues ? Ui.Text : Ui.Blend(BackColor, Color.White, 0.14);
        Ui.FillRounded(g, ClientRectangle, 8 * Ui.Scale(this), fill, border);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Ui.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// Draws the pairing QR in black on a pure white rounded frame (the frame doubles as the quiet zone),
/// using whole-pixel modules so phone cameras lock on immediately.
/// </summary>
internal sealed class QrView : Control
{
    private bool[,]? _modules;
    private bool _concealed;

    public bool[,]? Modules
    {
        get => _modules;
        set
        {
            _modules = value;
            Invalidate();
        }
    }

    public bool Concealed
    {
        get => _concealed;
        set
        {
            _concealed = value;
            Invalidate();
        }
    }

    public QrView()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var s = Ui.Scale(this);
        g.Clear(BackColor);

        var side = Math.Min(Width, Height);
        var frame = new Rectangle((Width - side) / 2, (Height - side) / 2, side, side);

        if (_concealed || _modules is null)
        {
            Ui.FillRounded(g, frame, 14 * s, Ui.Elevated, Ui.Border);
            using var font = Ui.Font(9.5f);
            TextRenderer.DrawText(g,
                _concealed ? "QR 코드를 숨겼습니다\n'QR 보기'를 누르면 다시 표시됩니다" : "QR 코드를 만들 수 없습니다\n'페어링 코드 복사'를 이용해 주세요",
                font, frame, Ui.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return;
        }

        Ui.FillRounded(g, frame, 14 * s, Color.White);

        const int quietZone = 4;
        var count = _modules.GetLength(0);
        var px = Math.Max(1, side / (count + quietZone * 2));
        var origin = new Point(frame.X + (side - count * px) / 2, frame.Y + (side - count * px) / 2);

        g.SmoothingMode = SmoothingMode.None;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        for (var y = 0; y < count; y++)
        {
            for (var x = 0; x < count; x++)
            {
                if (_modules[y, x])
                {
                    g.FillRectangle(Brushes.Black, origin.X + x * px, origin.Y + y * px, px, px);
                }
            }
        }
    }
}
