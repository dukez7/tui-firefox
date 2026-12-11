// TUI Firefox installer and uninstaller. Build with installer/build.ps1 (uses the C# 5 compiler that ships with Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup
{
    const string ReleaseApi = "https://api.github.com/repos/dukez7/cyan-mono-tui-new-tab/releases/latest";
    const string FontUrl = "https://github.com/google/fonts/raw/main/ofl/ibmplexmono/";
    const string AddonId = "system24-newtab@local";
    static readonly string[] CssFiles = { "userChrome.css", "userContent.css" };
    static readonly string[] FontWeights = { "Light", "Regular", "Medium", "Bold" };

    // The theme's colours; IBM Plex Mono may not be installed yet, so the window uses Consolas
    static readonly Color Bg = Color.FromArgb(17, 17, 17), Fg = Color.FromArgb(217, 217, 217), Cyan = Color.FromArgb(64, 196, 212),
        Line = Color.FromArgb(42, 42, 42), Dim = Color.FromArgb(119, 119, 119), Red = Color.FromArgb(224, 108, 117);
    static readonly Font MainFont = new Font("Consolas", 10), LabelFont = new Font("Consolas", 8.5f);

    static RichTextBox log;
    static Label progress;
    static int stepNo, stepTotal, stepStart = -1, stepLength;
    static bool restored;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResource(string file);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [STAThread]
    static void Main()
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        Application.EnableVisualStyles();

        var form = new Form
        {
            Text = "TUI Firefox", ClientSize = new Size(560, 384), StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedSingle, MaximizeBox = false, BackColor = Bg, ForeColor = Fg,
            Font = MainFont, Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        };
        form.Paint += (s, e) =>
        {
            DrawFrame(e.Graphics, new Rectangle(16, 16, 528, 112), "setup", Line, Dim);
            DrawFrame(e.Graphics, new Rectangle(16, 146, 528, 222), "log", Line, Dim);
        };
        var intro = new Label
        {
            Location = new Point(30, 30), Size = new Size(500, 36), ForeColor = Dim,
            Text = "Installs the theme, the IBM Plex Mono font and the new tab add-on into your default Firefox profile."
        };
        var install = MakeButton("install", new Point(30, 76), Cyan);
        var uninstall = MakeButton("uninstall", new Point(186, 76), Fg);
        log = new RichTextBox
        {
            Location = new Point(30, 162), Size = new Size(500, 172), ReadOnly = true, BorderStyle = BorderStyle.None,
            ScrollBars = RichTextBoxScrollBars.Vertical, BackColor = Bg, ForeColor = Fg, DetectUrls = false
        };
        progress = new Label { Location = new Point(30, 340), Size = new Size(500, 18), ForeColor = Cyan };
        form.Controls.AddRange(new Control[] { intro, install, uninstall, log, progress });

        Action<Action, int, Action> run = async (work, steps, done) =>
        {
            // Firefox reads the CSS and user.js only at startup, and rewrites prefs.js while running
            while (Process.GetProcessesByName("firefox").Length > 0)
                if (MessageBox.Show("Firefox is running. Close it, then click OK.", "TUI Firefox",
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            install.Enabled = uninstall.Enabled = false;
            log.Clear();
            stepNo = 0; stepTotal = steps; stepStart = -1; restored = false;
            progress.Text = "";
            bool ok = false;
            try { await Task.Run(work); ok = true; }
            catch (Exception e) { log.BeginInvoke((Action)(() => Append("error  " + e.Message + "\r\n", Red))); }
            install.Enabled = uninstall.Enabled = true;
            if (ok) { FinishStep(); ShowDone(form, done); }
        };
        install.Click += (s, e) => run(Install, 4, () => InstalledDialog(form));
        uninstall.Click += (s, e) => run(Uninstall, 3, () => RemovedDialog(form));

        Application.Run(form);
    }

    static Button MakeButton(string text, Point at, Color color)
    {
        var b = new Button { Text = text, Location = at, Size = new Size(140, 34), FlatStyle = FlatStyle.Flat, ForeColor = color, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = color == Fg ? Line : color;
        b.FlatAppearance.BorderSize = 2;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(28, 28, 28);
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(36, 36, 36);
        return b;
    }

    // A 2px panel with a "┌ label" title sitting on its top edge, like the new tab page
    static void DrawFrame(Graphics g, Rectangle r, string label, Color border, Color text)
    {
        using (var pen = new Pen(border, 2) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
            g.DrawRectangle(pen, r);
        string s = "┌ " + label;
        Size size = TextRenderer.MeasureText(g, s, LabelFont, Size.Empty, TextFormatFlags.NoPadding);
        var at = new Point(r.X + 8, r.Y + 1 - size.Height / 2);
        using (var brush = new SolidBrush(Bg)) g.FillRectangle(brush, at.X - 4, at.Y, size.Width + 8, size.Height);
        TextRenderer.DrawText(g, s, LabelFont, at, text, TextFormatFlags.NoPadding);
    }

    static void Append(string text, Color color)
    {
        log.SelectionStart = log.TextLength;
        log.SelectionLength = 0;
        log.SelectionColor = color;
        log.AppendText(text);
        log.ScrollToCaret();
    }

    static void Log(string text)
    {
        log.BeginInvoke((Action)(() => Append(text + "\r\n", Fg)));
    }

    // Shows ".." on the running step and turns the previous one into "ok"
    static void Step(string text)
    {
        log.BeginInvoke((Action)(() =>
        {
            FinishStep();
            stepStart = log.TextLength;
            stepLength = text.Length + 4;
            Append("..  " + text + "\r\n", Dim);
            stepNo++;
            UpdateProgress(stepNo - 1);
        }));
    }

    static void FinishStep()
    {
        if (stepStart < 0) return;
        log.Select(stepStart, stepLength);
        log.SelectionColor = Fg;
        log.Select(stepStart, 2);
        log.SelectedText = "ok";
        log.Select(stepStart, 2);
        log.SelectionColor = Cyan;
        log.Select(log.TextLength, 0);
        stepStart = -1;
        UpdateProgress(stepNo);
    }

    static void UpdateProgress(int done)
    {
        const int width = 28;
        int filled = stepTotal == 0 ? 0 : width * done / stepTotal;
        progress.Text = new string('█', filled) + new string('░', width - filled) + "  " + done + "/" + stepTotal;
    }

    static void ShowDone(Form owner, Action dialog)
    {
        // Dims the main window behind the dialog
        var scrim = new Form
        {
            FormBorderStyle = FormBorderStyle.None, BackColor = Color.Black, Opacity = 0.55, ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual, Bounds = owner.Bounds
        };
        scrim.Show(owner);
        try { dialog(); } finally { scrim.Close(); owner.Activate(); }
    }

    static void InstalledDialog(Form owner)
    {
        Dialog(owner, "installed", "TUI Firefox is installed", Cyan,
            "Firefox is open now. To finish:\r\n\r\n" +
            "1. Click Add on the add-on prompt.\r\n" +
            "2. Click Keep Changes both times Firefox asks.", null);
    }

    static void RemovedDialog(Form owner)
    {
        Dialog(owner, "removed", "TUI Firefox is removed", Color.FromArgb(85, 85, 85),
            "Firefox will use its normal look the next time it starts." +
            (restored ? "\r\n\r\nYour old userChrome.css and userContent.css were restored." : ""),
            "IBM Plex Mono stays installed. Remove it in Windows Settings > Fonts if you want.");
    }

    static void Dialog(Form owner, string label, string title, Color border, string body, string note)
    {
        const int w = 420, pad = 20;
        // The strip above the border is see-through, so the frame's title can sit on the top edge
        Color key = Color.FromArgb(255, 0, 255);
        var dlg = new Form
        {
            FormBorderStyle = FormBorderStyle.None, BackColor = Bg, ForeColor = Fg, Font = MainFont, ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual, TransparencyKey = key, Text = title, KeyPreview = true
        };
        var heading = new Label { Text = title, Font = new Font("Consolas", 12), ForeColor = Color.FromArgb(238, 238, 238), AutoSize = true, Location = new Point(pad, 30) };
        var text = new Label { Text = body, AutoSize = true, MaximumSize = new Size(w - 2 * pad, 0), Location = new Point(pad, 62) };
        dlg.Controls.AddRange(new Control[] { heading, text });
        int y = 62 + text.PreferredSize.Height;
        if (note != null)
        {
            var dim = new Label { Text = note, ForeColor = Dim, AutoSize = true, MaximumSize = new Size(w - 2 * pad, 0), Location = new Point(pad, y + 14) };
            dlg.Controls.Add(dim);
            y += 14 + dim.PreferredSize.Height;
        }
        var ok = MakeButton("ok", new Point(w - pad - 100, y + 20), border == Cyan ? Cyan : Fg);
        ok.Width = 100;
        ok.DialogResult = DialogResult.OK;
        dlg.Controls.Add(ok);
        dlg.AcceptButton = dlg.CancelButton = ok;
        dlg.ClientSize = new Size(w, y + 20 + 34 + pad);
        dlg.Location = new Point(owner.Left + (owner.Width - w) / 2, owner.Top + (owner.Height - dlg.Height) / 2);
        dlg.Paint += (s, e) =>
        {
            using (var brush = new SolidBrush(key)) e.Graphics.FillRectangle(brush, 0, 0, w, 8);
            DrawFrame(e.Graphics, new Rectangle(0, 8, w, dlg.ClientSize.Height - 8), label, border, border == Cyan ? Cyan : Color.FromArgb(153, 153, 153));
        };
        dlg.ShowDialog(owner);
    }

    static void Install()
    {
        string prof = DefaultProfile();
        Log("profile  " + prof);

        Step("IBM Plex Mono");
        string fontDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts");
        string sysFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        Directory.CreateDirectory(fontDir);
        using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts"))
        using (var web = new WebClient())
            foreach (string w in FontWeights)
            {
                string file = "IBMPlexMono-" + w + ".ttf", dst = Path.Combine(fontDir, file);
                if (File.Exists(Path.Combine(sysFonts, file)) || File.Exists(dst)) continue;
                web.DownloadFile(FontUrl + file, dst);
                key.SetValue("IBM Plex Mono " + w + " (TrueType)", dst);
                AddFontResource(dst); // usable now instead of after the next sign-in
            }
        PostMessage((IntPtr)0xffff, 0x001D, IntPtr.Zero, IntPtr.Zero); // WM_FONTCHANGE to all windows

        Step("userChrome.css, userContent.css");
        string chrome = Path.Combine(prof, "chrome");
        Directory.CreateDirectory(chrome);
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        foreach (string f in CssFiles)
        {
            string dst = Path.Combine(chrome, f), css = Resource(f);
            // Back up only the user's own CSS; an older copy of this theme would be restored on uninstall otherwise
            if (File.Exists(dst) && File.ReadAllText(dst) != css && !(File.ReadLines(dst).FirstOrDefault() ?? "").StartsWith("/* system24 for Firefox"))
            {
                File.Copy(dst, dst + "." + stamp + ".bak");
                Log("    saved your old " + f + " as " + f + "." + stamp + ".bak");
            }
            File.WriteAllText(dst, css);
        }

        Step("user.js");
        string userJs = Path.Combine(prof, "user.js");
        var existing = File.Exists(userJs) ? File.ReadAllLines(userJs) : new string[0];
        var missing = OurPrefLines().Where(l => !existing.Contains(l)).ToList();
        // Leading blank line guards against an existing file that does not end with a newline
        if (missing.Count > 0) File.AppendAllLines(userJs, new[] { "" }.Concat(missing));

        Step("new tab add-on");
        string xpi;
        using (var web = new WebClient())
        {
            web.Headers.Add("User-Agent", "tui-firefox-setup"); // GitHub's API rejects requests without one
            var m = Regex.Match(web.DownloadString(ReleaseApi), "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.xpi)\"");
            if (!m.Success) throw new Exception("The latest release has no .xpi file.");
            xpi = Path.Combine(Path.GetTempPath(), Path.GetFileName(m.Groups[1].Value));
            web.DownloadFile(m.Groups[1].Value, xpi);
        }

        // Opening the signed .xpi makes Firefox show its normal install prompt; add-ons cannot be installed silently
        Process.Start("firefox", new Uri(xpi).AbsoluteUri);
    }

    static void Uninstall()
    {
        string prof = DefaultProfile();
        Log("profile  " + prof);

        Step("remove userChrome.css, userContent.css");
        string chrome = Path.Combine(prof, "chrome");
        foreach (string f in CssFiles)
        {
            string dst = Path.Combine(chrome, f);
            if (File.Exists(dst)) File.Delete(dst);
            // The oldest backup is the user's own file; later ones can be older copies of this theme
            string bak = Directory.Exists(chrome) ? Directory.GetFiles(chrome, f + ".*.bak").OrderBy(p => p).FirstOrDefault() : null;
            if (bak != null)
            {
                File.Move(bak, dst);
                Log("    restored your " + f + " from " + Path.GetFileName(bak));
                restored = true;
            }
        }

        Step("remove the prefs");
        var ours = OurPrefLines().ToList();
        string userJs = Path.Combine(prof, "user.js");
        if (File.Exists(userJs))
        {
            // Includes the comment lines, which a manual install copies along with the prefs
            var ourLines = Resource("user.js").Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0).ToList();
            var kept = File.ReadAllLines(userJs).Where(l => !ourLines.Contains(l)).ToList();
            if (kept.All(string.IsNullOrWhiteSpace)) File.Delete(userJs); else File.WriteAllLines(userJs, kept);
        }
        // Firefox copies user.js values into prefs.js, so they would stay set without this
        string prefsJs = Path.Combine(prof, "prefs.js");
        if (File.Exists(prefsJs))
        {
            var names = ours.Select(l => Regex.Match(l, "^user_pref\\(\"[^\"]+\"").Value).ToList();
            File.WriteAllLines(prefsJs, File.ReadAllLines(prefsJs).Where(l => !names.Any(l.StartsWith)));
        }

        Step("remove the new tab add-on");
        // Firefox notices the missing file at its next start and drops the add-on and its new tab override
        string xpi = Path.Combine(prof, "extensions", AddonId + ".xpi");
        if (File.Exists(xpi)) File.Delete(xpi);

    }

    static IEnumerable<string> OurPrefLines()
    {
        return Resource("user.js").Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("user_pref"));
    }

    static string Resource(string name)
    {
        using (var s = typeof(Setup).Assembly.GetManifestResourceStream(name))
        using (var r = new StreamReader(s)) return r.ReadToEnd();
    }

    static string DefaultProfile()
    {
        string ffDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Mozilla\Firefox");
        string ini = Path.Combine(ffDir, "profiles.ini");
        if (!File.Exists(ini)) throw new Exception("No Firefox profile found. Start Firefox once, close it, then try again.");
        var sections = new List<KeyValuePair<string, Dictionary<string, string>>>();
        foreach (string line in File.ReadAllLines(ini))
        {
            var h = Regex.Match(line, @"^\[(.+)\]$");
            var kv = Regex.Match(line, "^([^=]+)=(.*)$");
            if (h.Success) sections.Add(new KeyValuePair<string, Dictionary<string, string>>(h.Groups[1].Value, new Dictionary<string, string>()));
            else if (kv.Success && sections.Count > 0) sections.Last().Value[kv.Groups[1].Value] = kv.Groups[2].Value;
        }
        // shortcut: uses the first Firefox install's default profile; add a profile picker if people run several installs
        string path = sections.Where(s => s.Key.StartsWith("Install") && s.Value.ContainsKey("Default")).Select(s => s.Value["Default"]).FirstOrDefault()
            ?? sections.Where(s => s.Value.ContainsKey("Path") && s.Value.ContainsKey("Default") && s.Value["Default"] == "1").Select(s => s.Value["Path"]).FirstOrDefault();
        if (path == null) throw new Exception("Could not find the default Firefox profile in profiles.ini.");
        if (!Path.IsPathRooted(path)) path = Path.Combine(ffDir, path.Replace('/', '\\'));
        if (!Directory.Exists(path)) throw new Exception("Profile folder does not exist: " + path);
        return path;
    }
}
