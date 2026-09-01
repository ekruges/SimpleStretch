using System.Drawing.Drawing2D;

namespace SimpleStretch.UI;

public sealed class PreviewPanel : Control
{
    private int _srcW = 1280, _srcH = 960;
    private int _natW = 1920, _natH = 1080;
    private SceneKind _scene = SceneKind.PlayerModel;
    private Image? _custom;

    private Bitmap? _cache;
    private string _cacheKey = "";

    public PreviewPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Background;
    }

    public void SetSource(int width, int height)
    {
        if (width == _srcW && height == _srcH) return;
        _srcW = Math.Max(1, width);
        _srcH = Math.Max(1, height);
        Invalidate();
    }

    public void SetNative(int width, int height)
    {
        if (width == _natW && height == _natH) return;
        _natW = Math.Max(1, width);
        _natH = Math.Max(1, height);
        Invalidate();
    }

    public SceneKind Scene
    {
        get => _scene;
        set { _scene = value; Invalidate(); }
    }

    public void SetCustomImage(Image? image)
    {
        if (ReferenceEquals(_custom, image)) return;
        _custom?.Dispose();
        _custom = image;
        _scene = image is null ? SceneKind.PlayerModel : SceneKind.Custom;
        Invalidate();
    }

    public bool HasCustomImage => _custom is not null;

    private Image GetSource()
    {
        if (_scene == SceneKind.Custom && _custom is not null) return _custom;

        const int renderHeight = 540;
        int renderWidth = Math.Max(16, (int)Math.Round(renderHeight * (double)_srcW / _srcH));

        string key = $"{_scene}|{renderWidth}x{renderHeight}";
        if (_cache is not null && _cacheKey == key) return _cache;

        _cache?.Dispose();
        _cache = PreviewScene.Render(_scene, renderWidth, renderHeight);
        _cacheKey = key;
        return _cache;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Background);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int w = ClientSize.Width;
        if (w < 40) return;

        int paneW = w;
        int paneH = Math.Max(1, (int)Math.Round(paneW * (double)_natH / _natW));

        const int labelH = 20;
        const int gap = 14;

        int y = 0;
        DrawPane(g, new Rectangle(0, y + labelH, paneW, paneH),
                 "WITHOUT STRETCH", $"{_srcW}x{_srcH} letterboxed", false, y);

        y += labelH + paneH + gap;
        DrawPane(g, new Rectangle(0, y + labelH, paneW, paneH),
                 "WITH STRETCH", $"{_srcW}x{_srcH} filling {_natW}x{_natH}", true, y);
    }

    private void DrawPane(Graphics g, Rectangle box, string label, string detail, bool stretch, int labelY)
    {
        TextRenderer.DrawText(g, label, Theme.H2, new Point(0, labelY),
                              stretch ? Theme.Accent : Theme.Muted);
        var sz = TextRenderer.MeasureText(label, Theme.H2);
        TextRenderer.DrawText(g, detail, Theme.Small, new Point(sz.Width + 8, labelY + 3), Theme.Muted);

        using (var screen = new SolidBrush(Color.Black))
            g.FillRectangle(screen, box);

        var src = GetSource();
        Rectangle dest;

        if (stretch)
        {
            dest = box;
        }
        else
        {
            double scale = Math.Min((double)box.Width / src.Width, (double)box.Height / src.Height);
            int dw = Math.Max(1, (int)Math.Round(src.Width * scale));
            int dh = Math.Max(1, (int)Math.Round(src.Height * scale));
            dest = new Rectangle(box.X + (box.Width - dw) / 2, box.Y + (box.Height - dh) / 2, dw, dh);
        }

        g.DrawImage(src, dest);

        using var border = new Pen(stretch ? Theme.Accent : Theme.Border);
        g.DrawRectangle(border, box.X, box.Y, box.Width - 1, box.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache?.Dispose();
            _custom?.Dispose();
        }
        base.Dispose(disposing);
    }
}
