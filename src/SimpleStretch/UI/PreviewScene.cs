using System.Drawing.Drawing2D;

namespace SimpleStretch.UI;

public enum SceneKind
{
    PlayerModel,
    TestPattern,
    Custom,
}

public static class PreviewScene
{
    public static Bitmap Render(SceneKind kind, int width, int height)
    {
        width = Math.Max(16, width);
        height = Math.Max(16, height);

        var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        if (kind == SceneKind.TestPattern) DrawTestPattern(g, width, height);
        else DrawPlayerScene(g, width, height);

        return bmp;
    }

    private static void DrawPlayerScene(Graphics g, int w, int h)
    {
        float horizon = h * 0.56f;

        using (var sky = new LinearGradientBrush(
                   new RectangleF(0, 0, w, horizon + 1),
                   Color.FromArgb(0x22, 0x2C, 0x42), Color.FromArgb(0x6B, 0x7E, 0x9B),
                   LinearGradientMode.Vertical))
            g.FillRectangle(sky, 0, 0, w, horizon + 1);

        using (var ground = new LinearGradientBrush(
                   new RectangleF(0, horizon, w, h - horizon + 1),
                   Color.FromArgb(0x4A, 0x40, 0x33), Color.FromArgb(0x1C, 0x18, 0x14),
                   LinearGradientMode.Vertical))
            g.FillRectangle(ground, 0, horizon, w, h - horizon + 1);

        using (var grid = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, h * 0.002f)))
        {
            float vpx = w * 0.5f;
            for (int i = -8; i <= 8; i++)
                g.DrawLine(grid, vpx, horizon, vpx + i * (w * 0.28f), h);

            for (int i = 1; i <= 7; i++)
            {
                float t = i / 8f;
                float y = horizon + (h - horizon) * t * t;
                g.DrawLine(grid, 0, y, w, y);
            }
        }

        DrawFigure(g, w * 0.74f, horizon + (h - horizon) * 0.30f, h * 0.20f, Color.FromArgb(0xD8, 0x5A, 0x4A));
        DrawFigure(g, w * 0.34f, h * 0.90f, h * 0.52f, Color.FromArgb(0xE8, 0x76, 0x5A));

        using (var ring = new Pen(Color.FromArgb(0x00, 0xE0, 0xA0), Math.Max(1.5f, h * 0.006f)))
        {
            float d = h * 0.22f;
            g.DrawEllipse(ring, w * 0.86f - d / 2f, h * 0.26f - d / 2f, d, d);
        }

        DrawCrosshair(g, w * 0.5f, h * 0.5f, h);
        DrawHud(g, w, h);
    }

    private static void DrawFigure(Graphics g, float cx, float feetY, float height, Color color)
    {
        using var body = new SolidBrush(color);
        using var dark = new SolidBrush(ControlPaint.Dark(color, 0.25f));
        using var edge = new Pen(Color.FromArgb(120, 0, 0, 0), Math.Max(1f, height * 0.02f));

        float headD = height * 0.17f;
        float torsoW = height * 0.28f;
        float torsoTop = feetY - height * 0.76f;
        float torsoBot = feetY - height * 0.40f;
        float legW = height * 0.10f;
        float armW = height * 0.075f;

        using (var sh = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
            g.FillEllipse(sh, cx - torsoW * 0.9f, feetY - height * 0.035f, torsoW * 1.8f, height * 0.07f);

        g.FillRectangle(dark, cx - legW * 1.15f, torsoBot, legW, feetY - torsoBot);
        g.FillRectangle(dark, cx + legW * 0.15f, torsoBot, legW, feetY - torsoBot);

        g.FillRectangle(dark, cx - torsoW / 2f - armW, torsoTop + height * 0.04f, armW, height * 0.30f);
        g.FillRectangle(dark, cx + torsoW / 2f, torsoTop + height * 0.04f, armW, height * 0.30f);

        var torso = new RectangleF(cx - torsoW / 2f, torsoTop, torsoW, torsoBot - torsoTop);
        g.FillRectangle(body, torso);
        g.DrawRectangle(edge, torso.X, torso.Y, torso.Width, torso.Height);

        var head = new RectangleF(cx - headD / 2f, torsoTop - headD * 1.12f, headD, headD);
        g.FillEllipse(body, head);
        g.DrawEllipse(edge, head);
    }

    private static void DrawCrosshair(Graphics g, float cx, float cy, float h)
    {
        using var pen = new Pen(Color.FromArgb(0xB6, 0xFF, 0x4A), Math.Max(1.5f, h * 0.005f));
        float gap = h * 0.018f;
        float len = h * 0.045f;
        g.DrawLine(pen, cx - gap - len, cy, cx - gap, cy);
        g.DrawLine(pen, cx + gap, cy, cx + gap + len, cy);
        g.DrawLine(pen, cx, cy - gap - len, cx, cy - gap);
        g.DrawLine(pen, cx, cy + gap, cx, cy + gap + len);
    }

    private static void DrawHud(Graphics g, int w, int h)
    {
        float pad = h * 0.045f;
        float barW = h * 0.34f, barH = h * 0.035f;

        using var back = new SolidBrush(Color.FromArgb(150, 0, 0, 0));
        using var hp = new SolidBrush(Color.FromArgb(0x4A, 0xD9, 0x7A));
        using var ammo = new SolidBrush(Color.FromArgb(0xF0, 0xD8, 0x6A));

        g.FillRectangle(back, pad, h - pad - barH, barW, barH);
        g.FillRectangle(hp, pad, h - pad - barH, barW * 0.68f, barH);

        g.FillRectangle(back, w - pad - barW * 0.55f, h - pad - barH, barW * 0.55f, barH);
        g.FillRectangle(ammo, w - pad - barW * 0.55f + barH * 0.2f, h - pad - barH + barH * 0.25f,
                        barW * 0.30f, barH * 0.5f);
    }

    private static void DrawTestPattern(Graphics g, int w, int h)
    {
        g.Clear(Color.FromArgb(0x14, 0x16, 0x1C));

        float cell = h / 9f;
        using (var grid = new Pen(Color.FromArgb(0x2E, 0x36, 0x46), Math.Max(1f, h * 0.003f)))
        {
            for (float x = w / 2f; x < w; x += cell) g.DrawLine(grid, x, 0, x, h);
            for (float x = w / 2f; x > 0; x -= cell) g.DrawLine(grid, x, 0, x, h);
            for (float y = h / 2f; y < h; y += cell) g.DrawLine(grid, 0, y, w, y);
            for (float y = h / 2f; y > 0; y -= cell) g.DrawLine(grid, 0, y, w, y);
        }

        float cx = w / 2f, cy = h / 2f;

        using (var ring = new Pen(Color.FromArgb(0x00, 0xE0, 0xA0), Math.Max(2f, h * 0.008f)))
            for (int i = 1; i <= 3; i++)
            {
                float d = h * 0.20f * i;
                g.DrawEllipse(ring, cx - d / 2f, cy - d / 2f, d, d);
            }

        using (var diag = new Pen(Color.FromArgb(0xE8, 0x76, 0x5A), Math.Max(1.5f, h * 0.005f)))
        {
            float r = h * 0.44f;
            g.DrawLine(diag, cx - r, cy - r, cx + r, cy + r);
            g.DrawLine(diag, cx - r, cy + r, cx + r, cy - r);
        }

        using (var corner = new Pen(Color.FromArgb(0xB6, 0xFF, 0x4A), Math.Max(2f, h * 0.008f)))
        {
            float s = h * 0.12f, m = h * 0.04f;
            g.DrawLine(corner, m, m, m + s, m); g.DrawLine(corner, m, m, m, m + s);
            g.DrawLine(corner, w - m, m, w - m - s, m); g.DrawLine(corner, w - m, m, w - m, m + s);
            g.DrawLine(corner, m, h - m, m + s, h - m); g.DrawLine(corner, m, h - m, m, h - m - s);
            g.DrawLine(corner, w - m, h - m, w - m - s, h - m); g.DrawLine(corner, w - m, h - m, w - m, h - m - s);
        }
    }
}
