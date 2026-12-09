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
    const string ReleaseApi = "https://api.github.com/repos/dukez7/tui-firefox/releases/latest";
    const string FontUrl = "https://github.com/google/fonts/raw/main/ofl/ibmplexmono/";
    const string AddonId = "system24-newtab@local";
    static readonly string[] CssFiles = { "userChrome.css", "userContent.css" };
    static readonly string[] FontWeights = { "Light", "Regular", "Medium", "Bold" };

    static TextBox log;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResource(string file);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [STAThread]
    static void Main()
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        Application.EnableVisualStyles();

        // Window in the theme's colours; IBM Plex Mono may not be installed yet, so it uses Consolas
        Color bg = Color.FromArgb(23, 23, 23), fg = Color.FromArgb(217, 217, 217), cyan = Color.FromArgb(64, 196, 212);
        var form = new Form
        {
            Text = "TUI Firefox", ClientSize = new Size(560, 340), StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedSingle, MaximizeBox = false, BackColor = bg, ForeColor = fg,
            Font = new Font("Consolas", 10), Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        };
        var intro = new Label
        {
            Location = new Point(16, 14), Size = new Size(528, 40),
            Text = "Installs the theme, the IBM Plex Mono font and the new tab add-on into your default Firefox profile."
        };
        var install = MakeButton("Install", 16, cyan);
        var uninstall = MakeButton("Uninstall", 172, fg);
        log = new TextBox
        {
            Location = new Point(16, 108), Size = new Size(528, 216), Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(30, 30, 30), ForeColor = fg,
            BorderStyle = BorderStyle.FixedSingle
        };
        form.Controls.AddRange(new Control[] { intro, install, uninstall, log });

        Action<Action> run = async work =>
        {
            // Firefox reads the CSS and user.js only at startup, and rewrites prefs.js while running
            while (Process.GetProcessesByName("firefox").Length > 0)
                if (MessageBox.Show("Firefox is running. Close it, then click OK.", "TUI Firefox",
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            install.Enabled = uninstall.Enabled = false;
            log.Clear();
            try { await Task.Run(work); }
            catch (Exception e) { Log("Error: " + e.Message); }
            install.Enabled = uninstall.Enabled = true;
        };
        install.Click += (s, e) => run(Install);
        uninstall.Click += (s, e) => run(Uninstall);

        Application.Run(form);
    }

    static Button MakeButton(string text, int x, Color color)
    {
        var b = new Button { Text = text, Location = new Point(x, 60), Size = new Size(140, 34), FlatStyle = FlatStyle.Flat, ForeColor = color };
        b.FlatAppearance.BorderColor = color;
        return b;
    }

    static void Log(string text)
    {
        log.BeginInvoke((Action)(() => log.AppendText(text + "\r\n")));
    }

    static void Install()
    {
        string prof = DefaultProfile();
        Log("Profile: " + prof);

        Log("Installing IBM Plex Mono...");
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

        Log("Copying userChrome.css and userContent.css...");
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
                Log("  Saved your old " + f + " as " + f + "." + stamp + ".bak");
            }
            File.WriteAllText(dst, css);
        }

        Log("Updating user.js...");
        string userJs = Path.Combine(prof, "user.js");
        var existing = File.Exists(userJs) ? File.ReadAllLines(userJs) : new string[0];
        var missing = OurPrefLines().Where(l => !existing.Contains(l)).ToList();
        // Leading blank line guards against an existing file that does not end with a newline
        if (missing.Count > 0) File.AppendAllLines(userJs, new[] { "" }.Concat(missing));

        Log("Downloading the new tab add-on...");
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
        Log("");
        Log("Done. In Firefox, click Add, then Keep Changes both times it asks.");
    }

    static void Uninstall()
    {
        string prof = DefaultProfile();
        Log("Profile: " + prof);

        Log("Removing userChrome.css and userContent.css...");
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
                Log("  Restored your " + f + " from " + Path.GetFileName(bak));
            }
        }

        Log("Removing the prefs...");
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

        Log("Removing the new tab add-on...");
        // Firefox notices the missing file at its next start and drops the add-on and its new tab override
        string xpi = Path.Combine(prof, "extensions", AddonId + ".xpi");
        if (File.Exists(xpi)) File.Delete(xpi);

        Log("");
        Log("Done. IBM Plex Mono stays installed; remove it in Windows Settings > Fonts if you want.");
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
