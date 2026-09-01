namespace SimpleStretch.UI;

public sealed class ConfirmDialog : Form
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private int _left;
    private readonly Label _count;

    public ConfirmDialog(string headline, int seconds = 12)
    {
        _left = seconds;

        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Text = "SimpleStretch";
        ClientSize = new Size(420, 190);

        var title = Theme.Lbl("Keep this display mode?", Theme.Big);
        title.Location = new Point(24, 22);
        Controls.Add(title);

        var detail = Theme.Lbl(headline, Theme.Body, Theme.Muted);
        detail.MaximumSize = new Size(370, 0);
        detail.Location = new Point(24, 56);
        Controls.Add(detail);

        _count = Theme.Lbl("", Theme.Small, Theme.Muted);
        _count.Location = new Point(24, 100);
        Controls.Add(_count);

        var keep = Theme.FlatButton("Keep it", Theme.Accent, Color.Black);
        keep.Font = Theme.H2;
        keep.SetBounds(24, 130, 170, 38);
        keep.DialogResult = DialogResult.OK;
        Controls.Add(keep);

        var revert = Theme.FlatButton("Revert");
        revert.Font = Theme.H2;
        revert.SetBounds(212, 130, 184, 38);
        revert.DialogResult = DialogResult.Cancel;
        Controls.Add(revert);

        AcceptButton = keep;
        CancelButton = revert;

        _timer.Tick += (_, _) =>
        {
            _left--;
            UpdateCount();
            if (_left <= 0)
            {
                _timer.Stop();
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
        UpdateCount();
        _timer.Start();
    }

    private void UpdateCount() => _count.Text = $"Reverting automatically in {_left} second{(_left == 1 ? "" : "s")}.";

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(this);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosed(e);
    }
}
