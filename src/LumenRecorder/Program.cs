using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LumenRecorder;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        try
        {
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
            {
                WriteStartupError(e.Exception);
                MessageBox.Show("Lumen Recorder could not finish starting.\n\n" + e.Exception.Message +
                    "\n\nA diagnostic log was saved in LocalAppData\\LumenRecorder\\Logs.",
                    "Lumen Recorder startup error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex) WriteStartupError(ex);
            };

            PixelFont.Load();
            Application.Run(new RecorderForm());
        }
        catch (Exception ex)
        {
            WriteStartupError(ex);
            try
            {
                MessageBox.Show("Lumen Recorder failed to start.\n\n" + ex.Message +
                    "\n\nDetails were saved in %LOCALAPPDATA%\\LumenRecorder\\Logs\\lumen-recorder.log.",
                    "Lumen Recorder startup failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }

    private static void WriteStartupError(Exception ex)
    {
        try
        {
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumenRecorder", "Logs");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "lumen-recorder.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] STARTUP FAILURE{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
    }
}

internal sealed class RecorderForm : Form
{
    private static readonly Color Bg = Color.FromArgb(13, 14, 16);
    private static readonly Color Surface = Color.FromArgb(25, 27, 31);
    private static readonly Color Surface2 = Color.FromArgb(34, 36, 41);
    private static readonly Color Yellow = Color.FromArgb(255, 198, 25);
    private static readonly Color AccentBlue = Color.FromArgb(35, 132, 255);
    private static readonly Color Muted = Color.FromArgb(151, 157, 166);

    private readonly RadioButton desktopMode = new() { Text = "Screen", Checked = true };
    private readonly RadioButton gameMode = new() { Text = "Game" };
    private readonly ComboBox windowTitle = new() { DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
    private readonly ComboBox resolution = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox fps = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox microphone = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox micEnabled = new() { Text = "Microphone", Checked = false };
    private readonly CheckBox systemAudio = new() { Text = "System audio (Stereo Mix / loopback)", Checked = false };
    private readonly ComboBox systemAudioDevice = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox folder = new() { ReadOnly = true };
    private readonly Label status = new() { Text = "READY TO RECORD", ForeColor = Muted, AutoEllipsis = true };
    private readonly GradientLabel timerLabel = new() { Text = "00:00:00" };
    private readonly Button record = new() { Text = "START RECORDING" };
    private readonly Button folderButton = new() { Text = "Browse" };
    private readonly Button settingsButton = new() { Text = "⚙" };
    private readonly Button closeButton = new() { Text = "×" };
    private readonly Button minimizeButton = new() { Text = "—" };
    private readonly Button openFolderButton = new() { Text = "OPEN RECORDINGS" };
    private readonly Panel settingsPanel = new() { BackColor = Surface, AutoScroll = true };
    private readonly System.Windows.Forms.Timer settingsAnimation = new() { Interval = 12 };
    private bool settingsOpen;
    private readonly ComboBox themeChoice = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox quality = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox captureCursor = new() { Text = "Capture mouse cursor", Checked = true };
    private readonly CheckBox lowCpuMode = new() { Text = "Low CPU mode", Checked = true };
    private readonly Label updateStatus = new() { Text = "Updates: not checked", ForeColor = Muted, AutoEllipsis = true };
    private readonly Button updateButton = new() { Text = "CHECK FOR UPDATES" };
    private static readonly HttpClient UpdateHttp = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly Version CurrentVersion = typeof(Program).Assembly.GetName().Version ?? new Version(1, 0, 0);
    private const string ReleasesApi = "https://api.github.com/repos/CyroxGamer1233/Lumen-recorder/releases/latest";
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 500 };
    private Process? recorder;
    private DateTime started;
    private bool audioDevicesLoaded;
    private string outputDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Lumen Recorder");

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    private const int WmNclButtonDown = 0xA1, HtCaption = 0x2;

    public RecorderForm()
    {
        Text = "Lumen Recorder";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1080, 720);
        MinimumSize = new Size(1080, 720);
        MaximumSize = new Size(1080, 720);
        KeyPreview = true;
        KeyDown += async (_, e) => { if (e.Control && e.Shift && e.KeyCode == Keys.R) { e.Handled = true; await ToggleRecordingAsync(); } };
        BackColor = Bg;
        ForeColor = Color.White;
        Font = new Font(PixelFont.Family, 9.5f);
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        Paint += (_, e) => { using var border = new Pen(AccentBlue, 2); e.Graphics.DrawRectangle(border, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3); };

        resolution.Items.AddRange(["480p", "720p", "1080p"]);
        resolution.SelectedIndex = 1;
        fps.Items.AddRange(["15 FPS", "30 FPS", "60 FPS"]);
        fps.SelectedIndex = 1;
        folder.Text = outputDirectory;

        BuildUi();
        Load += (_, _) => { RefreshWindowList(); _ = CheckForUpdatesAsync(false); };
        settingsAnimation.Tick += (_, _) => AnimateSettingsPanel();
        clock.Tick += (_, _) => timerLabel.Text = (DateTime.Now - started).ToString(@"hh\:mm\:ss");
        FormClosing += (_, _) => StopRecording();
        gameMode.CheckedChanged += (_, _) => windowTitle.Enabled = gameMode.Checked;
    }

    private void BuildUi()
    {
        var titleBar = new Panel { BackColor = Bg, Bounds = new Rectangle(0, 0, 1080, 58) };
        titleBar.MouseDown += DragWindow;
        Controls.Add(titleBar);

        var logo = new LogoMark { Location = new Point(22, 13), Size = new Size(32, 32) };
        titleBar.Controls.Add(logo);
        var appName = new GradientLabel { Text = "LUMEN", Font = new Font(PixelFont.Family, 12, FontStyle.Bold), AutoSize = true, Location = new Point(63, 12), Size = new Size(110, 22) };
        var appSub = new Label { Text = "RECORDER", Font = new Font(PixelFont.Family, 7, FontStyle.Bold), ForeColor = Yellow, AutoSize = true, Location = new Point(64, 31) };
        titleBar.Controls.AddRange([appName, appSub]);
        appName.MouseDown += DragWindow;
        appSub.MouseDown += DragWindow;

        StyleTopButton(settingsButton, 28, "⚙", Yellow);
        settingsButton.SetBounds(28, 660, 42, 42);
        settingsButton.Click += (_, _) => ToggleSettings();
        StyleTopButton(minimizeButton, 1000, "—", Color.White);
        minimizeButton.Click += (_, _) => WindowState = FormWindowState.Minimized;
        StyleTopButton(closeButton, 1040, "×", Color.White);
        closeButton.Click += (_, _) => Close();

        AddLabel("YOUR CAPTURE STUDIO", 28, 88, 8.5f);
        Controls.Add(new GradientLabel { Text = "Record the moment.", Font = new Font(PixelFont.Family, 24, FontStyle.Bold), AutoSize = true, Location = new Point(26, 112), Size = new Size(480, 46) });
        Controls.Add(new Label { Text = "Simple, lightweight screen & game recording.", ForeColor = Muted, AutoSize = true, Location = new Point(29, 153) });

        AddLabel("RECORDING MODE", 30, 213);
        StyleRadio(desktopMode, 30, 238);
        StyleRadio(gameMode, 145, 238);
        windowTitle.SetBounds(28, 277, 300, 36);
        windowTitle.BackColor = Surface2;
        windowTitle.ForeColor = Color.White;
        windowTitle.FlatStyle = FlatStyle.Flat;
        windowTitle.Text = "";
        windowTitle.Enabled = false;
        Controls.Add(windowTitle);
        var refreshWindows = new Button { Text = "↻", Bounds = new Rectangle(338, 277, 48, 36), BackColor = Surface2, ForeColor = AccentBlue, FlatStyle = FlatStyle.Flat };
        refreshWindows.FlatAppearance.BorderColor = AccentBlue;
        refreshWindows.Click += (_, _) => RefreshWindowList();
        Controls.Add(refreshWindows);

        AddLabel("SAVE LOCATION", 30, 337);
        folder.SetBounds(28, 362, 300, 36);
        StyleText(folder);
        folderButton.SetBounds(338, 362, 90, 36);
        StyleSecondary(folderButton);
        folderButton.Click += (_, _) => ChooseFolder();
        Controls.AddRange([folder, folderButton]);

        var recordCard = new Panel { Bounds = new Rectangle(28, 425, 650, 112), BackColor = Surface };
        recordCard.Paint += (_, e) => DrawBluePanel(e.Graphics, recordCard.ClientRectangle);
        timerLabel.Font = new Font(PixelFont.Family, 22, FontStyle.Bold);
        timerLabel.SetBounds(22, 31, 190, 48);
        recordCard.Controls.Add(timerLabel);
        record.SetBounds(235, 24, 260, 64);
        record.BackColor = AccentBlue;
        record.ForeColor = Color.FromArgb(20, 20, 20);
        record.FlatStyle = FlatStyle.Flat;
        record.FlatAppearance.BorderSize = 0;
        record.Font = new Font(PixelFont.Family, 10, FontStyle.Bold);
        record.Cursor = Cursors.Hand;
        record.FlatAppearance.BorderColor = AccentBlue;
        record.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 155, 255);
        record.MouseEnter += (_, _) => { if (record.Text == "START RECORDING") record.BackColor = Color.FromArgb(70, 155, 255); };
        record.MouseLeave += (_, _) => { if (record.Text == "START RECORDING") record.BackColor = AccentBlue; };
        record.Click += async (_, _) => await ToggleRecordingAsync();
        recordCard.Controls.Add(record);
        Controls.Add(recordCard);

        openFolderButton.SetBounds(720, 425, 300, 52);
        openFolderButton.BackColor = Surface2;
        openFolderButton.ForeColor = AccentBlue;
        openFolderButton.FlatStyle = FlatStyle.Flat;
        openFolderButton.FlatAppearance.BorderColor = AccentBlue;
        openFolderButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 58, 82);
        openFolderButton.Font = new Font(PixelFont.Family, 9, FontStyle.Bold);
        openFolderButton.Cursor = Cursors.Hand;
        openFolderButton.Click += (_, _) => OpenRecordingsFolder();
        Controls.Add(openFolderButton);

        var shortcut = new Label { Text = "QUICK CONTROL   •   Ctrl + Shift + R  to start / stop", ForeColor = Muted, AutoSize = true, Font = new Font(PixelFont.Family, 8), Location = new Point(725, 492) };
        Controls.Add(shortcut);

        var featureCard = new Panel { Bounds = new Rectangle(720, 500, 300, 125), BackColor = Surface };
        featureCard.Paint += (_, e) => DrawBluePanel(e.Graphics, featureCard.ClientRectangle);
        featureCard.Controls.Add(new Label { Text = "LUMEN QUICK STATS", ForeColor = AccentBlue, Font = new Font(PixelFont.Family, 9, FontStyle.Bold), AutoSize = true, Location = new Point(16, 14) });
        featureCard.Controls.Add(new Label { Text = "•  MP4 recording output\\n•  Game window auto-detection\\n•  Lightweight capture profile", ForeColor = Muted, Font = new Font(PixelFont.Family, 8), AutoSize = true, Location = new Point(16, 43) });
        Controls.Add(featureCard);

        status.SetBounds(30, 555, 640, 24);
        Controls.Add(status);

        settingsPanel.SetBounds(12, 720, 1056, 650);
        settingsPanel.Visible = true;
        settingsPanel.AutoScroll = true;
        settingsPanel.AutoScrollMinSize = new Size(1020, 920);
        settingsPanel.Paint += (_, e) => DrawBluePanel(e.Graphics, settingsPanel.ClientRectangle);
        BuildSettingsPanel();
        Controls.Add(settingsPanel);
        settingsPanel.BringToFront();
    }

    private void BuildSettingsPanel()
    {
        AddPanelLabel("SETTINGS", 22, 22, 9);
        var close = new Button { Text = "×", Bounds = new Rectangle(670, 12, 38, 34), FlatStyle = FlatStyle.Flat, ForeColor = Muted, BackColor = Surface, Font = new Font(PixelFont.Family, 15) };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => ToggleSettings();
        settingsPanel.Controls.Add(close);
        AddPanelLabel("VIDEO", 22, 72, 8);
        AddPanelLabel("Resolution", 22, 101, 9, Muted);
        resolution.SetBounds(22, 124, 236, 36);
        StyleCombo(resolution);
        settingsPanel.Controls.Add(resolution);
        AddPanelLabel("Frame rate", 22, 178, 9, Muted);
        fps.SetBounds(22, 201, 236, 36);
        StyleCombo(fps);
        settingsPanel.Controls.Add(fps);
        AddPanelLabel("AUDIO", 22, 260, 8);
        StyleCheck(micEnabled, 22, 290, 230);
        AddPanelLabel("Microphone device", 22, 326, 9, Muted);
        microphone.SetBounds(22, 349, 236, 36);
        StyleCombo(microphone);
        settingsPanel.Controls.Add(microphone);
        StyleCheck(systemAudio, 22, 397, 230);
        AddPanelLabel("System audio device (optional)", 22, 430, 9, Muted);
        systemAudioDevice.SetBounds(22, 453, 236, 36);
        StyleCombo(systemAudioDevice);
        settingsPanel.Controls.Add(systemAudioDevice);
        AddPanelLabel("Tip: 720p / 30 FPS is a good starting point for low-end PCs.", 22, 500, 8, Muted);
        AddPanelLabel("APP UPDATES", 22, 530, 8);
        updateStatus.SetBounds(22, 553, 236, 34);
        updateStatus.Font = new Font(PixelFont.Family, 8);
        settingsPanel.Controls.Add(updateStatus);
        updateButton.SetBounds(22, 590, 300, 36);
        updateButton.BackColor = Yellow;
        updateButton.ForeColor = Color.FromArgb(20, 20, 20);
        updateButton.FlatStyle = FlatStyle.Flat;
        updateButton.FlatAppearance.BorderSize = 0;
        updateButton.Font = new Font(PixelFont.Family, 8, FontStyle.Bold);
        updateButton.Click += async (_, _) => await CheckForUpdatesAsync(true);
        settingsPanel.Controls.Add(updateButton);

        AddPanelLabel("APPEARANCE", 22, 650, 8);
        AddPanelLabel("Theme", 22, 680, 9, Muted);
        themeChoice.SetBounds(22, 704, 300, 36);
        themeChoice.Items.AddRange(["Lumen Dark", "Midnight", "Light"]);
        themeChoice.SelectedIndex = 0;
        StyleCombo(themeChoice);
        themeChoice.SelectedIndexChanged += (_, _) => ApplyTheme();
        settingsPanel.Controls.Add(themeChoice);
        AddPanelLabel("RECORDING OPTIONS", 22, 754, 8);
        quality.SetBounds(22, 780, 300, 36);
        quality.Items.AddRange(["Small file", "Balanced", "High quality"]);
        quality.SelectedIndex = 1;
        StyleCombo(quality);
        settingsPanel.Controls.Add(quality);
        captureCursor.SetBounds(22, 826, 300, 28);
        captureCursor.ForeColor = Color.White;
        captureCursor.BackColor = Surface;
        settingsPanel.Controls.Add(captureCursor);
        lowCpuMode.SetBounds(22, 860, 300, 28);
        lowCpuMode.ForeColor = Color.White;
        lowCpuMode.BackColor = Surface;
        settingsPanel.Controls.Add(lowCpuMode);
    }

    private void AddPanelLabel(string text, int x, int y, float size, Color? color = null) =>
        settingsPanel.Controls.Add(new Label { Text = text, ForeColor = color ?? Yellow, Font = new Font(PixelFont.Family, size, FontStyle.Bold), AutoSize = true, Location = new Point(x, y) });

    private void AddLabel(string text, int x, int y, float size = 8.5f) =>
        Controls.Add(new Label { Text = text, ForeColor = Yellow, Font = new Font(PixelFont.Family, size, FontStyle.Bold), AutoSize = true, Location = new Point(x, y) });

    private void StyleTopButton(Button b, int x, string text, Color color)
    {
        b.Text = text;
        b.SetBounds(x, 12, 30, 30);
        b.ForeColor = color;
        b.BackColor = Surface;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.Font = new Font(PixelFont.Family, 12, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
        b.FlatAppearance.BorderColor = AccentBlue;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 58, 82);
        b.MouseEnter += (_, _) => b.BackColor = Color.FromArgb(42, 58, 82);
        b.MouseLeave += (_, _) => b.BackColor = Surface;
        Controls.Add(b);
    }

    private void StyleRadio(RadioButton c, int x, int y)
    {
        c.SetBounds(x, y, 110, 28);
        c.ForeColor = Color.White;
        c.BackColor = Bg;
        c.Cursor = Cursors.Hand;
        Controls.Add(c);
    }

    private void StyleCheck(CheckBox c, int x, int y, int width)
    {
        c.SetBounds(x, y, width, 27);
        c.ForeColor = Color.White;
        c.BackColor = Surface;
        c.Cursor = Cursors.Hand;
        settingsPanel.Controls.Add(c);
    }

    private void StyleText(TextBox c)
    {
        c.BackColor = Surface2;
        c.ForeColor = Color.White;
        c.BorderStyle = BorderStyle.FixedSingle;
    }

    private void StyleCombo(ComboBox c)
    {
        c.BackColor = Surface2;
        c.ForeColor = Color.White;
        c.FlatStyle = FlatStyle.Flat;
    }

    private void StyleSecondary(Button b)
    {
        b.BackColor = Surface2;
        b.ForeColor = Color.White;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.Cursor = Cursors.Hand;
        Controls.Add(b);
    }

    private void ToggleSettings()
    {
        settingsOpen = !settingsOpen;
        settingsAnimation.Start();
        if (settingsOpen && !audioDevicesLoaded) _ = LoadAudioDevicesAsync();
    }

    private void ApplyTheme()
    {
        string theme = themeChoice.SelectedItem?.ToString() ?? "Lumen Dark";
        Color background = theme == "Light" ? Color.FromArgb(238, 240, 243) : theme == "Midnight" ? Color.FromArgb(7, 12, 22) : Bg;
        BackColor = background;
        ForeColor = theme == "Light" ? Color.FromArgb(24, 27, 32) : Color.White;
        settingsPanel.BackColor = theme == "Light" ? Color.White : Surface;
        foreach (Control control in Controls)
        {
            if (control is Panel panel) panel.BackColor = background;
            else if (control is Label label && label.ForeColor == Muted) label.ForeColor = theme == "Light" ? Color.DimGray : Muted;
        }
        Invalidate(true);
    }

    private void RefreshWindowList()
    {
        string current = windowTitle.Text;
        windowTitle.Items.Clear();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                string title = process.MainWindowTitle?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(title) && !windowTitle.Items.Contains(title)) windowTitle.Items.Add(title);
            }
            catch { }
            finally { process.Dispose(); }
        }
        if (!string.IsNullOrWhiteSpace(current) && current != "Select or type a game window") windowTitle.Text = current;
        status.Text = $"Detected {windowTitle.Items.Count} windows • ready";
    }

    private void AnimateSettingsPanel()
    {
        int target = settingsOpen ? 58 : ClientSize.Height + 8;
        int delta = target - settingsPanel.Top;
        if (Math.Abs(delta) <= 5) { settingsPanel.Top = target; settingsAnimation.Stop(); return; }
        settingsPanel.Top += Math.Sign(delta) * Math.Max(5, Math.Abs(delta) / 5);
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WmNclButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
    }

    private static void DrawRoundedPanel(Graphics g, Rectangle bounds, int radius, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, bounds);
    }

    private static void DrawBluePanel(Graphics g, Rectangle bounds)
    {
        using var fill = new SolidBrush(Surface);
        using var pen = new Pen(AccentBlue, 2);
        g.FillRectangle(fill, bounds);
        g.DrawRectangle(pen, 1, 1, Math.Max(1, bounds.Width - 3), Math.Max(1, bounds.Height - 3));
    }

    private string FfmpegPath
    {
        get
        {
            string local = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
            return File.Exists(local) ? local : "ffmpeg.exe";
        }
    }

    private async Task LoadAudioDevicesAsync()
    {
        audioDevicesLoaded = true;
        status.Text = "Checking audio devices...";
        microphone.Items.Clear();
        microphone.Items.Add("Select microphone device");
        microphone.SelectedIndex = 0;
        systemAudioDevice.Items.Clear();
        systemAudioDevice.Items.Add("Select loopback device");
        systemAudioDevice.SelectedIndex = 0;

        if (!File.Exists(FfmpegPath))
        {
            status.Text = "FFmpeg is missing. Reinstall Lumen Recorder.";
            return;
        }

        try
        {
            var psi = new ProcessStartInfo(FfmpegPath)
            {
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            foreach (string arg in new[] { "-hide_banner", "-list_devices", "true", "-f", "dshow", "-i", "dummy" })
                psi.ArgumentList.Add(arg);

            using var process = Process.Start(psi);
            if (process == null) return;
            Task<string> stderrTask = process.StandardError.ReadToEndAsync();
            Task exitTask = process.WaitForExitAsync();
            if (await Task.WhenAny(exitTask, Task.Delay(7000)) != exitTask)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                status.Text = "Audio scan timed out; video-only recording is ready.";
                WriteDiagnostic("Audio device scan timed out.");
                return;
            }
            await exitTask;
            string stderr = await stderrTask;

            foreach (Match match in Regex.Matches(stderr, "\"([^\"]+)\"\\s+\\(audio\\)", RegexOptions.IgnoreCase))
            {
                string name = match.Groups[1].Value.Trim();
                if (!microphone.Items.Contains(name)) microphone.Items.Add(name);
                if (Regex.IsMatch(name, "stereo mix|loopback|what u hear|wave out", RegexOptions.IgnoreCase)
                    && !systemAudioDevice.Items.Contains(name))
                    systemAudioDevice.Items.Add(name);
            }

            if (microphone.Items.Count > 1) microphone.SelectedIndex = 1;
            if (systemAudioDevice.Items.Count > 1) systemAudioDevice.SelectedIndex = 1;
            status.Text = microphone.Items.Count > 1 ? "READY TO RECORD" : "READY • video-only mode available";
        }
        catch (Exception ex)
        {
            status.Text = "Audio scan unavailable; screen recording is still available.";
            WriteDiagnostic("Audio device scan failed: " + ex);
        }
    }

    private async Task CheckForUpdatesAsync(bool showCurrent)
    {
        updateButton.Enabled = false;
        updateStatus.Text = "Checking GitHub Releases...";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ReleasesApi);
            request.Headers.UserAgent.ParseAdd("LumenRecorder-Updater/1.0");
            using var response = await UpdateHttp.SendAsync(request);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                updateStatus.Text = "No public release published yet.";
                if (showCurrent) MessageBox.Show(this, "No update release is available yet.", "Lumen Recorder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;
            string tag = root.TryGetProperty("tag_name", out var tagValue) ? tagValue.GetString() ?? "" : "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest))
                throw new InvalidDataException("The latest release has an invalid version tag.");
            if (latest <= CurrentVersion)
            {
                updateStatus.Text = $"You're up to date (v{CurrentVersion.ToString(3)}).";
                if (showCurrent) MessageBox.Show(this, "You're using the latest version.", "Lumen Recorder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string? installerUrl = null;
            if (root.TryGetProperty("assets", out var assets))
                foreach (var asset in assets.EnumerateArray())
                    if ((asset.GetProperty("name").GetString() ?? "").Equals("Lumen-Recorder-Setup.exe", StringComparison.OrdinalIgnoreCase))
                    { installerUrl = asset.GetProperty("browser_download_url").GetString(); break; }
            if (string.IsNullOrWhiteSpace(installerUrl))
                throw new InvalidDataException("The release is missing Lumen-Recorder-Setup.exe.");
            updateStatus.Text = $"Update available: v{latest}";
            if (MessageBox.Show(this, $"Lumen Recorder v{latest} is available. Install it now?", "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            updateStatus.Text = "Downloading update...";
            string tempInstaller = Path.Combine(Path.GetTempPath(), "Lumen-Recorder-Update.exe");
            using (var download = await UpdateHttp.GetAsync(installerUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                download.EnsureSuccessStatusCode();
                await using var source = await download.Content.ReadAsStreamAsync();
                await using var destination = File.Create(tempInstaller);
                await source.CopyToAsync(destination);
            }
            Process.Start(new ProcessStartInfo(tempInstaller, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
            Application.Exit();
        }
        catch (Exception ex)
        {
            updateStatus.Text = "Update check failed. Try again later.";
            if (showCurrent) MessageBox.Show(this, ex.Message, "Update check failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { updateButton.Enabled = true; }
    }

    private void OpenRecordingsFolder()
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", outputDirectory) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not open the recordings folder.\\n\\n" + ex.Message, "Lumen Recorder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ChooseFolder()
    {
        using var d = new FolderBrowserDialog { SelectedPath = outputDirectory, Description = "Choose where recordings are saved" };
        if (d.ShowDialog(this) == DialogResult.OK)
        {
            outputDirectory = d.SelectedPath;
            folder.Text = outputDirectory;
        }
    }

    private async Task ToggleRecordingAsync()
    {
        if (recorder is { HasExited: false })
        {
            StopRecording();
            return;
        }

        if (!File.Exists(FfmpegPath))
        {
            MessageBox.Show(this, "FFmpeg is missing. Reinstall Lumen Recorder using the latest Setup.exe.", "Recorder component missing", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (gameMode.Checked && string.IsNullOrWhiteSpace(windowTitle.Text))
        {
            MessageBox.Show(this, "Enter part of the game's window title, or switch to Screen mode.", "Game window required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (micEnabled.Checked && microphone.SelectedIndex <= 0)
        {
            MessageBox.Show(this, "Select a microphone in Settings, or turn Microphone off.", "Microphone not selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (systemAudio.Checked && systemAudioDevice.SelectedIndex <= 0)
        {
            MessageBox.Show(this, "Your PC has no detected Stereo Mix/loopback input. Turn System audio off to record video, or select an available loopback device.", "System audio unavailable", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Directory.CreateDirectory(outputDirectory);
        string output = Path.Combine(outputDirectory, $"Lumen_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");
        var psi = new ProcessStartInfo(FfmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            WorkingDirectory = AppContext.BaseDirectory
        };
        Add(psi, "-hide_banner", "-y", "-loglevel", "warning");
        string rate = fps.SelectedIndex switch { 0 => "15", 2 => "60", _ => "30" };
        string size = resolution.SelectedIndex switch { 0 => "854:480", 2 => "1920:1080", _ => "1280:720" };
        Add(psi, "-f", "gdigrab", "-framerate", rate, "-draw_mouse", captureCursor.Checked ? "1" : "0");
        Add(psi, "-i", gameMode.Checked ? "title=" + windowTitle.Text.Trim() : "desktop");

        int nextInput = 1;
        int? systemAudioInput = null;
        int? microphoneInput = null;
        if (systemAudio.Checked)
        {
            systemAudioInput = nextInput++;
            Add(psi, "-f", "dshow", "-i", "audio=" + systemAudioDevice.SelectedItem!.ToString());
        }
        if (micEnabled.Checked)
        {
            microphoneInput = nextInput++;
            Add(psi, "-f", "dshow", "-i", "audio=" + microphone.SelectedItem!.ToString());
        }

        if (systemAudioInput.HasValue && microphoneInput.HasValue)
            Add(psi, "-filter_complex", $"[{systemAudioInput}:a][{microphoneInput}:a]amix=inputs=2:duration=longest:dropout_transition=2[aout]", "-map", "0:v:0", "-map", "[aout]");
        else if (systemAudioInput.HasValue || microphoneInput.HasValue)
            Add(psi, "-map", "0:v:0", "-map", $"{(systemAudioInput ?? microphoneInput)}:a:0");
        else
            Add(psi, "-map", "0:v:0", "-an");

        Add(psi, "-vf", $"scale={size}:force_original_aspect_ratio=decrease,pad={size}:(ow-iw)/2:(oh-ih)/2",
            "-c:v", "libx264", "-preset", lowCpuMode.Checked ? "ultrafast" : "veryfast", "-crf", quality.SelectedIndex switch { 0 => "32", 2 => "22", _ => "28" }, "-pix_fmt", "yuv420p", "-r", rate, "-movflags", "+faststart");
        if (systemAudioInput.HasValue || microphoneInput.HasValue) Add(psi, "-c:a", "aac", "-b:a", "128k");
        Add(psi, output);

        try
        {
            var process = new Process { StartInfo = psi };
            recorder = process;
            if (!process.Start()) throw new InvalidOperationException("FFmpeg could not start.");
            Task<string> errorOutput = process.StandardError.ReadToEndAsync();

            started = DateTime.Now;
            timerLabel.Text = "00:00:00";
            clock.Start();
            record.Text = "STOP RECORDING";
            record.BackColor = Color.FromArgb(230, 75, 75);
            status.Text = "RECORDING • " + Path.GetFileName(output);
            WriteDiagnostic("Recording started: " + output);
            _ = ObserveRecordingAsync(process, errorOutput, output);
        }
        catch (Exception ex)
        {
            WriteDiagnostic("Could not start FFmpeg: " + ex);
            MessageBox.Show(this, ex.Message, "Could not start recording", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        await Task.CompletedTask;
    }

    private async Task ObserveRecordingAsync(Process process, Task<string> errorOutput, string output)
    {
        try
        {
            await process.WaitForExitAsync();
            string ffmpegLog = await errorOutput;
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new Action(() =>
            {
                if (IsDisposed) return;
                clock.Stop();
                record.Text = "START RECORDING";
                record.BackColor = AccentBlue;
                bool goodFile = File.Exists(output) && new FileInfo(output).Length > 4096;
                if (process.ExitCode == 0 && goodFile)
                {
                    status.Text = "SAVED • " + Path.GetFileName(output);
                    WriteDiagnostic("Recording saved: " + output);
                }
                else
                {
                    status.Text = "Recording failed - see log";
                    WriteDiagnostic("FFmpeg exit code " + process.ExitCode + Environment.NewLine + ffmpegLog);
                    string detail = string.Join(Environment.NewLine,
                        ffmpegLog.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries).TakeLast(8));
                    MessageBox.Show(this,
                        "FFmpeg could not record this source.\n\n" +
                        (string.IsNullOrWhiteSpace(detail) ? "No FFmpeg error details were returned." : detail) +
                        "\n\nTry Screen mode with both audio options disabled first.",
                        "Recording failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }));
        }
        catch (Exception ex) { WriteDiagnostic("Recorder monitor failed: " + ex); }
    }

    private static void WriteDiagnostic(string message)
    {
        try
        {
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumenRecorder", "Logs");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "lumen-recorder.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
    }

    private static void Add(ProcessStartInfo psi, params string[] args)
    {
        foreach (string a in args) psi.ArgumentList.Add(a);
    }

    private void StopRecording()
    {
        try
        {
            if (recorder is { HasExited: false })
            {
                recorder.StandardInput.WriteLine("q");
                recorder.StandardInput.Flush();
                if (!recorder.WaitForExit(5000)) recorder.Kill(entireProcessTree: true);
            }
        }
        catch { }
        clock.Stop();
        record.Text = "START RECORDING";
        record.BackColor = AccentBlue;
        status.Text = "READY TO RECORD";
    }
}

internal sealed class LogoMark : Control
{
    public LogoMark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Color.FromArgb(255, 198, 25));
        using var path = new GraphicsPath();
        path.AddPolygon(new Point[] { new(4, 3), new(23, 3), new(16, 13), new(27, 13), new(8, 30), new(12, 18), new(4, 18) });
        e.Graphics.FillPath(brush, path);
    }
}


internal static class PixelFont
{
    private static readonly PrivateFontCollection Collection = new();
    public static FontFamily Family { get; private set; } = SystemFonts.DefaultFont.FontFamily;

    public static void Load()
    {
        string fontPath = Path.Combine(AppContext.BaseDirectory, "PixelifySans.ttf");
        if (!File.Exists(fontPath)) return;
        try
        {
            Collection.AddFontFile(fontPath);
            if (Collection.Families.Length > 0) Family = Collection.Families[0];
        }
        catch { }
    }
}

internal sealed class GradientLabel : Label
{
    public Color GradientStart { get; set; } = Color.FromArgb(255, 214, 70);
    public Color GradientEnd { get; set; } = Color.FromArgb(255, 92, 168);
    public Color GlowColor { get; set; } = Color.FromArgb(105, 255, 100, 190);

    public GradientLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var format = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        using var glow = new SolidBrush(GlowColor);
        using var shadow = new SolidBrush(Color.FromArgb(150, GlowColor));
        using var gradient = new LinearGradientBrush(ClientRectangle, GradientStart, GradientEnd, LinearGradientMode.Horizontal);
        var rect = new RectangleF(2, 1, Math.Max(1, Width - 4), Math.Max(1, Height - 2));
        e.Graphics.DrawString(Text, Font, glow, new RectangleF(rect.X + 2, rect.Y + 3, rect.Width, rect.Height), format);
        e.Graphics.DrawString(Text, Font, shadow, new RectangleF(rect.X + 1, rect.Y + 1, rect.Width, rect.Height), format);
        e.Graphics.DrawString(Text, Font, gradient, rect, format);
    }
}
