using System.Diagnostics;

namespace BlackBars;

public sealed class MainForm : Form
{
    private enum Phase { Idle, WaitingForGame, GameRunning }

    private const string Cs2Process = "cs2";
    private const string Cs2SteamUri = "steam://rungameid/730";

    private readonly ComboBox _display = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _resolution = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly CheckBox _allAspects = new() { Text = "Show all aspect ratios", AutoSize = true };
    private readonly RadioButton _blackBars = new() { Text = "Black bars (keep aspect ratio)", AutoSize = true, Checked = true };
    private readonly RadioButton _stretched = new() { Text = "Stretched (fill screen)", AutoSize = true };
    private readonly RadioButton _centered = new() { Text = "Centered (no scaling, 1:1 pixels)", AutoSize = true };
    private readonly CheckBox _launch = new() { Text = "Launch CS2 through Steam after applying (untick for FACEIT client)", AutoSize = true };
    private readonly CheckBox _autoRestore = new() { Text = "Restore my normal resolution automatically when CS2 closes", AutoSize = true };
    private readonly Button _start = new() { Text = "Apply && Play", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
    private readonly Button _restore = new() { Text = "Restore desktop now", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
    private readonly Button _refresh = new() { Text = "Refresh", AutoSize = true };
    private readonly Label _status = new() { AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont ?? SystemFonts.DefaultFont, FontStyle.Bold) };
    private readonly TextBox _log = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
        BackColor = SystemColors.Window, Font = new Font(FontFamily.GenericMonospace, 9f),
    };
    private readonly System.Windows.Forms.Timer _watch = new() { Interval = 2000 };

    private Settings _settings = AppState.LoadSettings();
    private Phase _phase = Phase.Idle;

    public MainForm()
    {
        Text = "CS2 Black Bars for AMD";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(620, 560);
        Size = new Size(680, 620);
        Font = SystemFonts.MessageBoxFont ?? Font;

        BuildLayout();

        _display.SelectedIndexChanged += (_, _) => LoadResolutions();
        _allAspects.CheckedChanged += (_, _) => LoadResolutions();
        _refresh.Click += (_, _) => LoadDisplays();
        _start.Click += (_, _) => StartSession();
        _restore.Click += (_, _) => RestoreDesktop("Restored by you.");
        _watch.Tick += (_, _) => WatchTick();

        _launch.Checked = _settings.LaunchCs2;
        _autoRestore.Checked = _settings.AutoRestore;
        _stretched.Checked = _settings.Scaling == (uint)ScalingMode.Stretched;
        _centered.Checked = _settings.Scaling == (uint)ScalingMode.Centered;
        _blackBars.Checked = !_stretched.Checked && !_centered.Checked;

        LoadDisplays();
        SetPhase(Phase.Idle);
        Shown += (_, _) => CheckLeftoverRestore();
        FormClosing += OnClosing;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12), AutoSize = false };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var displayRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
        displayRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        displayRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        displayRow.Controls.Add(_display, 0, 0);
        displayRow.Controls.Add(_refresh, 1, 0);

        AddRow(root, "Monitor:", displayRow);
        AddRow(root, "Resolution:", _resolution);
        AddRow(root, "", _allAspects);

        var scaling = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
        scaling.Controls.AddRange(new Control[] { _blackBars, _stretched, _centered });
        AddRow(root, "Scaling:", scaling);

        var options = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
        options.Controls.AddRange(new Control[] { _launch, _autoRestore });
        AddRow(root, "Options:", options);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 4) };
        buttons.Controls.AddRange(new Control[] { _start, _restore });
        AddRow(root, "", buttons);
        AddRow(root, "Status:", _status);

        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(_log, 0, root.RowCount);
        root.SetColumnSpan(_log, 2);
        root.RowCount++;

        Controls.Add(root);
        AcceptButton = _start;
    }

    private static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 7, 8, 0) }, 0, t.RowCount);
        t.Controls.Add(c, 1, t.RowCount);
        t.RowCount++;
    }

    // ---------- data ----------

    private void LoadDisplays()
    {
        try
        {
            var displays = DisplayManager.GetDisplays();
            _display.Items.Clear();
            foreach (var d in displays) _display.Items.Add(d);

            int idx = displays.FindIndex(d => d.MonitorPath == _settings.MonitorPath);
            if (idx < 0) idx = displays.FindIndex(d => d.IsPrimary);
            if (idx < 0 && displays.Count > 0) idx = 0;
            _display.SelectedIndex = idx;

            foreach (var d in displays)
                Log($"Found {d.FriendlyName} {d.GdiName}: desktop {d.DesktopWidth}x{d.DesktopHeight}, " +
                    $"signal {d.OutputWidth}x{d.OutputHeight} @ {d.RefreshHz:0.##} Hz, native {d.NativeWidth}x{d.NativeHeight}, scaling={ScalingName(d.Scaling)}");
        }
        catch (Exception ex)
        {
            Log("Could not read displays: " + ex.Message);
        }
    }

    private void LoadResolutions()
    {
        _resolution.Items.Clear();
        if (_display.SelectedItem is not DisplayInfo d) return;

        var all = DisplayManager.GetResolutions(d);
        var shown = _allAspects.Checked ? all : all.Where(r => r.AspectLabel is "4:3" or "5:4" or "16:10").ToList();
        if (shown.Count == 0) shown = all;

        foreach (var r in shown) _resolution.Items.Add(r);

        var want = new Resolution(_settings.Width, _settings.Height);
        int idx = shown.IndexOf(want);
        if (idx < 0) idx = shown.IndexOf(new Resolution(1280, 960));
        if (idx < 0) idx = shown.FindIndex(r => r.AspectLabel == "4:3");
        if (idx < 0 && shown.Count > 0) idx = 0;
        _resolution.SelectedIndex = idx;

        if (!all.Any(r => r.AspectLabel == "4:3"))
            Log("No 4:3 resolutions are offered for this monitor. In AMD Software: Adrenalin Edition > Gaming > Display, " +
                "turn ON 'GPU Scaling' (or add a custom resolution), then click Refresh.");
    }

    private uint SelectedScaling =>
        _stretched.Checked ? (uint)ScalingMode.Stretched :
        _centered.Checked ? (uint)ScalingMode.Centered :
        (uint)ScalingMode.BlackBars;

    // ---------- actions ----------

    private void StartSession()
    {
        if (_display.SelectedItem is not DisplayInfo d || _resolution.SelectedItem is not Resolution res)
        {
            Log("Pick a monitor and a resolution first.");
            return;
        }

        SaveUiSettings(d, res);

        if (IsCs2Running())
            Log("Note: CS2 is already running. Close it and press 'Apply & Play' again for the cleanest result.");

        // Only remember the ORIGINAL desktop once, so pressing the button twice can't lose it.
        if (AppState.LoadRestore() is null)
        {
            AppState.SaveRestore(new RestoreInfo
            {
                MonitorPath = d.MonitorPath, GdiName = d.GdiName, FriendlyName = d.FriendlyName,
                Width = d.DesktopWidth, Height = d.DesktopHeight, Scaling = d.Scaling,
            });
        }

        try
        {
            DisplayManager.Apply(d, res, SelectedScaling);
        }
        catch (Exception ex)
        {
            Log("FAILED: " + ex.Message);
            Log("Fix: AMD Software > Gaming > Display > set 'GPU Scaling' ON and 'Scaling Mode' to 'Preserve aspect ratio', then try again.");
            if (AppState.LoadRestore() is { } r && r.Width == d.DesktopWidth && r.Height == d.DesktopHeight) AppState.ClearRestore();
            return;
        }

        if (!Verify(d, res) && SelectedScaling != (uint)ScalingMode.Stretched)
        {
            // Some drivers only honour the scaling mode when it is written to Windows' display database.
            Log("Scaling mode was not kept by the driver - retrying and saving it to Windows' display settings...");
            try
            {
                DisplayManager.Apply(d, res, SelectedScaling, persist: true);
                if (AppState.LoadRestore() is { } ri) { ri.Persisted = true; AppState.SaveRestore(ri); }
                if (!Verify(d, res)) ScalingNotHonouredHelp();
            }
            catch (Exception ex)
            {
                Log("Retry failed: " + ex.Message);
                ScalingNotHonouredHelp();
            }
        }

        if (_launch.Checked && !IsCs2Running())
        {
            try
            {
                Process.Start(new ProcessStartInfo(Cs2SteamUri) { UseShellExecute = true });
                Log("Asked Steam to start Counter-Strike 2...");
            }
            catch (Exception ex)
            {
                Log("Could not start CS2 through Steam: " + ex.Message);
            }
        }
        else if (!_launch.Checked)
        {
            Log("Now start CS2 yourself (Steam, or the FACEIT client's PLAY button).");
        }

        SetPhase(_autoRestore.Checked ? Phase.WaitingForGame : Phase.Idle);
    }

    /// <summary>Re-reads the monitor and reports what really happened. Returns true if everything is as requested.</summary>
    private bool Verify(DisplayInfo before, Resolution res)
    {
        var now = DisplayManager.Refresh(before);
        if (now is null) { Log("Applied, but could not re-read the monitor."); return false; }

        Log($"Applied: desktop {now.DesktopWidth}x{now.DesktopHeight}, signal to monitor {now.OutputWidth}x{now.OutputHeight} @ {now.RefreshHz:0.##} Hz, scaling={ScalingName(now.Scaling)}");

        bool signalIsDesktop = now.OutputWidth == res.Width && now.OutputHeight == res.Height &&
                               (res.Width != now.NativeWidth || res.Height != now.NativeHeight);
        if (signalIsDesktop)
        {
            Log("WARNING: the AMD driver is sending " + $"{res.Width}x{res.Height}" + " straight to the monitor, so the MONITOR decides " +
                "how to scale (usually stretched). Fix one of these:\r\n" +
                "  - AMD Software > Gaming > Display: GPU Scaling = ON, Scaling Mode = Preserve aspect ratio, then Restore and Apply again, or\r\n" +
                "  - In your monitor's OSD menu set picture/aspect mode to 'Aspect', '4:3' or '1:1'.");
            return false;
        }

        if (now.DesktopWidth != res.Width || now.DesktopHeight != res.Height)
        {
            Log("WARNING: the desktop resolution did not change as requested.");
            return false;
        }

        uint wanted = SelectedScaling;
        if (now.Scaling != wanted)
        {
            Log($"Note: Windows reports scaling={ScalingName(now.Scaling)} instead of {ScalingName(wanted)}. " +
                "The GPU is scaling, but the AMD driver may be using its own Scaling Mode setting.");
            return false;
        }

        Log("OK - the GPU is scaling with " + ScalingName(now.Scaling) + ". In CS2 use Display Mode 'Fullscreen Windowed' (or 'Fullscreen') " +
            $"with Aspect Ratio 'Normal 4:3' and Resolution {res.Width}x{res.Height}.");
        return true;
    }

    private void ScalingNotHonouredHelp()
    {
        Log("Your monitor still gets its full resolution, so the GPU IS scaling. Look at the desktop now:\r\n" +
            "  - Black bars on the sides? You are good to go.\r\n" +
            "  - Stretched? Open AMD Software > Gaming > Display and set GPU Scaling = ON and Scaling Mode = 'Preserve aspect ratio'.\r\n" +
            "    The AMD driver then adds the black bars itself.");
    }

    private void RestoreDesktop(string reason)
    {
        var r = AppState.LoadRestore();
        if (r is null)
        {
            Log("Nothing to restore - your desktop was not changed by this app.");
            SetPhase(Phase.Idle);
            return;
        }

        try
        {
            var displays = DisplayManager.GetDisplays();
            var d = displays.FirstOrDefault(x => !string.IsNullOrEmpty(r.MonitorPath) && string.Equals(x.MonitorPath, r.MonitorPath, StringComparison.OrdinalIgnoreCase))
                    ?? displays.FirstOrDefault(x => string.Equals(x.GdiName, r.GdiName, StringComparison.OrdinalIgnoreCase));
            if (d is null)
            {
                Log("The monitor that was changed is not connected right now; will keep the restore info for later.");
                return;
            }

            DisplayManager.Apply(d, new Resolution(r.Width, r.Height), r.Scaling == 0 ? 1u : r.Scaling, persist: r.Persisted);
            AppState.ClearRestore();
            Log($"{reason} Desktop is back to {r.Width}x{r.Height}.");
        }
        catch (Exception ex)
        {
            Log("Restore failed: " + ex.Message + "  (You can also fix it in Windows Settings > System > Display.)");
        }
        finally
        {
            SetPhase(Phase.Idle);
            LoadDisplays();
        }
    }

    private void WatchTick()
    {
        bool running = IsCs2Running();
        switch (_phase)
        {
            case Phase.WaitingForGame when running:
                Log("CS2 detected. Have fun - your desktop will be restored when the game closes.");
                SetPhase(Phase.GameRunning);
                break;
            case Phase.GameRunning when !running:
                RestoreDesktop("CS2 closed.");
                break;
        }
    }

    private void CheckLeftoverRestore()
    {
        var r = AppState.LoadRestore();
        if (r is null) return;

        if (IsCs2Running())
        {
            Log("Your resolution is still changed from the last session and CS2 is running; will restore when it closes.");
            SetPhase(Phase.GameRunning);
            return;
        }

        var answer = MessageBox.Show(this,
            $"Your desktop is still set by CS2 Black Bars from last time.\n\nRestore it to {r.Width}x{r.Height} now?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes) RestoreDesktop("Restored leftover change.");
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (_display.SelectedItem is DisplayInfo d && _resolution.SelectedItem is Resolution res) SaveUiSettings(d, res);
        if (AppState.LoadRestore() is null) return;

        if (IsCs2Running())
        {
            var a = MessageBox.Show(this,
                "CS2 is still running. If you close this window your desktop will NOT be restored automatically " +
                "(you can open the app later and press 'Restore').\n\nClose anyway?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (a != DialogResult.Yes) e.Cancel = true;
            return;
        }
        RestoreDesktop("Closing app.");
    }

    // ---------- helpers ----------

    private void SaveUiSettings(DisplayInfo d, Resolution res)
    {
        _settings.MonitorPath = d.MonitorPath;
        _settings.Width = res.Width;
        _settings.Height = res.Height;
        _settings.Scaling = SelectedScaling;
        _settings.LaunchCs2 = _launch.Checked;
        _settings.AutoRestore = _autoRestore.Checked;
        try { AppState.SaveSettings(_settings); } catch { /* not fatal */ }
    }

    private void SetPhase(Phase p)
    {
        _phase = p;
        _watch.Enabled = p != Phase.Idle;
        bool changed = AppState.LoadRestore() is not null;
        _status.Text = p switch
        {
            Phase.WaitingForGame => "Black bars ON - waiting for CS2 to start...",
            Phase.GameRunning => "Black bars ON - CS2 is running",
            _ when changed => "Black bars ON (no auto-restore) - press 'Restore desktop now' when done",
            _ => "Normal desktop",
        };
        _status.ForeColor = p == Phase.Idle && !changed ? SystemColors.ControlText : Color.ForestGreen;
    }

    private static bool IsCs2Running()
    {
        var procs = Process.GetProcessesByName(Cs2Process);
        bool any = procs.Length > 0;
        foreach (var p in procs) p.Dispose();
        return any;
    }

    private static string ScalingName(uint s) => s switch
    {
        1 => "identity",
        2 => "centered",
        3 => "stretched",
        4 => "aspect-ratio (black bars)",
        5 => "custom",
        128 => "driver default",
        _ => s.ToString(),
    };

    private void Log(string msg)
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
    }
}
