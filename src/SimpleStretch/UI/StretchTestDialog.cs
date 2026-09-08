using System.Drawing.Drawing2D;

namespace SimpleStretch.UI;

public enum StretchTestAnswer
{
    Unanswered,
    Stretched,
    NotStretched,
}

public sealed class StretchTestDialog : Form
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private int _left;

    public StretchTestAnswer Answer { get; private set; } = StretchTestAnswer.Unanswered;

    public StretchTestDialog(Rectangle screen, int seconds = 25)
    {
        _left = seconds;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Theme.Background;
        DoubleBuffered = true;
        KeyPreview = true;

        int w = screen.Width, h = screen.Height;
        int btnW = Math.Max(200, w / 5), btnH = Math.Max(44, h / 14);
        int gap = 24;
        int by = h - btnH - Math.Max(30, h / 14);

        var yes = Theme.FlatButton("It is a WIDE OVAL", Theme.Accent, Color.Black);
        yes.Font = Theme.Big;
        yes.SetBounds(w / 2 - btnW - gap / 2, by, btnW, btnH);
        yes.Click += (_, _) => Finish(StretchTestAnswer.Stretched);
        Controls.Add(yes);

        var no = Theme.FlatButton("It is a CIRCLE");
        no.Font = Theme.Big;
        no.SetBounds(w / 2 + gap / 2, by, btnW, btnH);
        no.Click += (_, _) => Finish(StretchTestAnswer.NotStretched);
        Controls.Add(no);

        _timer.Tick += (_, _) =>
        {
            _left--;
            if (_left <= 0) Finish(StretchTestAnswer.Unanswered);
            else Invalidate();
        };
        _timer.Start();

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Finish(StretchTestAnswer.Unanswered);
        };
    }

    private void Finish(StretchTestAnswer answer)
    {
        Answer = answer;
        _timer.Stop();
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Background);

        int w = ClientSize.Width, h = ClientSize.Height;
        int d = (int)(Math.Min(w, h) * 0.44);
        int ox = (w - d) / 2, oy = (int)(h * 0.46) - d / 2;

        using (var frame = new Pen(Theme.Border, 2))
            g.DrawRectangle(frame, ox, oy, d, d);

        using (var ring = new Pen(Theme.Accent, Math.Max(5f, h * 0.008f)))
            g.DrawEllipse(ring, ox, oy, d, d);

        var title = "Is this shape a circle, or a wide oval?";
        var sub = "A WIDE OVAL means stretching is working on this PC.";
        var sub2 = "A CIRCLE (with black bars at the sides) means it is not.";
        var timer = $"Closing in {_left}s. Escape cancels.";

        using var big = new Font("Segoe UI Semibold", Math.Max(16f, h * 0.030f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var mid = new Font("Segoe UI", Math.Max(12f, h * 0.020f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Theme.Text);
        using var muted = new SolidBrush(Theme.Muted);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center };

        g.DrawString(title, big, brush, new RectangleF(0, oy - h * 0.14f, w, h * 0.06f), fmt);
        g.DrawString(sub, mid, muted, new RectangleF(0, oy + d + h * 0.04f, w, h * 0.05f), fmt);
        g.DrawString(sub2, mid, muted, new RectangleF(0, oy + d + h * 0.09f, w, h * 0.05f), fmt);
        g.DrawString(timer, mid, muted, new RectangleF(0, oy + d + h * 0.15f, w, h * 0.05f), fmt);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosed(e);
    }
}
