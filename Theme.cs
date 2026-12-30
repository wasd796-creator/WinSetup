using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace WinSetup;

// Палитра, шрифты и мелкие помощники отрисовки: сине-голубые оттенки на белом
internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(0xEC, 0xF4, 0xFF);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(0xD6, 0xE4, 0xFA);
    public static readonly Color BorderStrong = Color.FromArgb(0xC7, 0xDB, 0xFF);
    public static readonly Color TextPrimary = Color.FromArgb(0x10, 0x24, 0x4E);
    public static readonly Color TextSecondary = Color.FromArgb(0x5E, 0x74, 0x99);
    public static readonly Color TextMuted = Color.FromArgb(0x8A, 0x9C, 0xBC);
    public static readonly Color Accent = Color.FromArgb(0x25, 0x63, 0xEB);
    public static readonly Color AccentDark = Color.FromArgb(0x1D, 0x4E, 0xD8);
    public static readonly Color Cyan = Color.FromArgb(0x06, 0xB6, 0xD4);
    public static readonly Color CyanDark = Color.FromArgb(0x0E, 0x74, 0x90);
    public static readonly Color AccentSoft = Color.FromArgb(0xE0, 0xF2, 0xFE);
    public static readonly Color AccentSoft2 = Color.FromArgb(0xDB, 0xEA, 0xFE);
    public static readonly Color ChipText = Color.FromArgb(0x1E, 0x40, 0xAF);
    public static readonly Color LogBg = Color.FromArgb(0x0B, 0x1B, 0x3A);
    public static readonly Color LogText = Color.FromArgb(0xC7, 0xD7, 0xF0);

    public static readonly FontFamily DisplayFamily = Pick("Segoe UI Variable Display", "Bahnschrift", "Segoe UI");
    public static readonly FontFamily TextFamily = Pick("Segoe UI Variable Text", "Segoe UI");
    public static readonly FontFamily MonoFamily = Pick("Cascadia Mono", "Consolas", "Courier New");

    private static FontFamily Pick(params string[] names)
    {
        using var col = new InstalledFontCollection();
        foreach (var n in names)
            foreach (var f in col.Families)
                if (f.Name.Equals(n, StringComparison.OrdinalIgnoreCase))
                    return new FontFamily(f.Name);
        return FontFamily.GenericSansSerif;
    }

    public static Font Display(float pt, FontStyle style = FontStyle.Regular) => new(DisplayFamily, pt, style, GraphicsUnit.Point);
    public static Font Text(float pt, FontStyle style = FontStyle.Regular) => new(TextFamily, pt, style, GraphicsUnit.Point);
    public static Font Mono(float pt, FontStyle style = FontStyle.Regular) => new(MonoFamily, pt, style, GraphicsUnit.Point);
    public static Font DisplayPx(float px, FontStyle style = FontStyle.Regular) => new(DisplayFamily, px, style, GraphicsUnit.Pixel);

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Пилюля, прижатая к правому краю; возвращает левую границу с учётом отступа для следующей пилюли
    public static int DrawPillRight(Graphics g, string text, Font font, int right, int centerY, Color back, Color fore, int padX = 9, int height = 22, int gap = 6)
    {
        var sz = TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        int w = sz.Width + padX * 2;
        var rect = new Rectangle(right - w, centerY - height / 2, w, height);
        var prev = g.SmoothingMode;
        var prevPixel = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var path = RoundRect(rect, height / 2f))
        using (var brush = new SolidBrush(back))
            g.FillPath(brush, path);
        g.SmoothingMode = prev;
        g.PixelOffsetMode = prevPixel;
        TextRenderer.DrawText(g, text, font, rect, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return rect.X - gap;
    }

    private static readonly (Color A, Color B)[] BadgeColors =
    {
        (Color.FromArgb(0x25, 0x63, 0xEB), Color.FromArgb(0x06, 0xB6, 0xD4)),
        (Color.FromArgb(0x1D, 0x4E, 0xD8), Color.FromArgb(0x38, 0xBD, 0xF8)),
        (Color.FromArgb(0x0E, 0x74, 0x90), Color.FromArgb(0x22, 0xD3, 0xEE)),
        (Color.FromArgb(0x3B, 0x82, 0xF6), Color.FromArgb(0x60, 0xA5, 0xFA)),
        (Color.FromArgb(0x1E, 0x3A, 0x8A), Color.FromArgb(0x3B, 0x82, 0xF6)),
    };

    // Иконка программы; если картинки нет — градиентный бейдж с первой буквой названия
    public static void DrawAppIcon(Graphics g, RectangleF rect, Image? img, AppItem? app)
    {
        var prevSmooth = g.SmoothingMode;
        var prevPixel = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var path = RoundRect(rect, rect.Width * 0.26f);
        if (img != null)
        {
            var state = g.Save();
            g.SetClip(path);
            g.DrawImage(img, rect);
            g.Restore(state);
            g.SmoothingMode = prevSmooth;
            g.PixelOffsetMode = prevPixel;
            return;
        }
        var (a, b) = app == null
            ? (Color.FromArgb(0xE2, 0xE8, 0xF0), Color.FromArgb(0xDB, 0xEA, 0xFE))
            : BadgeColors[Math.Abs(StableHash(app.Id)) % BadgeColors.Length];
        using (var brush = new LinearGradientBrush(rect, a, b, 45f)) g.FillPath(brush, path);
        var letter = app == null ? "?" : FirstLetter(app.Name);
        using var font = new Font(DisplayFamily, rect.Height * 0.42f, FontStyle.Bold, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, letter, font, Rectangle.Round(rect), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        g.SmoothingMode = prevSmooth;
        g.PixelOffsetMode = prevPixel;
    }

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (var c in s) h = h * 31 + c;
            return h;
        }
    }

    private static string FirstLetter(string name)
    {
        foreach (var c in name)
            if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
        return "?";
    }
}

// Иконки программ: кэш icons/<key>.png рядом с exe; если файла нет — фоновая загрузка фавикона и сохранение в кэш
internal static class IconLoader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly Dictionary<string, Image?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Loading = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "icons");

    // Событие приходит из фонового потока — подписчик сам переключается в UI-поток
    public static event Action? Changed;

    public static Image? Get(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        key = key.Trim();
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var img)) return img;
            var path = Path.Combine(Dir, FileName(key));
            if (File.Exists(path))
            {
                try
                {
                    using var fs = File.OpenRead(path);
                    using var tmp = Image.FromStream(fs);
                    img = new Bitmap(tmp);
                }
                catch { img = null; } // битый файл — как будто иконки нет
                Cache[key] = img;
                return img;
            }
            if (Loading.Add(key)) _ = DownloadAsync(key);
            return null;
        }
    }

    public static void Prefetch(IEnumerable<AppItem> apps)
    {
        foreach (var a in apps) Get(a.IconKey);
    }

    private static string FileName(string key)
    {
        var name = key.Trim().ToLowerInvariant();
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name + ".png";
    }

    private static async Task DownloadAsync(string key)
    {
        Image? img = null;
        try
        {
            string url = $"https://www.google.com/s2/favicons?domain={Uri.EscapeDataString(key)}&sz=256";
            byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
            using var ms = new MemoryStream(bytes);
            using var tmp = Image.FromStream(ms);
            img = new Bitmap(tmp);
            Directory.CreateDirectory(Dir);
            img.Save(Path.Combine(Dir, FileName(key)), System.Drawing.Imaging.ImageFormat.Png);
        }
        catch { img = null; } // нет сети или сервис недоступен — останется буквенный бейдж
        lock (Cache)
        {
            Cache[key] = img;
            Loading.Remove(key);
        }
        Changed?.Invoke();
    }
}

// Контейнеры с двойной буферизацией: без неё прокрутка и перерисовка карточек мерцают
internal class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
}

internal class BufferedTableLayoutPanel : TableLayoutPanel
{
    public BufferedTableLayoutPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
}

internal class BufferedFlowLayoutPanel : FlowLayoutPanel
{
    public BufferedFlowLayoutPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    // Высота с учётом переноса чипов: TableLayoutPanel в строке AutoSize не умеет считать перенос сам
    public int WrappedHeight(int width)
    {
        int x = Padding.Left, y = Padding.Top, rowH = 0;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            int w = c.Width + c.Margin.Horizontal;
            int h = c.Height + c.Margin.Vertical;
            if (x > Padding.Left && x + w > width - Padding.Right)
            {
                x = Padding.Left;
                y += rowH;
                rowH = 0;
            }
            x += w;
            rowH = Math.Max(rowH, h);
        }
        return y + rowH + Padding.Bottom;
    }
}

internal class BufferedSplitContainer : SplitContainer
{
    public BufferedSplitContainer()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}

// Скруглённая карточка: заливка/градиент, тонкая рамка, декоративные круги
internal class CardPanel : Panel
{
    public Color Fill { get; set; } = Theme.Surface;
    public Color FillTo { get; set; } = Color.Empty; // если задан — градиент Fill → FillTo
    public float GradientAngle { get; set; }
    public Color BorderColor { get; set; } = Theme.Border;
    public float Radius { get; set; } = 16f;
    public float BorderWidth { get; set; } = 1f;
    public bool Circles { get; set; } // полупрозрачные круги на градиенте (шапка)
    public Color? OuterColor { get; set; } // цвет фона за скруглением, если родитель — градиент

    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Углы за скруглением заливаем фоном родителя, иначе просвечивает чёрное
        Color outer = OuterColor ?? Theme.Bg;
        if (OuterColor == null)
            for (Control? p = Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255) { outer = p.BackColor; break; }
        using (var ob = new SolidBrush(outer)) g.FillRectangle(ob, ClientRectangle);
        var rect = new RectangleF(0, 0, Width, Height);
        using var path = Theme.RoundRect(rect, Radius);
        if (FillTo.IsEmpty)
        {
            using var brush = new SolidBrush(Fill);
            g.FillPath(brush, path);
        }
        else
        {
            using var brush = new LinearGradientBrush(rect, Fill, FillTo, GradientAngle);
            g.FillPath(brush, path);
            if (Circles)
            {
                var state = g.Save();
                g.SetClip(path);
                using var circle = new SolidBrush(Color.FromArgb(20, 255, 255, 255));
                g.FillEllipse(circle, Width - 250f, -90f, 230f, 230f);
                g.FillEllipse(circle, Width - 150f, 20f, 150f, 150f);
                g.FillEllipse(circle, Width - 360f, 40f, 120f, 120f);
                g.Restore(state);
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (BorderWidth > 0 && BorderColor.A > 0)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            // Перо 1px должно лечь ровно в пиксель: отступ 0.5 и ширина/высота минус 1, иначе правый и нижний край обрезаются
            var rect = new RectangleF(BorderWidth / 2f, BorderWidth / 2f, Width - BorderWidth, Height - BorderWidth);
            using var path = Theme.RoundRect(rect, Math.Max(0, Radius - BorderWidth / 2f));
            using var pen = new Pen(BorderColor, BorderWidth);
            g.DrawPath(pen, path);
        }
        base.OnPaint(e);
    }
}

// Кнопка-чип (пресеты, категории): выбранная — градиент синий→голубой
internal sealed class ChipButton : Button
{
    private bool _selected, _hover, _down;
    public float Radius { get; set; } = 14f;
    public bool Selected
    {
        get => _selected;
        set { if (_selected != value) { _selected = value; Invalidate(); } }
    }

    public ChipButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        // Чипы лежат на фоне окна; непрозрачный BackColor закрывает углы за скруглением (Transparent давал квадратные артефакты)
        BackColor = Theme.Bg;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.Text(9f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 8, 6);
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 30, 30);

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor); // углы за скруглением
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = Theme.RoundRect(r, Math.Min(Radius, Height / 2f));
        Color fore;
        if (Selected)
        {
            using var b = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Theme.Accent, Theme.Cyan, 0f);
            g.FillPath(b, path);
            fore = Color.White;
        }
        else
        {
            using (var b = new SolidBrush(_down ? Theme.AccentSoft2 : _hover ? Color.FromArgb(0xEF, 0xF6, 0xFF) : Theme.Surface)) g.FillPath(b, path);
            using (var pen = new Pen(_hover ? Color.FromArgb(0x93, 0xC5, 0xFD) : Theme.BorderStrong, 1f)) g.DrawPath(pen, path);
            fore = Theme.ChipText;
        }

        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

// Главная кнопка с градиентом синий→голубой
internal sealed class GradientButton : Button
{
    private bool _hover, _down;
    public Color Color1 { get; set; } = Theme.Accent;
    public Color Color2 { get; set; } = Theme.Cyan;
    public float Radius { get; set; } = 12f;

    public GradientButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.Display(10.5f, FontStyle.Bold);
        ForeColor = Color.White;
        Cursor = Cursors.Hand;
        BackColor = Theme.Surface;
    }

    public override Size GetPreferredSize(Size proposedSize) => new(200, 46);

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor); // углы за скруглением
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var rect = new RectangleF(0, 0, Width, Height);
        using var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Radius);
        Color c1 = Enabled ? Color1 : Color.FromArgb(0xCB, 0xD5, 0xE1);
        Color c2 = Enabled ? Color2 : Color.FromArgb(0xE2, 0xE8, 0xF0);
        using (var b = new LinearGradientBrush(rect, c1, c2, 0f)) g.FillPath(b, path);
        if (Enabled && _hover)
        {
            using var o = new SolidBrush(Color.FromArgb(_down ? 46 : 26, _down ? 0 : 255, _down ? 30 : 255, _down ? 80 : 255));
            g.FillPath(o, path);
        }
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(rect), Enabled ? Color.White : Color.FromArgb(0x7C, 0x8D, 0xA8),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

// Второстепенная кнопка: белая со скруглённой рамкой, голубая при наведении
internal sealed class SoftButton : Button
{
    private bool _hover, _down;
    public float Radius { get; set; } = 10f;
    public Color NormalBack { get; set; } = Color.White;
    public Color HoverBack { get; set; } = Color.FromArgb(0xEF, 0xF6, 0xFF);
    public Color DownBack { get; set; } = Theme.AccentSoft2;
    public Color NormalBorder { get; set; } = Theme.BorderStrong;
    public Color HoverBorder { get; set; } = Color.FromArgb(0x93, 0xC5, 0xFD);
    public Color NormalFore { get; set; } = Theme.ChipText;

    public SoftButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.Text(9f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        BackColor = Theme.Surface;
    }

    public override Size GetPreferredSize(Size proposedSize) =>
        new(TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 26, 32);

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor); // углы за скруглением
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = Theme.RoundRect(r, Math.Min(Radius, Height / 2f));
        Color back = !Enabled ? Color.FromArgb(0xF1, 0xF5, 0xFB) : _down ? DownBack : _hover ? HoverBack : NormalBack;
        Color border = !Enabled ? Theme.Border : _hover ? HoverBorder : NormalBorder;
        Color fore = !Enabled ? Theme.TextMuted : NormalFore;
        using (var b = new SolidBrush(back)) g.FillPath(b, path);
        using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

// Полоса прогресса: скруглённая дорожка с градиентной заливкой
internal sealed class ProgressBarEx : Control
{
    private double _value;
    public double Value
    {
        get => _value;
        set { var v = Math.Clamp(value, 0, 1); if (Math.Abs(v - _value) < 0.0005) return; _value = v; Invalidate(); }
    }

    public ProgressBarEx()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var rect = new RectangleF(0, 0, Width, Height);
        using var track = Theme.RoundRect(rect, Height / 2f);
        using (var bg = new SolidBrush(Theme.AccentSoft2)) g.FillPath(bg, track);
        float w = (float)(Width * _value);
        if (w <= 0.5f) return;
        var state = g.Save();
        g.SetClip(track);
        using (var brush = new LinearGradientBrush(rect, Theme.Accent, Theme.Cyan, 0f))
            g.FillRectangle(brush, 0, 0, w, Height);
        g.Restore(state);
    }
}

// Список программ в виде карточек с иконками, чекбоксами и пилюлями статуса.
// Собственный контрол с двойной буферизацией вместо owner-draw ListBox: нативный список
// на каждом Invalidate() стирал фон и мигал при наведении курсора.
internal sealed class AppListBox : Control
{
    public Func<AppItem, bool> IsChecked = _ => false;
    public Func<AppItem, bool> IsInstalled = _ => false;
    public Func<AppItem, bool> IsInstalling = _ => false;
    public Func<AppItem, bool> HasAutostart = _ => false;
    public Func<AppItem, Image?> GetIcon = _ => null;
    public readonly List<AppItem> Items = new();
    public event Action<AppItem>? Toggled;
    public event EventHandler? SelectedIndexChanged;

    private const int BaseItemHeight = 74;
    private readonly VScrollBar _scroll = new() { Dock = DockStyle.Right, Visible = false, TabStop = false };
    private float _scale = 1f;
    private int _itemHeight = BaseItemHeight;
    private Font _nameFont = Theme.DisplayPx(15f, FontStyle.Bold);
    private Font _descFont = Theme.Text(8.5f);
    private Font _pillFont = Theme.Text(8f, FontStyle.Bold);
    private int _hoverIndex = -1;
    private bool _hoverCheck;
    private int _selectedIndex = -1;
    private int _topIndex;
    private bool _updating;
    private bool _syncingScroll;

    public AppListBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.White;
        TabStop = true;
        Controls.Add(_scroll);
        _scroll.ValueChanged += (_, _) =>
        {
            if (_syncingScroll || _scroll.Value == _topIndex) return;
            _topIndex = _scroll.Value;
            Invalidate();
        };
    }

    public int ItemHeight => _itemHeight;

    public int TopIndex
    {
        get => _topIndex;
        set
        {
            int v = ClampTop(value);
            if (v == _topIndex) return;
            _topIndex = v;
            SyncScroll();
            Invalidate();
        }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            value = value < 0 || value >= Items.Count ? -1 : value;
            if (_selectedIndex == value) return;
            _selectedIndex = value;
            if (!_updating) Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public AppItem? SelectedItem => _selectedIndex >= 0 && _selectedIndex < Items.Count ? Items[_selectedIndex] : null;

    public void BeginUpdate() => _updating = true;

    public void EndUpdate()
    {
        _updating = false;
        if (_selectedIndex >= Items.Count)
        {
            _selectedIndex = -1;
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
        _topIndex = ClampTop(_topIndex);
        SyncScroll();
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // DPI может отличаться от 96: пересчитываем высоту карточки и пиксельные шрифты
        _scale = DeviceDpi / 96f;
        _itemHeight = Px(BaseItemHeight);
        _nameFont.Dispose(); _nameFont = Theme.DisplayPx(15f * _scale, FontStyle.Bold);
        _descFont.Dispose(); _descFont = Theme.Text(8.5f);
        _pillFont.Dispose(); _pillFont = Theme.Text(8f, FontStyle.Bold);
        SyncScroll();
        Invalidate();
    }

    private int Px(float v) => (int)Math.Round(v * _scale);

    private bool NeedScroll => Items.Count * _itemHeight > ClientSize.Height;

    private int VisibleRows => Math.Max(1, ClientSize.Height / Math.Max(1, _itemHeight));

    private int MaxTop => Math.Max(0, Items.Count - VisibleRows);

    private int ClampTop(int value) => Math.Clamp(value, 0, MaxTop);

    private void SyncScroll()
    {
        _syncingScroll = true;
        try
        {
            bool need = NeedScroll;
            _scroll.Visible = need;
            if (need)
            {
                _scroll.Minimum = 0;
                _scroll.LargeChange = VisibleRows;
                _scroll.SmallChange = 1;
                _scroll.Maximum = Math.Max(0, Items.Count - 1);
                _scroll.Value = Math.Min(_topIndex, Math.Max(0, _scroll.Maximum - _scroll.LargeChange + 1));
            }
        }
        finally { _syncingScroll = false; }
    }

    private Rectangle CardRect(Rectangle row)
    {
        bool scroll = NeedScroll;
        int w = ClientSize.Width - Px(12) - (scroll ? SystemInformation.VerticalScrollBarWidth : 0);
        return new Rectangle(Px(6), row.Y + Px(4), Math.Max(Px(120), w), row.Height - Px(8));
    }

    private Rectangle GetItemRectangle(int index) =>
        new(0, (index - _topIndex) * _itemHeight, ClientSize.Width, _itemHeight);

    private int IndexFromPoint(Point p)
    {
        if (p.Y < 0 || p.Y >= ClientSize.Height) return -1;
        int idx = _topIndex + p.Y / Math.Max(1, _itemHeight);
        return idx >= 0 && idx < Items.Count ? idx : -1;
    }

    private Rectangle CheckboxRect(int index)
    {
        var card = CardRect(GetItemRectangle(index));
        int size = Px(22);
        return new Rectangle(card.X + Px(12), card.Y + (card.Height - size) / 2, size, size);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (Items.Count == 0)
        {
            TextRenderer.DrawText(g, "Ничего не найдено — измените запрос или категорию", _descFont, ClientRectangle, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }
        for (int i = _topIndex; i < Items.Count; i++)
        {
            var bounds = GetItemRectangle(i);
            if (bounds.Y >= ClientSize.Height) break;
            if (bounds.Bottom <= 0) continue;
            DrawCard(g, i, bounds, i == _selectedIndex);
        }
    }

    private void DrawCard(Graphics g, int index, Rectangle bounds, bool selected)
    {
        if (index < 0 || index >= Items.Count || Items[index] is not AppItem app) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var card = CardRect(bounds);
        bool hover = index == _hoverIndex;

        float penW = selected ? 1.6f : 1f;
        var cardF = new RectangleF(card.X, card.Y, card.Width, card.Height);
        using (var path = Theme.RoundRect(cardF, Px(14)))
        {
            using (var b = new SolidBrush(selected ? Color.FromArgb(0xE7, 0xF1, 0xFF) : hover ? Color.FromArgb(0xF4, 0xF8, 0xFF) : Color.White))
                g.FillPath(b, path);
            // Контур вписываем внутрь карточки на половину толщины пера, чтобы не обрезался по краю
            var strokeF = RectangleF.Inflate(cardF, -penW / 2f, -penW / 2f);
            using var strokePath = Theme.RoundRect(strokeF, Px(14) - penW / 2f);
            using var pen = new Pen(selected ? Theme.Accent : hover ? Color.FromArgb(0xA5, 0xC8, 0xFC) : Theme.Border, penW);
            g.DrawPath(pen, strokePath);
        }

        DrawCheckbox(g, CheckboxRect(index), IsChecked(app), hover && _hoverCheck);

        int iconSize = Px(44);
        var iconRect = new RectangleF(card.X + Px(46), card.Y + (card.Height - iconSize) / 2f, iconSize, iconSize);
        Theme.DrawAppIcon(g, iconRect, GetIcon(app), app);

        // Пилюли справа: статус и автозагрузка в верхней строке, категория — под ними
        int right = card.Right - Px(12);
        int pillH = Px(22);
        int topRow = card.Y + Px(22);
        if (IsInstalling(app))
            right = Theme.DrawPillRight(g, "Установка…", _pillFont, right, topRow, Theme.Accent, Color.White, Px(9), pillH);
        else if (IsInstalled(app))
            right = Theme.DrawPillRight(g, "Установлено", _pillFont, right, topRow, Theme.AccentSoft2, Theme.AccentDark, Px(9), pillH);
        if (HasAutostart(app))
            right = Theme.DrawPillRight(g, "Автозагрузка", _pillFont, right, topRow, Color.FromArgb(0xCF, 0xFA, 0xFE), Theme.CyanDark, Px(9), pillH);
        int right2 = Theme.DrawPillRight(g, app.Category, _pillFont, card.Right - Px(12), card.Y + Px(46), Theme.AccentSoft, Color.FromArgb(0x03, 0x69, 0xA1), Px(9), pillH);

        // Текст не залезает под пилюли: ширина ограничена их левой границей, длинное обрезается многоточием
        int textX = (int)iconRect.Right + Px(12);
        int textW = Math.Max(Px(20), Math.Min(right, right2) - textX - Px(8));
        const TextFormatFlags textFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, app.Name, _nameFont, new Rectangle(textX, card.Y + Px(11), textW, Px(24)), Theme.TextPrimary, textFlags);
        TextRenderer.DrawText(g, app.Description, _descFont, new Rectangle(textX, card.Y + Px(36), textW, Px(20)), Theme.TextSecondary, textFlags);
    }

    private void DrawCheckbox(Graphics g, Rectangle r, bool on, bool hot)
    {
        using var path = Theme.RoundRect(r, r.Width * 0.32f);
        if (on)
        {
            using var b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Theme.Accent, Theme.Cyan, 45f);
            g.FillPath(b, path);
            using var pen = new Pen(Color.White, Math.Max(2f, r.Width * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, new[]
            {
                new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f),
                new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.70f),
                new PointF(r.X + r.Width * 0.77f, r.Y + r.Height * 0.32f),
            });
        }
        else
        {
            using var b = new SolidBrush(Color.White);
            g.FillPath(b, path);
            using var pen = new Pen(hot ? Theme.Accent : Color.FromArgb(0x94, 0xA3, 0xB8), hot ? 2.2f : 1.8f);
            g.DrawPath(pen, path);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _topIndex = ClampTop(_topIndex);
        SyncScroll();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = IndexFromPoint(e.Location);
        bool check = idx >= 0 && CheckboxRect(idx).Contains(e.Location);
        if (idx != _hoverIndex || check != _hoverCheck)
        {
            _hoverIndex = idx;
            _hoverCheck = check;
            Cursor = check ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1 || _hoverCheck)
        {
            _hoverIndex = -1;
            _hoverCheck = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            int idx = IndexFromPoint(e.Location);
            if (idx >= 0)
            {
                if (CheckboxRect(idx).Contains(e.Location) || e.Clicks >= 2)
                {
                    Toggled?.Invoke(Items[idx]);
                    return; // клик по чекбоксу не меняет выбранную программу
                }
                SelectedIndex = idx;
            }
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        int lines = SystemInformation.MouseWheelScrollLines;
        if (lines <= 0) lines = 3;
        TopIndex = _topIndex - e.Delta / 120 * lines;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int count = Items.Count;
        if (count == 0) { base.OnKeyDown(e); return; }
        int idx = _selectedIndex;
        switch (e.KeyCode)
        {
            case Keys.Space when SelectedItem is AppItem app:
                Toggled?.Invoke(app);
                e.Handled = true;
                return;
            case Keys.Up: idx = idx <= 0 ? 0 : idx - 1; break;
            case Keys.Down: idx = idx < 0 ? 0 : Math.Min(count - 1, idx + 1); break;
            case Keys.PageUp: idx = Math.Max(0, (idx < 0 ? 0 : idx) - VisibleRows); break;
            case Keys.PageDown: idx = Math.Min(count - 1, (idx < 0 ? 0 : idx) + VisibleRows); break;
            case Keys.Home: idx = 0; break;
            case Keys.End: idx = count - 1; break;
            default: base.OnKeyDown(e); return;
        }
        SelectedIndex = idx;
        EnsureVisible(idx);
        e.Handled = true;
    }

    private void EnsureVisible(int index)
    {
        int visible = VisibleRows;
        if (index < _topIndex) TopIndex = index;
        else if (index >= _topIndex + visible) TopIndex = index - visible + 1;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _nameFont.Dispose();
            _descFont.Dispose();
            _pillFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
