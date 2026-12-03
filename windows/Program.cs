// Claude Limits for Windows: pixel Claude in the system tray; click for a pop-up with your usage limits.
// Data comes from claude.ai through a hidden WebView2 (sign in once via "Sign in").
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace ClaudeLimits
{
    sealed class Limit
    {
        public string Title;
        public double Pct;
        public DateTime? Resets;
    }

    enum Mood { Chill, Awake, Stressed, Off }

    // MARK: Pixel mascot (the same grid as the Mac app)

    static class Mascot
    {
        // o body, b headphones, k eyes, d sweat drop
        static readonly string[] Base =
        {
            "....bbbbbbbb....",
            "...b........b...",
            "..b..........b..",
            "..boooooooooob..",
            ".bboooooooooobb.",
            ".bboooooooooobb.",
            ".bboooooooooobb.",
            "oooooooooooooooo",
            "oooooooooooooooo",
            "...oooooooooo...",
            "....o.o..o.o....",
            "....o.o..o.o....",
        };

        public static readonly Color Orange = Color.FromArgb(217, 120, 87);

        // A square picture, 16 pixels of `pixel` size on each side, with the mascot centred.
        public static Bitmap Draw(Mood mood, int pixel, bool blink)
        {
            char[][] g = Base.Select(r => r.ToCharArray()).ToArray();
            if (blink || mood == Mood.Chill || mood == Mood.Off)
            {
                foreach (int c in new[] { 4, 5, 10, 11 }) g[5][c] = 'k';   // eyes closed
            }
            else
            {
                g[4][5] = 'k'; g[5][5] = 'k'; g[4][10] = 'k'; g[5][10] = 'k';   // eyes open
            }
            if (mood == Mood.Stressed) { g[1][14] = 'd'; g[2][15] = 'd'; }

            var colors = new Dictionary<char, Color>
            {
                { 'o', mood == Mood.Off ? Color.FromArgb(142, 142, 147) : Orange },
                { 'b', Color.FromArgb(41, 69, 140) },
                { 'k', Color.FromArgb(31, 26, 23) },
                { 'd', Color.FromArgb(125, 196, 255) },
            };
            var bmp = new Bitmap(16 * pixel, 16 * pixel, PixelFormat.Format32bppArgb);
            using (Graphics gr = Graphics.FromImage(bmp))
            {
                gr.Clear(Color.Transparent);
                for (int r = 0; r < g.Length; r++)
                {
                    for (int c = 0; c < g[r].Length; c++)
                    {
                        if (g[r][c] == '.') continue;
                        using (var b = new SolidBrush(colors[g[r][c]]))
                        {
                            gr.FillRectangle(b, c * pixel, (r + 2) * pixel, pixel, pixel);
                        }
                    }
                }
            }
            return bmp;
        }
    }

    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    }

    // MARK: Pop-up

    sealed class Popup : Form
    {
        readonly App app;
        Rectangle loginRow, pageLink, quitLink;
        public DateTime HiddenAt = DateTime.MinValue;

        public Popup(App app)
        {
            this.app = app;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
        }

        float S { get { return DeviceDpi / 96f; } }
        int Px(float v) { return (int)Math.Round(v * S); }

        static bool Dark
        {
            get
            {
                try
                {
                    object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                    return v is int && (int)v == 0;
                }
                catch { return false; }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch { }   // rounded corners on Windows 11
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            HiddenAt = DateTime.UtcNow;
            Hide();
        }

        // Opens next to the tray icon, which is where the mouse is when it was just clicked.
        public void ShowAtTray()
        {
            ClientSize = new Size(Px(290), Render(null));
            Point cur = Cursor.Position;
            Rectangle wa = Screen.FromPoint(cur).WorkingArea;
            int x = Math.Max(wa.Left + 8, Math.Min(cur.X - Width / 2, wa.Right - Width - 8));
            int y = cur.Y > wa.Top + wa.Height / 2 ? wa.Bottom - Height - 8 : wa.Top + 8;
            Location = new Point(x, y);
            Show();
            Activate();
            Invalidate();
        }

        public void Changed()
        {
            if (!Visible) return;
            int h = Render(null);
            if (h != ClientSize.Height)
            {
                int bottom = Bottom;
                ClientSize = new Size(ClientSize.Width, h);
                if (Top > Screen.FromControl(this).WorkingArea.Top + 20) Top = bottom - Height;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e) { Render(e.Graphics); }

        // Draws the pop-up and returns its height. With no graphics it only measures.
        int Render(Graphics g)
        {
            bool dark = Dark;
            Color bg = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(249, 249, 249);
            Color fg = dark ? Color.FromArgb(240, 240, 240) : Color.FromArgb(27, 27, 27);
            Color sub = dark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(110, 110, 110);
            Color track = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(224, 224, 224);
            Color edge = dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(205, 205, 205);
            const TextFormatFlags left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            const TextFormatFlags right = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

            int pad = Px(16), width = Px(290), w = width - 2 * pad, y = pad;
            using (var head = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (var body = new Font("Segoe UI", 9f))
            using (var bold = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (var small = new Font("Segoe UI", 8.25f))
            {
                if (g != null)
                {
                    g.Clear(bg);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                }

                // Header: mascot, title, caption
                int px = Math.Max(2, (int)Math.Round(3 * S));
                int side = 16 * px;
                if (g != null)
                {
                    using (Bitmap m = Mascot.Draw(app.Mood, px, app.Blink)) g.DrawImageUnscaled(m, pad, y - px);
                    int tx = pad + side + Px(12);
                    TextRenderer.DrawText(g, "Claude limits", head, new Rectangle(tx, y + Px(3), w - side, Px(20)), fg, left);
                    TextRenderer.DrawText(g, app.Caption, small, new Rectangle(tx, y + Px(24), w - side, Px(16)), sub, left);
                }
                y += side - px + Px(12);

                // Limits
                if (!app.SignedIn)
                {
                    if (g != null) TextRenderer.DrawText(g, "Sign in to claude.ai to see your limits.", body, new Rectangle(pad, y, w, Px(20)), fg, left);
                    y += Px(34);
                }
                else if (app.Rows.Count == 0)
                {
                    if (g != null) TextRenderer.DrawText(g, "Loading your limits…", body, new Rectangle(pad, y, w, Px(20)), sub, left);
                    y += Px(34);
                }
                else
                {
                    foreach (Limit row in app.Rows)
                    {
                        if (g != null)
                        {
                            TextRenderer.DrawText(g, row.Title, body, new Rectangle(pad, y, w - Px(50), Px(18)), fg, left | TextFormatFlags.EndEllipsis);
                            TextRenderer.DrawText(g, ((int)Math.Round(row.Pct)) + "%", bold, new Rectangle(pad + w - Px(50), y, Px(50), Px(18)), fg, right);
                            var bar = new RectangleF(pad, y + Px(24), w, Px(6));
                            using (var b = new SolidBrush(track)) Capsule(g, b, bar);
                            float fill = Math.Max(bar.Height, bar.Width * (float)Math.Min(row.Pct / 100.0, 1.0));
                            using (var b = new SolidBrush(row.Pct >= 80 ? Color.FromArgb(232, 60, 60) : Mascot.Orange))
                                Capsule(g, b, new RectangleF(bar.X, bar.Y, fill, bar.Height));
                            TextRenderer.DrawText(g, App.ResetText(row.Resets), small, new Rectangle(pad, y + Px(34), w, Px(16)), sub, left);
                        }
                        y += Px(64);
                    }
                }

                // Open at login
                loginRow = new Rectangle(pad, y, w, Px(20));
                if (g != null)
                {
                    var box = new Rectangle(pad, y + Px(3), Px(14), Px(14));
                    if (App.OpenAtLogin)
                    {
                        using (var b = new SolidBrush(Mascot.Orange)) g.FillRectangle(b, box);
                        using (var p = new Pen(Color.White, Math.Max(1.5f, 1.6f * S)))
                        {
                            g.DrawLines(p, new[]
                            {
                                new PointF(box.Left + box.Width * 0.22f, box.Top + box.Height * 0.52f),
                                new PointF(box.Left + box.Width * 0.43f, box.Top + box.Height * 0.72f),
                                new PointF(box.Left + box.Width * 0.78f, box.Top + box.Height * 0.28f),
                            });
                        }
                    }
                    else
                    {
                        using (var p = new Pen(sub)) g.DrawRectangle(p, box.X, box.Y, box.Width - 1, box.Height - 1);
                    }
                    TextRenderer.DrawText(g, "Open at login", small, new Rectangle(pad + Px(22), y, w - Px(22), Px(20)), fg, left);
                }
                y += Px(30);

                // Links
                string page = app.SignedIn ? "Usage page" : "Sign in";
                Size ps = TextRenderer.MeasureText(page, small), qs = TextRenderer.MeasureText("Quit", small);
                pageLink = new Rectangle(pad, y, ps.Width, Px(18));
                quitLink = new Rectangle(pad + w - qs.Width, y, qs.Width, Px(18));
                if (g != null)
                {
                    TextRenderer.DrawText(g, page, small, pageLink, sub, left);
                    TextRenderer.DrawText(g, "Quit", small, quitLink, sub, right);
                }
                y += Px(18) + pad;

                if (g != null)
                {
                    using (var p = new Pen(edge)) g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
                }
            }
            return y;
        }

        static void Capsule(Graphics g, Brush b, RectangleF r)
        {
            float d = r.Height;
            if (r.Width < d) r.Width = d;
            using (var path = new GraphicsPath())
            {
                path.AddArc(r.X, r.Y, d, d, 90, 180);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
                path.CloseFigure();
                g.FillPath(b, path);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hot = loginRow.Contains(e.Location) || pageLink.Contains(e.Location) || quitLink.Contains(e.Location);
            Cursor = hot ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (loginRow.Contains(e.Location)) { App.OpenAtLogin = !App.OpenAtLogin; Invalidate(); }
            else if (pageLink.Contains(e.Location)) app.OpenPage();
            else if (quitLink.Contains(e.Location)) app.Quit();
        }
    }

    // MARK: App

    sealed class App : ApplicationContext
    {
        const string UsageUrl = "https://claude.ai/settings/usage";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeLimits");

        // Reads the usage of the active organization (or any other one that has usage) and posts it back as text lines.
        const string Js = @"
(async () => {
  try {
    const orgs = await (await fetch('/api/organizations')).json();
    const active = (document.cookie.match(/lastActiveOrg=([^;]+)/) || [])[1];
    orgs.sort((a, b) => (b.uuid === active) - (a.uuid === active));
    for (const org of orgs) {
      const t = await (await fetch(`/api/organizations/${org.uuid}/usage`)).text();
      let u = null;
      try { u = JSON.parse(t); } catch (e) {}
      if (!u || !(u.five_hour || u.seven_day)) continue;
      const lines = ['ok'];
      const add = (title, pct, resets) => { if (pct != null) lines.push([title, pct, resets || ''].join('\t')); };
      if (u.five_hour) add('Current session', u.five_hour.utilization, u.five_hour.resets_at);
      if (u.seven_day) add('This week', u.seven_day.utilization, u.seven_day.resets_at);
      for (const l of (u.limits || [])) {
        if (l.kind !== 'weekly_scoped') continue;
        const s = l.scope || {};
        add(((s.model && s.model.display_name) || s.surface || 'Other') + ' this week', l.percent, l.resets_at);
      }
      window.chrome.webview.postMessage(lines.join('\n'));
      return;
    }
    window.chrome.webview.postMessage('none');
  } catch (e) {
    window.chrome.webview.postMessage('error ' + e);
  }
})();";

        public readonly List<Limit> Rows = new List<Limit>();
        public bool SignedIn = true;
        public bool Blink;

        readonly NotifyIcon tray = new NotifyIcon();
        readonly Dictionary<string, Icon> icons = new Dictionary<string, Icon>();
        readonly Popup popup;
        readonly Form signIn = new Form();
        readonly WebView2 web = new WebView2();
        readonly Timer refreshTimer = new Timer { Interval = 300000 };
        readonly Timer blinkTimer = new Timer { Interval = 4500 };
        readonly Timer unblinkTimer = new Timer { Interval = 150 };

        public App()
        {
            popup = new Popup(this);

            signIn.Text = "Claude Limits";
            signIn.ClientSize = new Size(480, 680);
            signIn.StartPosition = FormStartPosition.CenterScreen;
            try { signIn.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            web.Dock = DockStyle.Fill;
            signIn.Controls.Add(web);
            signIn.FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; signIn.Hide(); }
            };

            var menu = new ContextMenuStrip();
            menu.Items.Add("Usage page", null, (s, e) => OpenPage());
            var login = new ToolStripMenuItem("Open at login");
            login.Click += (s, e) => { OpenAtLogin = !OpenAtLogin; };
            menu.Items.Add(login);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (s, e) => Quit());
            menu.Opening += (s, e) => { login.Checked = OpenAtLogin; };
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) TogglePopup(); };
            tray.Visible = true;
            UpdateUi();

            refreshTimer.Tick += (s, e) => Refresh();
            refreshTimer.Start();
            blinkTimer.Tick += (s, e) => { Blink = true; UpdateUi(); unblinkTimer.Start(); };
            blinkTimer.Start();
            unblinkTimer.Tick += (s, e) => { unblinkTimer.Stop(); Blink = false; UpdateUi(); };

            // `--demo` shows sample limits without contacting claude.ai, for screenshots and the launch test.
            if (Environment.GetCommandLineArgs().Contains("--demo"))
            {
                Rows.Add(new Limit { Title = "Current session", Pct = 6, Resets = DateTime.Now.AddMinutes(141) });
                Rows.Add(new Limit { Title = "This week", Pct = 67, Resets = DateTime.Now.AddDays(3) });
                Rows.Add(new Limit { Title = "Fable this week", Pct = 84, Resets = DateTime.Now.AddDays(3) });
                UpdateUi();
            }
            else
            {
                InitWeb();
            }

            // `ClaudeLimits.exe --show` opens the pop-up by itself a few seconds after launch.
            if (Environment.GetCommandLineArgs().Contains("--show"))
            {
                var show = new Timer { Interval = 6000 };
                show.Tick += (s, e) => { show.Stop(); popup.ShowAtTray(); };
                show.Start();
            }
        }

        public Mood Mood
        {
            get
            {
                if (!SignedIn) return Mood.Off;
                double top = Rows.Count == 0 ? 0 : Rows.Max(r => r.Pct);
                return top >= 80 ? Mood.Stressed : top >= 50 ? Mood.Awake : Mood.Chill;
            }
        }

        public string Caption
        {
            get
            {
                switch (Mood)
                {
                    case Mood.Chill: return "Plenty left. Vibing.";
                    case Mood.Awake: return "Getting busy.";
                    case Mood.Stressed: return "Running hot. Pace yourself.";
                    default: return "Not signed in";
                }
            }
        }

        public static bool OpenAtLogin
        {
            get
            {
                try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Claude Limits") != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue("Claude Limits", "\"" + Application.ExecutablePath + "\"");
                        else k.DeleteValue("Claude Limits", false);
                    }
                }
                catch (Exception ex) { Log("open at login: " + ex.Message); }
            }
        }

        public static string ResetText(DateTime? date)
        {
            if (date == null) return " ";
            int s = (int)(date.Value - DateTime.Now).TotalSeconds;
            if (s <= 0) return "Resetting now";
            if (s < 86400)
            {
                int h = s / 3600, m = s % 3600 / 60;
                return h > 0 ? "Resets in " + h + " hr " + m + " min" : "Resets in " + m + " min";
            }
            return "Resets " + date.Value.ToString("ddd HH:mm", CultureInfo.InvariantCulture);
        }

        async void InitWeb()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                IntPtr formHandle = signIn.Handle, webHandle = web.Handle;   // the page loads while the window stays hidden
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(DataDir, "WebView2"));
                await web.EnsureCoreWebView2Async(env);
                web.CoreWebView2.WebMessageReceived += OnMessage;
                web.CoreWebView2.NavigationCompleted += (s, e) => Refresh();   // e.g. right after sign-in
                web.CoreWebView2.Navigate(UsageUrl);
            }
            catch (Exception ex)
            {
                Log("webview: " + ex);
                MessageBox.Show("Claude Limits needs the Microsoft Edge WebView2 Runtime, which comes with Windows 11.\n\n" +
                                "On Windows 10, install it from https://developer.microsoft.com/microsoft-edge/webview2 and start Claude Limits again.",
                                "Claude Limits", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        static bool OnClaude(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Host == "claude.ai";
        }

        public void Refresh()
        {
            try
            {
                if (web.CoreWebView2 == null || !OnClaude(web.CoreWebView2.Source)) return;
                web.CoreWebView2.ExecuteScriptAsync(Js);
            }
            catch (Exception ex) { Log("refresh: " + ex.Message); }
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!OnClaude(e.Source)) return;
            string msg;
            try { msg = e.TryGetWebMessageAsString(); } catch { return; }
            if (msg == null) return;
            string[] lines = msg.Split('\n');
            Rows.Clear();
            if (lines[0] != "ok")
            {
                if (msg.StartsWith("error")) Log(msg);
                SignedIn = false;
            }
            else
            {
                SignedIn = true;
                foreach (string line in lines.Skip(1))
                {
                    string[] f = line.Split('\t');
                    double pct;
                    if (f.Length < 3 || !double.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out pct)) continue;
                    DateTime? resets = null;
                    DateTimeOffset d;
                    if (DateTimeOffset.TryParse(f[2], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d))
                    {
                        // Round to the minute so 11:59:59.9 shows as 12:00, like claude.ai does.
                        DateTime local = d.LocalDateTime;
                        resets = new DateTime((long)Math.Round(local.Ticks / (double)TimeSpan.TicksPerMinute) * TimeSpan.TicksPerMinute, DateTimeKind.Local);
                    }
                    Rows.Add(new Limit { Title = f[0], Pct = pct, Resets = resets });
                }
            }
            UpdateUi();
        }

        void UpdateUi()
        {
            Mood mood = Mood;
            string key = mood + (Blink ? "b" : "");
            Icon icon;
            if (!icons.TryGetValue(key, out icon))
            {
                using (Bitmap bmp = Mascot.Draw(mood, 2, Blink)) icon = Icon.FromHandle(bmp.GetHicon());
                icons[key] = icon;
            }
            if (tray.Icon != icon) tray.Icon = icon;

            string tip = "Claude Limits";
            if (!SignedIn) tip += ": not signed in";
            else if (Rows.Count > 0)
            {
                tip += ": " + string.Join(" · ", Rows.Take(2).Select(r => (r.Title == "Current session" ? "session " : r.Title == "This week" ? "week " : "") + (int)Math.Round(r.Pct) + "%"));
            }
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            if (tray.Text != tip) tray.Text = tip;
            popup.Changed();
        }

        void TogglePopup()
        {
            // Clicking the tray icon while the pop-up is open has just closed it; don't reopen.
            if (popup.Visible || (DateTime.UtcNow - popup.HiddenAt).TotalMilliseconds < 400) { popup.Hide(); return; }
            Refresh();
            popup.ShowAtTray();
        }

        public void OpenPage()
        {
            popup.Hide();
            try
            {
                if (web.CoreWebView2 != null && OnClaude(web.CoreWebView2.Source) && !new Uri(web.CoreWebView2.Source).AbsolutePath.StartsWith("/login"))
                    web.CoreWebView2.Navigate(UsageUrl);
            }
            catch (Exception ex) { Log("open page: " + ex.Message); }
            signIn.Show();
            if (signIn.WindowState == FormWindowState.Minimized) signIn.WindowState = FormWindowState.Normal;
            signIn.Activate();
        }

        public void Quit()
        {
            tray.Visible = false;
            Application.Exit();
        }

        public static void Log(string msg)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(Path.Combine(DataDir, "ClaudeLimits.log"), DateTime.Now.ToString("u") + " " + msg + Environment.NewLine);
            }
            catch { }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var mutex = new System.Threading.Mutex(true, "ClaudeLimits.SingleInstance", out first))
            {
                if (!first) return;
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new App());
            }
        }
    }
}
