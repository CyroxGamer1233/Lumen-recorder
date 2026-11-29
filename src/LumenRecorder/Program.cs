using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LumenRecorder;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new RecorderForm());
    }
}

internal sealed class RecorderForm : Form
{
    private static readonly Color Bg = Color.FromArgb(17, 17, 17);
    private static readonly Color Panel = Color.FromArgb(29, 29, 29);
    private static readonly Color Yellow = Color.FromArgb(255, 196, 0);
    private static readonly Color Muted = Color.FromArgb(160, 160, 160);

    private readonly RadioButton desktopMode = new() { Text = "Screen", Checked = true };
    private readonly RadioButton gameMode = new() { Text = "Game" };
    private readonly TextBox windowTitle = new() { PlaceholderText = "Game window title (optional)" };
    private readonly ComboBox resolution = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox fps = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox microphone = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox micEnabled = new() { Text = "Microphone", Checked = false };
    private readonly CheckBox systemAudio = new() { Text = "System audio", Checked = true };
    private readonly TextBox folder = new() { ReadOnly = true };
    private readonly Label status = new() { Text = "Ready", ForeColor = Muted, AutoEllipsis = true };
    private readonly Label timer = new() { Text = "00:00:00", ForeColor = Yellow, Font = new Font("Segoe UI", 18, FontStyle.Bold) };
    private readonly Button record = new() { Text = "START RECORDING" };
    private readonly Button folderButton = new() { Text = "Choose folder" };
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 500 };
    private Process? recorder;
    private DateTime started;
    private string outputDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Lumen Recorder");

    public RecorderForm()
    {
        Text = "Lumen Recorder";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(510, 590);
        MinimumSize = new Size(510, 590);
        MaximumSize = new Size(510, 590);
        BackColor = Bg;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

        resolution.Items.AddRange(["480p", "720p", "1080p"]);
        resolution.SelectedIndex = 1;
        fps.Items.AddRange(["15 FPS", "30 FPS", "60 FPS"]);
        fps.SelectedIndex = 1;
        folder.Text = outputDirectory;

        BuildUi();
        Load += async (_, _) => await LoadMicrophonesAsync();
        clock.Tick += (_, _) => timer.Text = (DateTime.Now - started).ToString(@"hh\:mm\:ss");
        FormClosing += (_, _) => StopRecording();
        gameMode.CheckedChanged += (_, _) => windowTitle.Enabled = gameMode.Checked;
    }

    private void BuildUi()
    {
        Controls.Add(new Label { Text = "LUMEN RECORDER", Font = new Font("Segoe UI", 21, FontStyle.Bold), ForeColor = Yellow, AutoSize = true, Location = new Point(26, 22) });
        Controls.Add(new Label { Text = "Lightweight game & screen capture", ForeColor = Muted, AutoSize = true, Location = new Point(29, 61) });
        AddLabel("RECORDING MODE", 28, 105);
        StyleRadio(desktopMode, 30, 130);
        StyleRadio(gameMode, 145, 130);
        windowTitle.SetBounds(28, 164, 454, 34);
        StyleText(windowTitle);
        windowTitle.Enabled = false;
        Controls.Add(windowTitle);
        AddLabel("VIDEO", 28, 218);
        AddLabel("Resolution", 29, 246);
        AddLabel("Frame rate", 265, 246);
        StyleCombo(resolution, 28, 270, 215);
        StyleCombo(fps, 265, 270, 217);
        AddLabel("AUDIO", 28, 322);
        StyleCheck(micEnabled, 29, 350);
        StyleCheck(systemAudio, 190, 350);
        microphone.SetBounds(28, 383, 454, 34);
        StyleCombo(microphone);
        Controls.Add(microphone);
        AddLabel("SAVE LOCATION", 28, 432);
        folder.SetBounds(28, 456, 335, 32);
        StyleText(folder);
        folderButton.SetBounds(371, 456, 111, 32);
        StyleSecondary(folderButton);
        folderButton.Click += (_, _) => ChooseFolder();
        Controls.AddRange([folder, folderButton]);
        timer.SetBounds(28, 500, 160, 34);
        record.SetBounds(190, 495, 292, 48);
        record.BackColor = Yellow;
        record.ForeColor = Color.Black;
        record.FlatStyle = FlatStyle.Flat;
        record.FlatAppearance.BorderSize = 0;
        record.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        record.Cursor = Cursors.Hand;
        record.Click += async (_, _) => await ToggleRecordingAsync();
        Controls.AddRange([timer, record]);
        status.SetBounds(28, 552, 454, 24);
        Controls.Add(status);
    }

    private void AddLabel(string text, int x, int y) =>
        Controls.Add(new Label { Text = text, ForeColor = Yellow, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(x, y) });

    private void StyleRadio(RadioButton c, int x, int y)
    {
        c.SetBounds(x, y, 130, 28);
        c.ForeColor = Color.White;
        c.BackColor = Bg;
        c.Cursor = Cursors.Hand;
        Controls.Add(c);
    }

    private void StyleCheck(CheckBox c, int x, int y)
    {
        c.SetBounds(x, y, 155, 27);
        c.ForeColor = Color.White;
        c.BackColor = Bg;
        c.Cursor = Cursors.Hand;
        Controls.Add(c);
    }

    private void StyleText(TextBox c)
    {
        c.BackColor = Panel;
        c.ForeColor = Color.White;
        c.BorderStyle = BorderStyle.FixedSingle;
    }

    private void StyleCombo(ComboBox c, int x, int y, int width)
    {
        c.SetBounds(x, y, width, 32);
        StyleCombo(c);
        Controls.Add(c);
    }

    private void StyleCombo(ComboBox c)
    {
        c.BackColor = Panel;
        c.ForeColor = Color.White;
    }

    private void StyleSecondary(Button b)
    {
        b.BackColor = Panel;
        b.ForeColor = Color.White;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(65, 65, 65);
        b.Cursor = Cursors.Hand;
        Controls.Add(b);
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
            MessageBox.Show(this, "ffmpeg.exe was not found. Use the complete GitHub Actions ZIP or install FFmpeg and add it to PATH.", "FFmpeg missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            timer.Text = "00:00:00";
            clock.Start();
            record.Text = "STOP RECORDING";
            record.BackColor = Color.FromArgb(220, 70, 70);
            status.Text = "Recording: " + Path.GetFileName(output);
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
        status.Text = "Ready";
    }
}
