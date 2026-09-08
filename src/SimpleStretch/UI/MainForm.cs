using System.Runtime.InteropServices;
using SimpleStretch.Core;
using SimpleStretch.Display;
using SimpleStretch.Native;

namespace SimpleStretch.UI;

public sealed class MainForm : Form
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mod, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int WM_HOTKEY = 0x0312;
    private const int WM_DISPLAYCHANGE = 0x007E;
    private const int HOTKEY_ID = 0xB01;
    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;
    private const uint VK_S = 0x53;

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly GameWatcher _watcher = new();

    private List<DisplayInfo> _displays = new();
    private DisplaySnapshot? _snapshot;
    private bool _isOn;
    private int _selW = 1280, _selH = 960;

    private const int MaxReasserts = 4;
    private int _assertedW, _assertedH;
    private int _reassertCount;
    private DateTime _reassertCooldownUntil = DateTime.MinValue;

    private readonly ComboBox _monitor = new();
    private readonly RadioButton _modeRes = new();
    private readonly RadioButton _modeBarsOnly = new();
    private readonly FlowLayoutPanel _presets = new();
    private readonly NumericUpDown _customW = new();
    private readonly NumericUpDown _customH = new();
    private readonly Button _toggle = new();
    private readonly Label _status = new();
    private readonly ListView _games = new();
    private readonly CheckBox _autoSwitch = new();
    private readonly NotifyIcon _tray = new();

    private readonly CheckBox _showPreview = new();
    private readonly PreviewPanel _preview = new();
    private readonly ComboBox _sceneBox = new();
    private readonly Button _loadImage = new();
    private readonly Label _previewNote = new();

    private const int NarrowWidth = 720;
    private const int WideWidth = 1152;

    public MainForm()
    {
        BuildUi();
        LoadDisplays();
        LoadGames();

        _watcher.GameStarted += OnGameStarted;
        _watcher.GameStopped += OnGameStopped;
        _watcher.Start(() => _settings.Games);

        AppDomain.CurrentDomain.ProcessExit += (_, _) => SafeRestore();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => SafeRestore();
    }

    private void BuildUi()
    {
        Text = "SimpleStretch";
        ClientSize = new Size(720, 726);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Icon = LoadAppIcon(32);

        var title = Theme.Lbl("SimpleStretch", Theme.H1);
        title.Location = new Point(24, 18);
        Controls.Add(title);

        var sub = Theme.Lbl("Stretched resolution for any game. No driver control panels.", Theme.Small, Theme.Muted);
        sub.Location = new Point(26, 50);
        Controls.Add(sub);

        var lblMon = Theme.Lbl("MONITOR", Theme.H2, Theme.Muted);
        lblMon.Location = new Point(24, 86);
        Controls.Add(lblMon);

        _monitor.DropDownStyle = ComboBoxStyle.DropDownList;
        _monitor.FlatStyle = FlatStyle.Flat;
        _monitor.BackColor = Theme.Card;
        _monitor.ForeColor = Theme.Text;
        _monitor.SetBounds(24, 108, 560, 28);
        _monitor.SelectedIndexChanged += (_, _) => RebuildPresets();
        Controls.Add(_monitor);

        var refresh = Theme.FlatButton("Refresh");
        refresh.SetBounds(592, 108, 104, 28);
        refresh.Click += (_, _) => LoadDisplays();
        Controls.Add(refresh);

        var test = Theme.FlatButton("Test my setup");
        if (!_settings.SetupVerified)
        {
            test.BackColor = Theme.AccentDim;
            test.ForeColor = Color.White;
            test.FlatAppearance.BorderColor = Theme.Accent;
        }
        test.SetBounds(560, 174, 136, 30);
        test.Click += (_, _) => RunSetupTest();
        Controls.Add(test);

        var lblMode = Theme.Lbl("MODE", Theme.H2, Theme.Muted);
        lblMode.Location = new Point(24, 152);
        Controls.Add(lblMode);

        StyleRadio(_modeRes, "Set a resolution and stretch it to fill the screen", 24, 176);
        _modeRes.Checked = !_settings.LastStretchOnly;
        _modeRes.CheckedChanged += (_, _) => UpdateModeEnabled();
        Controls.Add(_modeRes);

        StyleRadio(_modeBarsOnly, "Only remove the black bars - let the game choose its own resolution", 24, 202);
        _modeBarsOnly.Checked = _settings.LastStretchOnly;
        Controls.Add(_modeBarsOnly);

        var lblRes = Theme.Lbl("RESOLUTION", Theme.H2, Theme.Muted);
        lblRes.Location = new Point(24, 240);
        Controls.Add(lblRes);

        _presets.SetBounds(20, 262, 680, 128);
        _presets.BackColor = Theme.Background;
        _presets.Padding = new Padding(0);
        Controls.Add(_presets);

        var lblCustom = Theme.Lbl("Custom", Theme.Body, Theme.Muted);
        lblCustom.Location = new Point(24, 400);
        Controls.Add(lblCustom);

        StyleNumeric(_customW, 84, 396, 320, 16384);
        Controls.Add(_customW);

        var x = Theme.Lbl("x", Theme.Body, Theme.Muted);
        x.Location = new Point(163, 400);
        Controls.Add(x);

        StyleNumeric(_customH, 180, 396, 240, 16384);
        Controls.Add(_customH);

        var useCustom = Theme.FlatButton("Use this");
        useCustom.SetBounds(262, 395, 96, 28);
        useCustom.Click += (_, _) =>
        {
            _selW = (int)_customW.Value;
            _selH = (int)_customH.Value;
            HighlightPresets();
            UpdateStatus();
            if (_isOn) ApplyNow(silent: true);
        };
        Controls.Add(useCustom);

        _toggle.FlatStyle = FlatStyle.Flat;
        _toggle.Font = Theme.Big;
        _toggle.Cursor = Cursors.Hand;
        _toggle.UseVisualStyleBackColor = false;
        _toggle.FlatAppearance.BorderSize = 0;
        _toggle.SetBounds(24, 440, 672, 58);
        _toggle.Click += (_, _) => Toggle();
        Controls.Add(_toggle);

        _status.AutoSize = false;
        _status.SetBounds(24, 504, 672, 22);
        _status.Font = Theme.Small;
        _status.ForeColor = Theme.Muted;
        _status.TextAlign = ContentAlignment.MiddleCenter;
        Controls.Add(_status);

        var sep = new Panel { BackColor = Theme.Border };
        sep.SetBounds(24, 540, 672, 1);
        Controls.Add(sep);

        var lblGames = Theme.Lbl("AUTO-SWITCH WHEN THESE ARE RUNNING", Theme.H2, Theme.Muted);
        lblGames.Location = new Point(24, 556);
        Controls.Add(lblGames);

        _autoSwitch.Text = "Enabled";
        _autoSwitch.ForeColor = Theme.Text;
        _autoSwitch.FlatStyle = FlatStyle.Flat;
        _autoSwitch.Checked = _settings.AutoSwitchEnabled;
        _autoSwitch.SetBounds(614, 554, 84, 22);
        _autoSwitch.CheckedChanged += (_, _) =>
        {
            _settings.AutoSwitchEnabled = _autoSwitch.Checked;
            _settings.Save();
        };
        Controls.Add(_autoSwitch);

        _games.View = View.Details;
        _games.CheckBoxes = true;
        _games.FullRowSelect = true;
        _games.HideSelection = false;
        _games.BackColor = Theme.Card;
        _games.ForeColor = Theme.Text;
        _games.BorderStyle = BorderStyle.None;
        _games.Columns.Add("Game", 300);
        _games.Columns.Add("Executable", 190);
        _games.Columns.Add("Applies", 182);

        _games.OwnerDraw = true;
        _games.DrawColumnHeader += (_, e) =>
        {
            using var bg = new SolidBrush(Theme.Card);
            using var line = new Pen(Theme.Border);
            e.Graphics.FillRectangle(bg, e.Bounds);
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", Theme.Small, e.Bounds, Theme.Muted,
                                  TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding);
        };
        _games.DrawItem += (_, e) => e.DrawDefault = true;
        _games.DrawSubItem += (_, e) => e.DrawDefault = true;
        _games.SetBounds(24, 582, 672, 96);
        _games.ItemChecked += (_, e) =>
        {
            if (e.Item.Tag is GameProfile p)
            {
                p.Enabled = e.Item.Checked;
                _settings.Save();
            }
        };
        Controls.Add(_games);

        var add = Theme.FlatButton("Add game");
        add.SetBounds(24, 686, 110, 30);
        add.Click += (_, _) => AddGame();
        Controls.Add(add);

        var remove = Theme.FlatButton("Remove");
        remove.SetBounds(142, 686, 110, 30);
        remove.Click += (_, _) => RemoveGame();
        Controls.Add(remove);

        var setCur = Theme.FlatButton("Use current resolution for selected");
        setCur.SetBounds(260, 686, 240, 30);
        setCur.Click += (_, _) => SetSelectedToCurrent();
        Controls.Add(setCur);

        var hint = Theme.Lbl("Hotkey: Ctrl + Alt + S", Theme.Small, Theme.Muted);
        hint.Location = new Point(566, 692);
        Controls.Add(hint);

        BuildPreview();

        _tray.Icon = LoadAppIcon(SystemInformation.SmallIconSize.Width);
        _tray.Text = "SimpleStretch";
        _tray.Visible = true;
        _tray.DoubleClick += (_, _) => ShowFromTray();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => ShowFromTray());
        menu.Items.Add("Toggle stretch", null, (_, _) => Toggle());
        menu.Items.Add("Reset display", null, (_, _) =>
        {
            if (_snapshot is not null) SafeRestore();
            else DisplayService.ResetToNative();
            _isOn = false;
            LoadDisplays_Quiet();
            UpdateToggleVisual();
            UpdateStatus();
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => { _forceClose = true; Close(); });
        _tray.ContextMenuStrip = menu;

        UpdateModeEnabled();
        UpdateToggleVisual();

        Shown += (_, _) => ActiveControl = _toggle;
    }

    private void BuildPreview()
    {
        _showPreview.Text = "Show preview";
        _showPreview.ForeColor = Theme.Text;
        _showPreview.FlatStyle = FlatStyle.Flat;
        _showPreview.Checked = _settings.ShowPreview;
        _showPreview.SetBounds(571, 20, 130, 24);
        _showPreview.CheckedChanged += (_, _) =>
        {
            _settings.ShowPreview = _showPreview.Checked;
            _settings.Save();
            ApplyPreviewVisibility();
        };
        Controls.Add(_showPreview);

        var sep = new Panel { BackColor = Theme.Border };
        sep.SetBounds(NarrowWidth, 20, 1, 690);
        sep.Name = "previewSeparator";
        Controls.Add(sep);

        var lbl = Theme.Lbl("PREVIEW", Theme.H2, Theme.Muted);
        lbl.Name = "previewTitle";
        lbl.Location = new Point(NarrowWidth + 24, 22);
        Controls.Add(lbl);

        _preview.SetBounds(NarrowWidth + 24, 52, 384, 520);
        Controls.Add(_preview);

        _sceneBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _sceneBox.FlatStyle = FlatStyle.Flat;
        _sceneBox.BackColor = Theme.Card;
        _sceneBox.ForeColor = Theme.Text;
        _sceneBox.Items.AddRange(new object[] { "Player model", "Test pattern", "My own screenshot" });
        _sceneBox.SetBounds(NarrowWidth + 24, 588, 230, 28);
        _sceneBox.SelectedIndexChanged += (_, _) => OnSceneChanged();
        Controls.Add(_sceneBox);

        _loadImage.Text = "Load image...";
        _loadImage.FlatStyle = FlatStyle.Flat;
        _loadImage.BackColor = Theme.Card;
        _loadImage.ForeColor = Theme.Text;
        _loadImage.Font = Theme.Body;
        _loadImage.Cursor = Cursors.Hand;
        _loadImage.UseVisualStyleBackColor = false;
        _loadImage.FlatAppearance.BorderColor = Theme.Border;
        _loadImage.SetBounds(NarrowWidth + 262, 588, 146, 28);
        _loadImage.Click += (_, _) => LoadPreviewImage();
        Controls.Add(_loadImage);

        _previewNote.SetBounds(NarrowWidth + 24, 626, 384, 84);
        _previewNote.Font = Theme.Small;
        _previewNote.ForeColor = Theme.Muted;
        _previewNote.Text =
            "The sample scenes are drawn by SimpleStretch, not real game footage. " +
            "Load a screenshot from your own game to see exactly how it will look.";
        Controls.Add(_previewNote);

        int scene = Math.Clamp(_settings.PreviewScene, 0, 2);
        if (scene == 2 && !TryLoadImage(_settings.PreviewImagePath)) scene = 0;
        _sceneBox.SelectedIndex = scene;

        ApplyPreviewVisibility();
    }

    private void OnSceneChanged()
    {
        _settings.PreviewScene = _sceneBox.SelectedIndex;
        _settings.Save();

        switch (_sceneBox.SelectedIndex)
        {
            case 1:
                _preview.Scene = SceneKind.TestPattern;
                break;
            case 2 when _preview.HasCustomImage:
                _preview.Scene = SceneKind.Custom;
                break;
            case 2:
                LoadPreviewImage();
                break;
            default:
                _preview.Scene = SceneKind.PlayerModel;
                break;
        }
    }

    private bool TryLoadImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        try
        {
            using var fs = File.OpenRead(path);
            using var tmp = Image.FromStream(fs);
            _preview.SetCustomImage(new Bitmap(tmp));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void LoadPreviewImage()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Pick a screenshot to preview",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All files (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        if (TryLoadImage(dlg.FileName))
        {
            _settings.PreviewImagePath = dlg.FileName;
            _settings.PreviewScene = 2;
            _settings.Save();
            if (_sceneBox.SelectedIndex != 2) _sceneBox.SelectedIndex = 2;
            _preview.Scene = SceneKind.Custom;
        }
        else
        {
            MessageBox.Show(this, "That image could not be opened.", "SimpleStretch",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (_sceneBox.SelectedIndex == 2) _sceneBox.SelectedIndex = 0;
        }
    }

    private void ApplyPreviewVisibility()
    {
        bool on = _showPreview.Checked;

        _preview.Visible = on;
        _sceneBox.Visible = on;
        _loadImage.Visible = on;
        _previewNote.Visible = on;
        foreach (Control c in Controls)
            if (c.Name is "previewSeparator" or "previewTitle")
                c.Visible = on;

        ClientSize = new Size(on ? WideWidth : NarrowWidth, ClientSize.Height);
        if (on) RefreshPreview();
    }

    private void RefreshPreview()
    {
        if (!_showPreview.Checked) return;
        var d = Current;
        if (d is not null) _preview.SetNative(d.NativeWidth, d.NativeHeight);
        _preview.SetSource(_selW, _selH);
    }

    private static void StyleRadio(RadioButton r, string text, int x, int y)
    {
        r.Text = text;
        r.ForeColor = Theme.Text;
        r.FlatStyle = FlatStyle.Flat;
        r.AutoSize = true;
        r.Location = new Point(x, y);
    }

    private static void StyleNumeric(NumericUpDown n, int x, int y, int min, int max)
    {
        n.Minimum = min;
        n.Maximum = max;
        n.BackColor = Theme.Card;
        n.ForeColor = Theme.Text;
        n.BorderStyle = BorderStyle.FixedSingle;
        n.SetBounds(x, y, 72, 26);
    }

    private static byte[]? _iconBytes;

    public static Icon LoadAppIcon(int size)
    {
        try
        {
            if (_iconBytes is null)
            {
                using var s = typeof(MainForm).Assembly.GetManifestResourceStream("SimpleStretch.app.ico");
                if (s is not null)
                {
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    _iconBytes = ms.ToArray();
                }
            }

            if (_iconBytes is not null)
            {
                using var ms = new MemoryStream(_iconBytes);
                return new Icon(ms, size, size);
            }
        }
        catch
        {
        }
        return MakeIcon();
    }

    private static Icon MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new SolidBrush(Color.FromArgb(0x1A, 0x1C, 0x22));
            g.FillRectangle(bg, 0, 0, 32, 32);
            using var pen = new Pen(Theme.Accent, 2.5f);

            g.DrawEllipse(pen, 3, 9, 26, 14);
            using var dim = new Pen(Color.FromArgb(90, Theme.Accent), 1.5f);
            g.DrawRectangle(dim, 3, 3, 26, 26);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    private DisplayInfo? Current =>
        _monitor.SelectedIndex >= 0 && _monitor.SelectedIndex < _displays.Count
            ? _displays[_monitor.SelectedIndex]
            : null;

    private void LoadDisplays()
    {
        try
        {
            _displays = DisplayService.GetDisplays();
        }
        catch (Exception ex)
        {
            _displays = new List<DisplayInfo>();
            _status.Text = "Could not read display configuration: " + ex.Message;
        }

        _monitor.Items.Clear();
        foreach (var d in _displays)
            _monitor.Items.Add($"{d.Name}   -   {d.NativeText} @ {d.RefreshHz:0.##} Hz{(d.IsPrimary ? "   (primary)" : "")}");

        if (_monitor.Items.Count > 0)
        {
            int idx = 0;
            if (_settings.LastDisplayKey is { } k)
            {
                int found = _displays.FindIndex(d => d.Key.ToString() == k);
                if (found >= 0) idx = found;
            }
            _monitor.SelectedIndex = idx;
        }

        RebuildPresets();
    }

    private void RebuildPresets()
    {
        _presets.Controls.Clear();
        var d = Current;
        if (d is null) return;

        _settings.LastDisplayKey = d.Key.ToString();

        foreach (var p in Presets.For(d.NativeWidth, d.NativeHeight).Take(8))
        {
            var b = Theme.FlatButton($"{p.Text}\n{p.Aspect}");
            b.Size = new Size(160, 56);
            b.Margin = new Padding(4);
            b.Tag = p;
            b.Click += (_, _) =>
            {
                _selW = p.Width;
                _selH = p.Height;
                _customW.Value = p.Width;
                _customH.Value = p.Height;
                HighlightPresets();
                UpdateStatus();
                if (_isOn) ApplyNow(silent: true);
            };
            _presets.Controls.Add(b);
        }

        _selW = Math.Min(_settings.LastWidth, d.NativeWidth);
        _selH = Math.Min(_settings.LastHeight, d.NativeHeight);
        _customW.Value = _selW;
        _customH.Value = _selH;

        HighlightPresets();
        UpdateStatus();
    }

    private void HighlightPresets()
    {
        foreach (Control c in _presets.Controls)
        {
            if (c is not Button b || b.Tag is not Preset p) continue;
            bool on = p.Width == _selW && p.Height == _selH;
            b.BackColor = on ? Theme.AccentDim : Theme.Card;
            b.ForeColor = on ? Color.White : Theme.Text;
            b.FlatAppearance.BorderColor = on ? Theme.Accent : Theme.Border;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(b.BackColor, 0.15f);
        }

        RefreshPreview();
    }

    private void UpdateModeEnabled()
    {
        bool resMode = _modeRes.Checked;
        _presets.Enabled = resMode;
        _customW.Enabled = _customH.Enabled = resMode;
        UpdateStatus();
    }

    private void LoadGames()
    {
        _games.Items.Clear();
        foreach (var p in _settings.Games)
        {
            var it = new ListViewItem(new[] { p.Label, p.Exe, p.ResolutionText })
            {
                Checked = p.Enabled,
                Tag = p,
            };
            _games.Items.Add(it);
        }
    }

    private void Toggle()
    {
        if (_isOn) TurnOff();
        else ApplyNow(silent: false);
    }

    private void ApplyNow(bool silent)
    {
        var d = Current;
        if (d is null) return;

        _snapshot ??= DisplayService.Capture();

        ApplyResult r = _modeBarsOnly.Checked
            ? DisplayService.ApplyScalingOnly(d.Key)
            : DisplayService.ApplyStretch(d.Key, _selW, _selH, SavedMethod);

        if (!r.Ok)
        {
            _status.ForeColor = Theme.Danger;
            _status.Text = r.Message;
            return;
        }

        _isOn = true;
        _settings.LastWidth = _selW;
        _settings.LastHeight = _selH;
        _settings.LastStretchOnly = _modeBarsOnly.Checked;
        _settings.Save();

        MarkAsserted();
        LoadDisplays_Quiet();
        UpdateToggleVisual();
        UpdateStatus();

        if (!silent && _settings.ConfirmOnApply && !_modeBarsOnly.Checked)
        {
            using var dlg = new ConfirmDialog($"{_selW} x {_selH} stretched to fill {d.NativeText} on {d.Name}.");
            if (dlg.ShowDialog(this) != DialogResult.OK)
                TurnOff();
        }
    }

    private ScalingMethod SavedMethod =>
        _settings.ScalingMethod == 1 ? ScalingMethod.Display : ScalingMethod.Gpu;

    private static Rectangle ScreenFor(int width, int height)
    {
        foreach (var sc in Screen.AllScreens)
            if (sc.Bounds.Width == width && sc.Bounds.Height == height)
                return sc.Bounds;
        return Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, width, height);
    }

    private StretchTestAnswer AskWithMethod(DisplayInfo d, int w, int h, ScalingMethod method)
    {
        var applied = DisplayService.ApplyStretch(d.Key, w, h, method);
        if (!applied.Ok)
        {
            _status.ForeColor = Theme.Danger;
            _status.Text = applied.Message;
            return StretchTestAnswer.Unanswered;
        }

        Application.DoEvents();
        Thread.Sleep(900);

        using var dlg = new StretchTestDialog(ScreenFor(w, h));
        dlg.ShowDialog(this);
        return dlg.Answer;
    }

    private void RunSetupTest()
    {
        var d = Current;
        if (d is null) return;

        int w = Math.Min(_selW, d.NativeWidth);
        int h = Math.Min(_selH, d.NativeHeight);
        if (w >= d.NativeWidth && h >= d.NativeHeight)
        {
            MessageBox.Show(this, "Pick a resolution smaller than the monitor first, then run the test.",
                            "SimpleStretch", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool wasOn = _isOn;
        var snapshot = _snapshot ?? DisplayService.Capture();

        try
        {
            var answer = AskWithMethod(d, w, h, ScalingMethod.Gpu);

            if (answer == StretchTestAnswer.Stretched)
            {
                Save(0, "Stretching works on this PC using GPU scaling.");
                return;
            }

            if (answer == StretchTestAnswer.Unanswered) return;

            var second = AskWithMethod(d, w, h, ScalingMethod.Display);

            if (second == StretchTestAnswer.Stretched)
            {
                Save(1, "Your GPU driver ignored the first method. Switched to monitor scaling, which works.");
                return;
            }

            if (second == StretchTestAnswer.NotStretched)
            {
                _settings.SetupVerified = false;
                _settings.Save();
                string gap = Environment.NewLine + Environment.NewLine;
                MessageBox.Show(this,
                    "Neither scaling method stretched the image on this PC." + gap +
                    "Your monitor is most likely doing the scaling and is set to keep the aspect ratio. " +
                    "Open the monitor's own on-screen menu and set its image or aspect setting to Full or Stretch." + gap +
                    $"This display is driven by {d.Gpu}.",
                    "SimpleStretch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            DisplayService.Restore(snapshot);
            if (_snapshot is null) _isOn = false;
            _isOn = wasOn && _isOn;
            LoadDisplays_Quiet();
            UpdateToggleVisual();
            UpdateStatus();
        }

        void Save(int method, string message)
        {
            _settings.ScalingMethod = method;
            _settings.SetupVerified = true;
            _settings.Save();
            MessageBox.Show(this, message, "SimpleStretch", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void MarkAsserted()
    {
        var live = Current is null ? null : DisplayService.Find(Current.Key);
        _assertedW = live?.CurrentWidth ?? 0;
        _assertedH = live?.CurrentHeight ?? 0;
        _reassertCount = 0;
        _reassertCooldownUntil = DateTime.MinValue;
    }

    private void TurnOff()
    {
        _assertedW = _assertedH = 0;
        _reassertCount = 0;
        SafeRestore();
        UpdateToggleVisual();
        LoadDisplays_Quiet();
        UpdateStatus();
    }

    private void SafeRestore()
    {
        try
        {
            if (_snapshot is not null)
            {
                DisplayService.Restore(_snapshot);
                _snapshot = null;
            }
        }
        catch
        {
        }
        _isOn = false;
    }

    private void LoadDisplays_Quiet()
    {
        try
        {
            _displays = DisplayService.GetDisplays();
        }
        catch
        {
        }
    }

    private void UpdateToggleVisual()
    {
        _toggle.Text = _isOn ? "TURN OFF" : "TURN ON";
        _toggle.BackColor = _isOn ? Theme.Danger : Theme.Accent;
        _toggle.ForeColor = _isOn ? Color.White : Color.Black;
        _tray.Text = _isOn ? "SimpleStretch - stretch is ON" : "SimpleStretch";
    }

    private void UpdateStatus()
    {
        var d = Current;
        _status.ForeColor = Theme.Muted;

        if (d is null)
        {
            _status.Text = "No display detected.";
            return;
        }

        if (_isOn)
        {
            _status.Text = _modeBarsOnly.Checked
                ? $"ON - forcing full-screen scaling on {d.Name}. {PixelLoadText(d)}"
                : $"ON - desktop is {d.CurrentText}, stretched across {d.NativeText}. {PixelLoadText(d)}";
        }
        else
        {
            _status.Text = _modeBarsOnly.Checked
                ? $"Off - {d.Name} is at {d.CurrentText}. The game picks the resolution, so frame rate is unchanged."
                : $"Off - will set {_selW} x {_selH} ({Presets.DescribeAspect(_selW, _selH)}) stretched across {d.NativeText}. {PredictedSavingText(d)}";
        }
    }

    private static int PercentFewer(long pixels, long nativePixels)
    {
        if (nativePixels <= 0) return 0;
        return (int)Math.Round(100.0 - pixels * 100.0 / nativePixels);
    }

    private string PixelLoadText(DisplayInfo d)
    {
        long now = (long)d.CurrentWidth * d.CurrentHeight;
        long native = (long)d.NativeWidth * d.NativeHeight;
        int pct = PercentFewer(now, native);
        if (now >= native || pct < 1) return "Rendering at full resolution, so no frame rate gain.";
        return $"Rendering {pct}% fewer pixels than native.";
    }

    private string PredictedSavingText(DisplayInfo d)
    {
        long target = (long)_selW * _selH;
        long native = (long)d.NativeWidth * d.NativeHeight;
        int pct = PercentFewer(target, native);
        if (target >= native || pct < 1) return "That is not fewer pixels, so expect no frame rate gain.";
        return $"About {pct}% fewer pixels to render.";
    }

    private void AddGame()
    {
        using var dlg = new AddGameDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedExe)) return;

        if (_settings.Games.Any(g => g.Exe.Equals(dlg.SelectedExe, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, $"{dlg.SelectedExe} is already in the list.", "SimpleStretch",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _settings.Games.Add(new GameProfile
        {
            Exe = dlg.SelectedExe,
            Label = string.IsNullOrWhiteSpace(dlg.SelectedLabel) ? dlg.SelectedExe : dlg.SelectedLabel,
            Width = _selW,
            Height = _selH,
            StretchOnly = _modeBarsOnly.Checked,
            Enabled = true,
        });
        _settings.Save();
        LoadGames();
        _watcher.ResetBaseline();
    }

    private void RemoveGame()
    {
        if (_games.SelectedItems.Count == 0) return;
        if (_games.SelectedItems[0].Tag is not GameProfile p) return;

        _settings.Games.Remove(p);
        _settings.Save();
        LoadGames();
    }

    private void SetSelectedToCurrent()
    {
        if (_games.SelectedItems.Count == 0) return;
        if (_games.SelectedItems[0].Tag is not GameProfile p) return;

        p.Width = _selW;
        p.Height = _selH;
        p.StretchOnly = _modeBarsOnly.Checked;
        _settings.Save();
        LoadGames();
    }

    private void OnGameStarted(GameProfile p)
    {
        if (!_settings.AutoSwitchEnabled) return;

        var d = Current;
        if (d is null) return;

        _snapshot ??= DisplayService.Capture();

        var r = p.StretchOnly
            ? DisplayService.ApplyScalingOnly(d.Key)
            : DisplayService.ApplyStretch(d.Key, p.Width, p.Height, SavedMethod);

        if (r.Ok)
        {
            _isOn = true;
            MarkAsserted();
            UpdateToggleVisual();
            LoadDisplays_Quiet();
            UpdateStatus();
            _tray.ShowBalloonTip(2500, "SimpleStretch", $"{p.Label}: {p.ResolutionText}", ToolTipIcon.None);
            if (Visible) Hide();
        }
    }

    private void OnGameStopped(GameProfile p)
    {
        if (!_settings.AutoSwitchEnabled) return;
        if (!_isOn) return;

        TurnOff();
        _tray.ShowBalloonTip(2000, "SimpleStretch", $"{p.Label} closed - display restored.", ToolTipIcon.None);
    }

    private bool _forceClose;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(this);
        RegisterHotKey(Handle, HOTKEY_ID, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_S);
    }

    private void OnDisplayChangedWhileOn()
    {
        var d = Current;
        if (d is null) return;

        var live = DisplayService.Find(d.Key);
        if (live is null) return;

        if (live.CurrentWidth == _assertedW && live.CurrentHeight == _assertedH) return;

        if (DateTime.UtcNow < _reassertCooldownUntil) return;

        if (_reassertCount >= MaxReasserts)
        {
            _status.ForeColor = Theme.Danger;
            _status.Text = "Something else keeps changing the display mode. Stopped re-applying the stretch.";
            return;
        }

        _reassertCount++;
        _reassertCooldownUntil = DateTime.UtcNow.AddSeconds(5);
        DisplayService.ApplyScalingOnly(d.Key);

        _assertedW = live.CurrentWidth;
        _assertedH = live.CurrentHeight;
        LoadDisplays_Quiet();
        UpdateStatus();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
        {
            Toggle();
            return;
        }

        if (m.Msg != 0 && m.Msg == Program.WM_SHOW_EXISTING)
        {
            ShowFromTray();
            return;
        }

        if (m.Msg == WM_DISPLAYCHANGE && _isOn)
            OnDisplayChangedWhileOn();

        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_forceClose && _settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();

            if (!_settings.TrayHintShown)
            {
                _settings.TrayHintShown = true;
                _settings.Save();
                _tray.ShowBalloonTip(4000, "SimpleStretch is still running",
                                     "Auto-switch keeps working. Right-click the tray icon to exit.",
                                     ToolTipIcon.Info);
            }
            return;
        }

        SafeRestore();
        UnregisterHotKey(Handle, HOTKEY_ID);
        _tray.Visible = false;
        _tray.Dispose();
        _watcher.Dispose();
        _settings.Save();
        base.OnFormClosing(e);
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        LoadDisplays();
    }
}
