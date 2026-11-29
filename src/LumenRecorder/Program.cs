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
        PixelFont.Load();
        ApplicationConfiguration.Initialize();
        Application.Run(new RecorderForm());
    }
}

internal sealed class RecorderForm : Form
{
    private static readonly Color Bg = Color.FromArgb(13, 14, 16);
    private static readonly Color Surface = Color.FromArgb(25, 27, 31);
    private static readonly Color Surface2 = Color.FromArgb(34, 36, 41);
    private static readonly Color Yellow = Color.FromArgb(255, 198, 25);
    private static readonly Color Muted = Color.FromArgb(151, 157, 166);

    private readonly RadioButton desktopMode = new() { Text = "Screen", Checked = true };
    private readonly RadioButton gameMode = new() { Text = "Game" };
    private readonly TextBox windowTitle = new() { PlaceholderText = "Game window title" };
    private readonly ComboBox resolution = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox fps = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox microphone = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox micEnabled = new() { Text = "Microphone", Checked = false };
    private readonly CheckBox systemAudio = new() { Text = "System audio", Checked = true };
    private readonly TextBox folder = new() { ReadOnly = true };
    private readonly Label status = new() { Text = "READY TO RECORD", ForeColor = Muted, AutoEllipsis = true };
    private readonly GradientLabel timerLabel = new() { Text = "00:00:00" };
    private readonly Button record = new() { Text = "START RECORDING" };
    private readonly Button folderButton = new() { Text = "Browse" };
    private readonly Button settingsButton = new() { Text = "⚙" };
    private readonly Button closeButton = new() { Text = "×" };
    private readonly Button minimizeButton = new() { Text = "—" };
    private readonly Panel settingsPanel = new() { BackColor = Surface, AutoScroll = true };
    private readonly Label updateStatus = new() { Text = "Updates: not checked", ForeColor = Muted, AutoEllipsis = true };
    private readonly Button updateButton = new() { Text = "CHECK FOR UPDATES" };
    private static readonly HttpClient UpdateHttp = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly Version CurrentVersion = typeof(Program).Assembly.GetName().Version ?? new Version(1, 0, 0);
    private const string ReleasesApi = "https://api.github.com/repos/CyroxGamer1233/Lumen-recorder/releases/latest";
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 500 };
    private readonly System.Windows.Forms.Timer animation = new() { Interval = 12 };
    private Process? recorder;
    private DateTime started;
    private bool settingsOpen;
    private string outputDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Lumen Recorder");

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    private const int WmNclButtonDown = 0xA1, HtCaption = 0x2;

    public RecorderForm()
    {
        Text = "Lumen Recorder";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 560);
        MinimumSize = new Size(760, 560);
        MaximumSize = new Size(760, 560);
        BackColor = Bg;
        ForeColor = Color.White;
        Font = new Font(PixelFont.Family, 9.5f);
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;

        resolution.Items.AddRange(["480p", "720p", "1080p"]);
        resolution.SelectedIndex = 1;
        fps.Items.AddRange(["15 FPS", "30 FPS", "60 FPS"]);
        fps.SelectedIndex = 1;
        folder.Text = outputDirectory;

        BuildUi();
        Resize += (_, _) => ApplyRoundedCorners();
        Shown += (_, _) => ApplyRoundedCorners();
        Load += async (_, _) => { await LoadMicrophonesAsync(); _ = CheckForUpdatesAsync(false); };
        clock.Tick += (_, _) => timerLabel.Text = (DateTime.Now - started).ToString(@"hh\:mm\:ss");
        animation.Tick += (_, _) => AnimateSettings();
        FormClosing += (_, _) => StopRecording();
        gameMode.CheckedChanged += (_, _) => windowTitle.Enabled = gameMode.Checked;
    }

    private void BuildUi()
    {
        var titleBar = new Panel { BackColor = Bg, Bounds = new Rectangle(0, 0, 760, 58) };
        titleBar.MouseDown += DragWindow;
        Controls.Add(titleBar);

        var logo = new LogoMark { Location = new Point(22, 13), Size = new Size(32, 32) };
        titleBar.Controls.Add(logo);
        var appName = new GradientLabel { Text = "LUMEN", Font = new Font(PixelFont.Family, 12, FontStyle.Bold), AutoSize = true, Location = new Point(63, 12), Size = new Size(110, 22) };
        var appSub = new Label { Text = "RECORDER", Font = new Font(PixelFont.Family, 7, FontStyle.Bold), ForeColor = Yellow, AutoSize = true, Location = new Point(64, 31) };
        titleBar.Controls.AddRange([appName, appSub]);
        appName.MouseDown += DragWindow;
        appSub.MouseDown += DragWindow;

        StyleTopButton(settingsButton, 638, "⚙", Yellow);
        settingsButton.Click += (_, _) => ToggleSettings();
        StyleTopButton(minimizeButton, 682, "—", Color.White);
        minimizeButton.Click += (_, _) => WindowState = FormWindowState.Minimized;
        StyleTopButton(closeButton, 720, "×", Color.White);
        closeButton.Click += (_, _) => Close();

        AddLabel("YOUR CAPTURE STUDIO", 28, 88, 8.5f);
        Controls.Add(new GradientLabel { Text = "Record the moment.", Font = new Font(PixelFont.Family, 24, FontStyle.Bold), AutoSize = true, Location = new Point(26, 112), Size = new Size(480, 46) });
        Controls.Add(new Label { Text = "Simple, lightweight screen & game recording.", ForeColor = Muted, AutoSize = true, Location = new Point(29, 153) });

        AddLabel("RECORDING MODE", 30, 213);
        StyleRadio(desktopMode, 30, 238);
        StyleRadio(gameMode, 145, 238);
        windowTitle.SetBounds(28, 277, 400, 36);
        StyleText(windowTitle);
        windowTitle.Enabled = false;
        Controls.Add(windowTitle);

        AddLabel("SAVE LOCATION", 30, 337);
        folder.SetBounds(28, 362, 300, 36);
        StyleText(folder);
        folderButton.SetBounds(338, 362, 90, 36);
        StyleSecondary(folderButton);
        folderButton.Click += (_, _) => ChooseFolder();
        Controls.AddRange([folder, folderButton]);

        var recordCard = new Panel { Bounds = new Rectangle(28, 425, 400, 100), BackColor = Surface };
        recordCard.Paint += (_, e) => DrawRoundedPanel(e.Graphics, recordCard.ClientRectangle, 16, Surface);
        timerLabel.Font = new Font(PixelFont.Family, 22, FontStyle.Bold);
        timerLabel.SetBounds(18, 17, 165, 42);
        recordCard.Controls.Add(timerLabel);
        record.SetBounds(185, 18, 195, 62);
        record.BackColor = Yellow;
        record.ForeColor = Color.FromArgb(20, 20, 20);
        record.FlatStyle = FlatStyle.Flat;
        record.FlatAppearance.BorderSize = 0;
        record.Font = new Font(PixelFont.Family, 10, FontStyle.Bold);
        record.Cursor = Cursors.Hand;
        record.Click += async (_, _) => await ToggleRecordingAsync();
        recordCard.Controls.Add(record);
        Controls.Add(recordCard);

        status.SetBounds(30, 530, 400, 20);
        Controls.Add(status);

        settingsPanel.SetBounds(760, 58, 280, 502);
        settingsPanel.Visible = false;
        settingsPanel.Paint += (_, e) => DrawRoundedPanel(e.Graphics, settingsPanel.ClientRectangle, 18, Surface);
        Controls.Add(settingsPanel);
        BuildSettingsPanel();
    }

    private void BuildSettingsPanel()
    {
        AddPanelLabel("SETTINGS", 22, 22, 9);
        var close = new Button { Text = "×", Bounds = new Rectangle(232, 12, 30, 30), FlatStyle = FlatStyle.Flat, ForeColor = Muted, BackColor = Surface, Font = new Font(PixelFont.Family, 15) };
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
        StyleCheck(systemAudio, 22, 326, 230);
        AddPanelLabel("Microphone device", 22, 372, 9, Muted);
        microphone.SetBounds(22, 395, 236, 36);
        StyleCombo(microphone);
        settingsPanel.Controls.Add(microphone);
        AddPanelLabel("Tip: 720p / 30 FPS is a good starting point for low-end PCs.", 22, 448, 8, Muted);
        AddPanelLabel("APP UPDATES", 22, 490, 8);
        updateStatus.SetBounds(22, 515, 236, 34);
        updateStatus.Font = new Font(PixelFont.Family, 8);
        settingsPanel.Controls.Add(updateStatus);
        updateButton.SetBounds(22, 553, 236, 36);
        updateButton.BackColor = Yellow;
        updateButton.ForeColor = Color.FromArgb(20, 20, 20);
        updateButton.FlatStyle = FlatStyle.Flat;
        updateButton.FlatAppearance.BorderSize = 0;
        updateButton.Font = new Font(PixelFont.Family, 8, FontStyle.Bold);
        updateButton.Click += async (_, _) => await CheckForUpdatesAsync(true);
        settingsPanel.Controls.Add(updateButton);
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
        if (settingsOpen) settingsPanel.Visible = true;
        animation.Start();
    }

    private void AnimateSettings()
    {
        int target = settingsOpen ? 460 : 760;
        int next = settingsPanel.Left + (target - settingsPanel.Left) / 3;
        if (Math.Abs(target - settingsPanel.Left) <= 3)
        {
            settingsPanel.Left = target;
            animation.Stop();
            if (!settingsOpen) settingsPanel.Visible = false;
        }
        else settingsPanel.Left = next;
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WmNclButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
    }

    private void ApplyRoundedCorners()
    {
        using var path = new GraphicsPath();
        path.AddArc(0, 0, 24, 24, 180, 90);
        path.AddArc(Width - 24, 0, 24, 24, 270, 90);
        path.AddArc(Width - 24, Height - 24, 24, 24, 0, 90);
        path.AddArc(0, Height - 24, 24, 24, 90, 90);
        path.CloseFigure();
        Region = new Region(path);
    }

    private static void DrawRoundedPanel(Graphics g, Rectangle bounds, int radius, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private string FfmpegPath
    {
        get
        {
            string local = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
            return File.Exists(local) ? local : "ffmpeg.exe";
        }
    }

    private async Task LoadMicrophonesAsync()
    {
        microphone.Items.Clear();
        microphone.Items.Add("Select microphone device");
        microphone.SelectedIndex = 0;
        if (!File.Exists(FfmpegPath)) return;
        try
        {
            var psi = new ProcessStartInfo(FfmpegPath) { UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true };
            foreach (string a in new[] { "-hide_banner", "-list_devices", "true", "-f", "dshow", "-i", "dummy" }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p == null) return;
            string stderr = await p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
            foreach (Match m in Regex.Matches(stderr, "\"([^\"]+)\"\\s+\\(audio\\)"))
                if (!microphone.Items.Contains(m.Groups[1].Value)) microphone.Items.Add(m.Groups[1].Value);
        }
        catch { }
        microphone.SelectedIndex = 0;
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
        if (recorder is { HasExited: false }) { StopRecording(); return; }
        if (!File.Exists(FfmpegPath))
        {
            MessageBox.Show(this, "ffmpeg.exe was not found. Download the complete Windows ZIP from GitHub Actions.", "FFmpeg missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (micEnabled.Checked && microphone.SelectedIndex <= 0)
        {
            MessageBox.Show(this, "Choose a microphone device first, or turn Microphone off.", "Microphone not selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Directory.CreateDirectory(outputDirectory);
        string output = Path.Combine(outputDirectory, $"Lumen_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");
        var psi = new ProcessStartInfo(FfmpegPath) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardInput = true, WorkingDirectory = AppContext.BaseDirectory };
        Add(psi, "-hide_banner", "-y", "-loglevel", "warning");
        string rate = fps.SelectedIndex switch { 0 => "15", 2 => "60", _ => "30" };
        string size = resolution.SelectedIndex switch { 0 => "854:480", 2 => "1920:1080", _ => "1280:720" };
        Add(psi, "-thread_queue_size", "512", "-f", "gdigrab", "-framerate", rate, "-draw_mouse", "1");
        if (gameMode.Checked)
        {
            string target = windowTitle.Text.Trim();
            if (string.IsNullOrWhiteSpace(target))
            {
                MessageBox.Show(this, "Enter part of the game's window title, or switch to Screen mode.", "Game window required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Add(psi, "-i", "title=" + target);
        }
        else Add(psi, "-i", "desktop");

        bool sys = systemAudio.Checked, mic = micEnabled.Checked;
        if (sys) Add(psi, "-thread_queue_size", "512", "-f", "wasapi", "-loopback", "1", "-i", "default");
        if (mic) Add(psi, "-thread_queue_size", "512", "-f", "dshow", "-i", "audio=" + microphone.SelectedItem!.ToString());
        if (sys && mic)
            Add(psi, "-filter_complex", "[1:a][2:a]amix=inputs=2:duration=longest:dropout_transition=2[aout]", "-map", "0:v:0", "-map", "[aout]");
        else if (sys || mic) Add(psi, "-map", "0:v:0", "-map", "1:a:0");
        else Add(psi, "-map", "0:v:0", "-an");

        Add(psi, "-vf", $"scale={size}:force_original_aspect_ratio=decrease,pad={size}:(ow-iw)/2:(oh-ih)/2",
            "-c:v", "libx264", "-preset", "ultrafast", "-crf", "30", "-pix_fmt", "yuv420p", "-r", rate, "-movflags", "+faststart");
        if (sys || mic) Add(psi, "-c:a", "aac", "-b:a", "96k");
        Add(psi, output);

        try
        {
            recorder = new Process { StartInfo = psi, EnableRaisingEvents = true };
            recorder.Exited += (_, _) =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    clock.Stop();
                    record.Text = "START RECORDING";
                    record.BackColor = Yellow;
                    status.Text = "Recording stopped";
                }));
            };
            if (!recorder.Start()) throw new InvalidOperationException("FFmpeg could not start.");
            started = DateTime.Now;
            timerLabel.Text = "00:00:00";
            clock.Start();
            record.Text = "STOP RECORDING";
            record.BackColor = Color.FromArgb(230, 75, 75);
            status.Text = "RECORDING  •  " + Path.GetFileName(output);
            _ = Task.Run(async () =>
            {
                try { while (recorder is { HasExited: false }) { if (await recorder.StandardError.ReadLineAsync() == null) break; } }
                catch { }
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not start recording", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        await Task.CompletedTask;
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
        record.BackColor = Yellow;
        status.Text = "READY TO RECORD";
    }
}

internal sealed class LogoMark : Control
{
    public LogoMark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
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
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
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
