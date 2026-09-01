using System.Diagnostics;
using SimpleStretch.Core;

namespace SimpleStretch.UI;

public sealed class AddGameDialog : Form
{
    public string SelectedExe { get; private set; } = "";
    public string SelectedLabel { get; private set; } = "";

    private readonly ListView _list;

    public AddGameDialog()
    {
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Text = "Add a game";
        ClientSize = new Size(460, 460);

        var title = Theme.Lbl("Pick a running app", Theme.Big);
        title.Location = new Point(20, 18);
        Controls.Add(title);

        var hint = Theme.Lbl("Start the game first, then pick it here. Or browse for its .exe.",
                             Theme.Small, Theme.Muted);
        hint.Location = new Point(20, 48);
        Controls.Add(hint);

        _list = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Body,
        };
        _list.Columns.Add("Application", 250);
        _list.Columns.Add("Executable", 175);
        _list.SetBounds(20, 76, 420, 290);
        _list.DoubleClick += (_, _) => Accept();
        Controls.Add(_list);

        var refresh = Theme.FlatButton("Refresh");
        refresh.SetBounds(20, 378, 100, 32);
        refresh.Click += (_, _) => Populate();
        Controls.Add(refresh);

        var browse = Theme.FlatButton("Browse for .exe...");
        browse.SetBounds(128, 378, 150, 32);
        browse.Click += (_, _) => Browse();
        Controls.Add(browse);

        var ok = Theme.FlatButton("Add", Theme.Accent, Color.Black);
        ok.Font = Theme.H2;
        ok.SetBounds(286, 378, 74, 32);
        ok.Click += (_, _) => Accept();
        Controls.Add(ok);

        var cancel = Theme.FlatButton("Cancel");
        cancel.SetBounds(368, 378, 72, 32);
        cancel.DialogResult = DialogResult.Cancel;
        Controls.Add(cancel);

        CancelButton = cancel;
        Populate();
    }

    private void Populate()
    {
        _list.BeginUpdate();
        _list.Items.Clear();

        IEnumerable<Process> procs;
        try
        {
            procs = Process.GetProcesses();
        }
        catch
        {
            _list.EndUpdate();
            return;
        }

        var rows = new List<(string label, string exe)>();
        foreach (var p in procs)
        {
            try
            {
                if (p.MainWindowHandle == IntPtr.Zero) continue;
                if (string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;

                string exe = p.ProcessName + ".exe";
                if (exe.Equals("SimpleStretch.exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (rows.Any(r => r.exe.Equals(exe, StringComparison.OrdinalIgnoreCase))) continue;

                rows.Add((p.MainWindowTitle.Trim(), exe));
            }
            catch
            {
            }
            finally
            {
                p.Dispose();
            }
        }

        foreach (var (label, exe) in rows.OrderBy(r => r.label, StringComparer.CurrentCultureIgnoreCase))
            _list.Items.Add(new ListViewItem(new[] { label, exe }));

        _list.EndUpdate();
    }

    private void Browse()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select the game executable",
            Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        SelectedExe = Path.GetFileName(dlg.FileName);
        SelectedLabel = Path.GetFileNameWithoutExtension(dlg.FileName);
        DialogResult = DialogResult.OK;
        Close();
    }

    private void Accept()
    {
        if (_list.SelectedItems.Count == 0) return;
        var item = _list.SelectedItems[0];
        SelectedLabel = item.SubItems[0].Text;
        SelectedExe = item.SubItems[1].Text;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(this);
    }
}
