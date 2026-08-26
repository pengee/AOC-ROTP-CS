// Port of launcher_main.cpp — Win32 dark-theme launcher GUI.
// Layout & palette match the C++ original pixel-for-pixel (540×540 client area).
//
// Section layout:
//   [  0 –  64]  Header strip  – title + red underline
//   [ 64 – 178]  Banner        – big title + subtitle
//   [178 – 248]  Version bar   – ORIGINAL | PROD | PTR tab buttons
//   [248 – 416]  Form          – username/password, login/register, feedback
//   [416 – 462]  Status bar    – selected executable + existence check
//   [462 – 540]  Bottom bar    – LAUNCH GAME button + version label

using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace Aoc.Launcher.Gui
{
    public sealed class MainForm : Form
    {
        // ── Palette ──────────────────────────────────────────────────────────────
        static readonly Color kBg       = Color.FromArgb(10, 10, 18);
        static readonly Color kHeader   = Color.FromArgb(16, 16, 30);
        static readonly Color kVerBar   = Color.FromArgb(13, 13, 24);
        static readonly Color kStatus   = Color.FromArgb(20, 20, 36);
        static readonly Color kBottom   = Color.FromArgb(14, 14, 26);
        static readonly Color kSep      = Color.FromArgb(38, 38, 60);
        static readonly Color kAccent   = Color.FromArgb(190, 28, 28);
        static readonly Color kAccentHv = Color.FromArgb(220, 50, 50);
        static readonly Color kAccentPs = Color.FromArgb(155, 18, 18);
        static readonly Color kAccentDs = Color.FromArgb(60, 18, 18);
        static readonly Color kBtnDark  = Color.FromArgb(28, 28, 46);
        static readonly Color kBtnDkHv  = Color.FromArgb(44, 44, 68);
        static readonly Color kTabSel   = Color.FromArgb(24, 8, 8);
        static readonly Color kField    = Color.FromArgb(22, 22, 38);
        static readonly Color kTxtWht   = Color.FromArgb(240, 240, 255);
        static readonly Color kTxtSub   = Color.FromArgb(155, 155, 180);
        static readonly Color kTxtDim   = Color.FromArgb(85, 85, 108);
        static readonly Color kTxtOk    = Color.FromArgb(110, 220, 140);
        static readonly Color kTxtErr   = Color.FromArgb(235, 90, 90);

        // ── Layout constants ─────────────────────────────────────────────────────
        const int kW = 540, kH = 540;
        const int kHeaderY = 0,   kHeaderH = 64;
        const int kBannerY = 64,  kBannerH = 114;
        const int kVerY    = 178, kVerH    = 70;
        const int kFormY   = 248, kFormH   = 168;
        const int kStatY   = 416, kStatH   = 46;
        const int kBotY    = 462, kBotH    = 78;
        const int kFldX = 128, kFldW = 294, kFldH = 28, kFldGap = 14;
        const int kF1Y  = kFormY + 14;
        const int kF2Y  = kF1Y + kFldH + kFldGap;
        const int kBtnY = kF2Y + kFldH + 20;
        const int kBtnW = (kFldW - 12) / 2;
        const int kBtnH = 36;
        const int kTabW = kW / 3;

        // ── State ────────────────────────────────────────────────────────────────
        bool _loggedIn;
        string _username = "";
        string _feedback = "";
        bool _feedbackErr;
        int _selVer;      // 0=original, 1=prod, 2=ptr
        int _hoverTab = -1;
        bool _hoverLogin, _hoverReg, _hoverLaunch;
        bool _authBusy;
        bool _launching;

        readonly LauncherConfig _config = new();
        readonly GameLauncher _launcher;
        readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };

        // Game version info (matches C++ kVersions array)
        static readonly (string label, string sublabel, string key, string fallback)[] kVersions =
        {
            ("ORIGINAL", "Retail Steam build",
                "original",
                @"C:\Ashes of Creation\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe"),
            ("PROD", "Pre-Steam / Alpha build",
                "prod",
                @"E:\AshesOfCreation\PROD\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe"),
            ("PTR", "Public Test Realm",
                "ptr",
                @"E:\AshesOfCreation\PTR\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe"),
        };

        // Controls
        TextBox _txtUser = null!;
        TextBox _txtPass = null!;

        public MainForm()
        {
            _launcher = new GameLauncher(_config);

            Text = "Ashes of Creation — Emulator Launcher";
            ClientSize = new Size(kW, kH);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = kBg;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.DoubleBuffer |
                     ControlStyles.Opaque, true);

            // Username
            _txtUser = new TextBox
            {
                Location = new Point(kFldX, kF1Y),
                Size = new Size(kFldW, kFldH),
                BackColor = kField,
                ForeColor = kTxtWht,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 11f),
                MaxLength = 64,
            };

            // Password
            _txtPass = new TextBox
            {
                Location = new Point(kFldX, kF2Y),
                Size = new Size(kFldW, kFldH),
                BackColor = kField,
                ForeColor = kTxtWht,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 11f),
                UseSystemPasswordChar = true,
                MaxLength = 128,
            };

            Controls.AddRange(new Control[] { _txtUser, _txtPass });

            Paint += OnPaint;
            MouseMove += OnMouseMove;
            MouseLeave += OnMouseLeave;
            MouseClick += OnMouseClick;
            KeyDown += OnKeyDown;
        }

        // ── Painting ─────────────────────────────────────────────────────────────
        void OnPaint(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Header
            DrawRect(g, 0, kHeaderY, kW, kHeaderH, kHeader);
            DrawRect(g, 0, kHeaderY + kHeaderH - 2, kW, 2, kAccent);
            DrawText(g, "ASHES OF CREATION  \u00b7  EMULATOR",
                20, kHeaderY, kW - 40, kHeaderH,
                new Font("Segoe UI", 14f, FontStyle.Bold), kTxtWht,
                ContentAlignment.MiddleLeft);

            // Banner
            DrawRect(g, 0, kBannerY, kW, kBannerH, kBg);
            DrawText(g, "ASHES OF CREATION",
                0, kBannerY + 10, kW, 60,
                new Font("Segoe UI", 36f, FontStyle.Bold), kTxtWht,
                ContentAlignment.MiddleCenter);
            DrawText(g, "Emulator Build  \u00b7  Pre-Alpha  \u00b7  v 0.1.0",
                0, kBannerY + 76, kW, 28,
                new Font("Segoe UI", 10f), kTxtSub,
                ContentAlignment.MiddleCenter);

            // Version bar
            DrawVersionBar(g);

            // Form background
            DrawRect(g, 0, kFormY, kW, kFormH, kBg);

            if (!_loggedIn)
            {
                DrawText(g, "Username",
                    kFldX - 120, kF1Y, 112, kFldH,
                    new Font("Segoe UI", 10f), kTxtSub,
                    ContentAlignment.MiddleRight);
                DrawText(g, "Password",
                    kFldX - 120, kF2Y, 112, kFldH,
                    new Font("Segoe UI", 10f), kTxtSub,
                    ContentAlignment.MiddleRight);
            }
            else
            {
                DrawText(g, "Logged in as  " + _username,
                    0, kFormY + 26, kW, 36,
                    new Font("Segoe UI", 14f, FontStyle.Bold), kTxtWht,
                    ContentAlignment.MiddleCenter);
            }

            // Feedback
            if (!string.IsNullOrEmpty(_feedback))
            {
                int fbY = _loggedIn ? kFormY + 78 : kFormY + kFormH - 34;
                DrawText(g, _feedback,
                    20, fbY, kW - 40, 26,
                    new Font("Segoe UI", 10f), _feedbackErr ? kTxtErr : kTxtOk,
                    ContentAlignment.MiddleCenter);
            }

            // Buttons
            if (!_loggedIn)
            {
                DrawButton(g, kFldX, kBtnY, kBtnW, kBtnH, "Login",
                    _hoverLogin && !_authBusy, false, !_authBusy,
                    kAccent, kAccentHv, kAccentPs, kAccentDs);
                DrawButton(g, kFldX + kBtnW + 12, kBtnY, kBtnW, kBtnH, "Register",
                    _hoverReg && !_authBusy, false, !_authBusy,
                    kBtnDark, kBtnDkHv, kBtnDark, kBtnDark);
            }

            // Status bar
            DrawRect(g, 0, kStatY, kW, kStatH, kStatus);
            DrawRect(g, 0, kStatY, kW, 1, kSep);
            string exePath = SelectedExe;
            bool exeOk = !string.IsNullOrEmpty(exePath) && File.Exists(exePath);
            string statMsg = exeOk
                ? "\u2713  " + exePath
                : "\u26a0  Not found: " + exePath;
            DrawText(g, statMsg,
                12, kStatY, kW - 24, kStatH,
                new Font("Segoe UI", 10f), exeOk ? kTxtSub : kTxtErr,
                ContentAlignment.MiddleLeft);

            // Bottom bar
            DrawRect(g, 0, kBotY, kW, kBotH, kBottom);
            DrawRect(g, 0, kBotY, kW, 1, kSep);
            DrawText(g, "v 0.1.0",
                16, kBotY, 120, kBotH,
                new Font("Segoe UI", 10f), kTxtDim,
                ContentAlignment.MiddleLeft);

            // Launch button
            bool canLaunch = _loggedIn && exeOk && !_launching;
            DrawButton(g, (kW - 280) / 2, kBotY + (kBotH - 42) / 2, 280, 42,
                "LAUNCH GAME",
                _hoverLaunch && canLaunch, false, canLaunch,
                kAccent, kAccentHv, kAccentPs, kAccentDs);
        }

        void DrawVersionBar(Graphics g)
        {
            DrawRect(g, 0, kVerY, kW, kVerH, kVerBar);
            DrawRect(g, 0, kVerY, kW, 1, kSep);
            DrawRect(g, 0, kVerY + kVerH - 1, kW, 1, kSep);

            for (int i = 0; i < 3; ++i)
            {
                int tx = i * kTabW;
                bool sel = _selVer == i;
                bool hov = _hoverTab == i;

                Color bg = sel ? kTabSel : hov ? kBtnDkHv : kVerBar;
                DrawRect(g, tx, kVerY, kTabW, kVerH, bg);

                if (i > 0)
                    DrawRect(g, tx, kVerY + 8, 1, kVerH - 16, kSep);

                if (sel)
                    DrawRect(g, tx + 1, kVerY + kVerH - 3, kTabW - 2, 3, kAccent);

                Color lblCol = sel ? kTxtWht : hov ? kTxtSub : kTxtDim;
                DrawText(g, kVersions[i].label,
                    tx, kVerY + 6, kTabW, 28,
                    new Font("Segoe UI", 12f, FontStyle.Bold), lblCol,
                    ContentAlignment.MiddleCenter);
                DrawText(g, kVersions[i].sublabel,
                    tx + 4, kVerY + 34, kTabW - 8, 22,
                    new Font("Segoe UI", 9f), sel ? kTxtSub : kTxtDim,
                    ContentAlignment.MiddleCenter);

                // Availability dot
                bool avail = File.Exists(SelectedExeForVersion(i));
                Color dotC = avail ? Color.FromArgb(46, 204, 113) : Color.FromArgb(180, 60, 60);
                using var br = new SolidBrush(dotC);
                int cx = tx + kTabW - 14, cy = kVerY + 14;
                g.FillEllipse(br, cx - 5, cy - 5, 10, 10);
            }
        }

        // ── Drawing helpers ──────────────────────────────────────────────────────
        static void DrawRect(Graphics g, int x, int y, int w, int h, Color c)
        {
            using var br = new SolidBrush(c);
            g.FillRectangle(br, x, y, w, h);
        }

        static void DrawText(Graphics g, string text, int x, int y, int w, int h, Font f, Color c, ContentAlignment align)
        {
            using var br = new SolidBrush(c);
            var fmt = new StringFormat
            {
                Alignment = align switch
                {
                    ContentAlignment.MiddleLeft   => StringAlignment.Near,
                    ContentAlignment.MiddleCenter => StringAlignment.Center,
                    ContentAlignment.MiddleRight  => StringAlignment.Far,
                    _ => StringAlignment.Center,
                },
                LineAlignment = StringAlignment.Center,
            };
            g.DrawString(text, f, br, new RectangleF(x, y, w, h), fmt);
        }

        static void DrawButton(Graphics g, int x, int y, int w, int h, string text,
            bool hover, bool pressed, bool enabled,
            Color baseC, Color hvC, Color psC, Color dsC)
        {
            Color bg = !enabled ? dsC : pressed ? psC : hover ? hvC : baseC;
            using var br = new SolidBrush(bg);
            g.FillRectangle(br, x, y, w, h);

            Color txtCol = enabled ? kTxtWht : kTxtDim;
            using var tb = new SolidBrush(txtCol);
            var fmt = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            g.DrawString(text, new Font("Segoe UI", 11f, FontStyle.Bold), tb,
                new RectangleF(x, y, w, h), fmt);
        }

        // ── Input handling ───────────────────────────────────────────────────────
        string SelectedExe => SelectedExeForVersion(_selVer);
        string SelectedExeForVersion(int ver)
        {
            var v = kVersions[ver];
            return _config.GameExecutables.GetValueOrDefault(v.key, v.fallback);
        }

        void OnMouseMove(object? sender, MouseEventArgs e)
        {
            var pt = e.Location;
            // Buttons hover
            bool wantLogin  = !_loggedIn && !_authBusy && PtInRect(kFldX, kBtnY, kBtnW, kBtnH, pt);
            bool wantReg    = !_loggedIn && !_authBusy && PtInRect(kFldX + kBtnW + 12, kBtnY, kBtnW, kBtnH, pt);
            bool wantLaunch = PtInRect((kW - 280) / 2, kBotY + (kBotH - 42) / 2, 280, 42, pt);

            if (wantLogin != _hoverLogin || wantReg != _hoverReg || wantLaunch != _hoverLaunch)
            {
                _hoverLogin = wantLogin;
                _hoverReg = wantReg;
                _hoverLaunch = wantLaunch;
                Invalidate();
            }

            // Version tab hover
            int ht = PtInRect(0, kVerY, kW, kVerH, pt) ? pt.X / kTabW : -1;
            if (ht != _hoverTab)
            {
                _hoverTab = ht;
                Invalidate(new Rectangle(0, kVerY, kW, kVerH));
            }
        }

        void OnMouseLeave(object? sender, EventArgs e)
        {
            _hoverLogin = _hoverReg = _hoverLaunch = false;
            _hoverTab = -1;
            Invalidate();
        }

        void OnMouseClick(object? sender, MouseEventArgs e)
        {
            var pt = e.Location;

            // Version tab click
            if (PtInRect(0, kVerY, kW, kVerH, pt))
            {
                int tab = pt.X / kTabW;
                if (tab != _selVer)
                {
                    _selVer = tab;
                    Invalidate();
                }
                return;
            }

            // Login button
            if (!_loggedIn && !_authBusy && PtInRect(kFldX, kBtnY, kBtnW, kBtnH, pt))
            {
                DoAuth(false);
                return;
            }

            // Register button
            if (!_loggedIn && !_authBusy && PtInRect(kFldX + kBtnW + 12, kBtnY, kBtnW, kBtnH, pt))
            {
                DoAuth(true);
                return;
            }

            // Launch button
            if (_loggedIn && !_launching && PtInRect((kW - 280) / 2, kBotY + (kBotH - 42) / 2, 280, 42, pt))
            {
                DoLaunch();
                return;
            }
        }

        void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !_loggedIn && !_authBusy)
                DoAuth(false);
        }

        static bool PtInRect(int rx, int ry, int rw, int rh, Point pt) =>
            pt.X >= rx && pt.X < rx + rw && pt.Y >= ry && pt.Y < ry + rh;

        // ── Auth ─────────────────────────────────────────────────────────────────
        async void DoAuth(bool isRegister)
        {
            if (_authBusy) return;
            _authBusy = true;

            string user = _txtUser.Text.Trim();
            string pass = _txtPass.Text;
            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
            {
                _feedback = "Username and password are required.";
                _feedbackErr = true;
                _authBusy = false;
                Invalidate();
                return;
            }

            _feedback = "Contacting auth server\u2026";
            _feedbackErr = false;
            Invalidate();

            try
            {
                var endpoint = isRegister ? _config.RegisterEndpoint : _config.AuthEndpoint;
                var response = await _http.PostAsJsonAsync(endpoint,
                    new { username = user, password = pass });
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<AuthResponse>();
                    if (result?.access_token != null)
                    {
                        _loggedIn = true;
                        _username = user;
                        _feedback = isRegister ? "Registered + signed in as " + user
                            : "Signed in as " + user;
                        _feedbackErr = false;
                    }
                    else
                    {
                        _feedback = "Login failed: no token in response.";
                        _feedbackErr = true;
                    }
                }
                else
                {
                    _feedback = "Login failed (HTTP " + (int)response.StatusCode + ").";
                    _feedbackErr = true;
                }
            }
            catch (Exception ex)
            {
                _feedback = "Cannot reach auth server. Is Aoc.Server running?\n" + ex.Message;
                _feedbackErr = true;
            }

            _authBusy = false;
            Invalidate();
        }

        // ── Launch ───────────────────────────────────────────────────────────────
        async void DoLaunch()
        {
            if (_launching) return;
            _launching = true;
            Invalidate();

            _feedback = "Launching game\u2026";
            _feedbackErr = false;
            Invalidate();

            // Run launcher on a background thread so the UI stays responsive
            // (Process.Start is quick; the game runs as a separate process).
            bool ok = await Task.Run(() =>
            {
                _launcher.SelectedExe = SelectedExe;
                return _launcher.Launch();
            });

            if (ok)
            {
                _feedback = "Game launched.  (" + kVersions[_selVer].label + ")";
                _feedbackErr = false;
            }
            else
            {
                _feedback = "Failed to launch game.";
                _feedbackErr = true;
                _launching = false;
            }

            Invalidate();
        }
    }

    sealed class AuthResponse
    {
        [JsonPropertyName("access_token")]
        public string? access_token { get; set; }
    }
}
