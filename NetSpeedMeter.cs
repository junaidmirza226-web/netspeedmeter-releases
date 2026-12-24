using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Test")]
[assembly: AssemblyTitle("NetSpeedMeter")]
[assembly: AssemblyDescription("Lightweight Windows real-time internet speed monitor for taskbar & tray")]
[assembly: AssemblyProduct("NetSpeedMeter")]
[assembly: AssemblyCompany("Open Source")]
[assembly: AssemblyCopyright("Copyright (c) 2026 NetSpeedMeter Contributors (MIT License)")]
[assembly: AssemblyVersion("1.2.1.0")]
[assembly: AssemblyFileVersion("1.2.1.0")]

namespace NetSpeedMeter
{
    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Color.FromArgb(241, 245, 249) : Color.FromArgb(148, 163, 184);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(e.ImageRectangle.Left + 2, e.ImageRectangle.Top + 2,
                e.ImageRectangle.Width - 4, e.ImageRectangle.Height - 4);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(56, 189, 248)))
            {
                g.FillEllipse(b, r.Left + 3, r.Top + 3, Math.Max(4, r.Width - 6), Math.Max(4, r.Height - 6));
            }
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(24, 27, 34);
        private static readonly Color Border = Color.FromArgb(55, 62, 78);
        private static readonly Color Hover = Color.FromArgb(42, 48, 62);

        public override Color ToolStripDropDownBackground { get { return Bg; } }
        public override Color ImageMarginGradientBegin { get { return Bg; } }
        public override Color ImageMarginGradientMiddle { get { return Bg; } }
        public override Color ImageMarginGradientEnd { get { return Bg; } }
        public override Color MenuBorder { get { return Border; } }
        public override Color MenuItemBorder { get { return Color.FromArgb(56, 189, 248); } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color SeparatorDark { get { return Border; } }
        public override Color SeparatorLight { get { return Bg; } }
    }

    public class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        private NotifyIcon trayIcon;
        private ContextMenuStrip contextMenu;
        private ToolStripMenuItem itemLock;
        private ToolStripMenuItem itemTopMost;
        private ToolStripMenuItem itemAutoStart;
        private ToolStripMenuItem itemShowHide;
        private ToolStripMenuItem itemOpacity;
        private List<ToolStripMenuItem> opacityItems = new List<ToolStripMenuItem>();

        private System.Windows.Forms.Timer timer;
        private int topMostTickCounter = 0;

        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private Dictionary<string, Counters> previous;
        private bool bits, compact, clickThrough;
        private string adapter = "";
        private ToolStripMenuItem itemCompact, itemPass, itemAdapter;

        private void ApplyInteraction()
        {
            // A layered window with WS_EX_TRANSPARENT passes input to the window below.
            Opacity = isLocked && clickThrough ? Math.Min(savedOpacity, 0.99) : savedOpacity;
            UpdateStyles();
        }

        private void SelectAdapter(string id)
        {
            adapter = id;
            previous = ReadCounters();
            clock.Restart();
            ClearGraph();
            SaveSettings();
        }

        private void ClearGraph()
        {
            downSpeed = upSpeed = 0;
            for (int i = 0; i < downHistory.Count; i++)
                downHistory[i] = upHistory[i] = 0;
            Invalidate();
        }

        private void PopulateAdapters(object sender, EventArgs e)
        {
            var items = itemAdapter.DropDownItems;
            while (items.Count > 0)
            {
                var old = items[0];
                items.RemoveAt(0);
                old.Dispose();
            }
            var auto = new ToolStripMenuItem("Automatic", null, (o, args) => SelectAdapter(""));
            auto.Checked = adapter == "";
            items.Add(auto);
            bool found = auto.Checked;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string id = ni.Id;
                    string label = ni.Name.Replace("&", "&&");
                    if (ni.OperationalStatus != OperationalStatus.Up) label += " (offline)";
                    var option = new ToolStripMenuItem(label, null, (o, args) => SelectAdapter(id));
                    option.Checked = id == adapter;
                    found |= option.Checked;
                    items.Add(option);
                }
            }
            catch (NetworkInformationException) { }
            if (!found) items.Add("Selected adapter unavailable").Enabled = false;
        }

        internal struct Counters
        {
            public long Received, Sent;
            public Counters(long received, long sent) { Received = received; Sent = sent; }
        }

        internal static void Rates(Dictionary<string, Counters> before,
            Dictionary<string, Counters> now, double seconds, out double down, out double up)
        {
            down = up = 0;
            if (seconds <= 0 || seconds > 5) return;
            // Only compare consecutive samples from the same adapter.
            foreach (var entry in now)
            {
                Counters old;
                if (!before.TryGetValue(entry.Key, out old)) continue;
                Counters current = entry.Value;
                if (current.Received >= old.Received) down += (current.Received - old.Received) / seconds;
                if (current.Sent >= old.Sent) up += (current.Sent - old.Sent) / seconds;
            }
        }
        private ToolStripMenuItem itemBits;

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(value && isOverlayVisible);
        }

        private double downSpeed = 0;
        private double upSpeed = 0;

        private const int HistoryCount = 24;
        private List<double> downHistory = new List<double>();
        private List<double> upHistory = new List<double>();

        private bool isLocked = false;
        private bool isOverlayVisible = true;
        private bool isAlwaysOnTop = true;
        private double savedOpacity = 0.94;
        private bool allowRealExit = false;

        private float dpiScale = 1.0f;
        private string configPath;

        public MainForm()
        {
            using (Graphics g = this.CreateGraphics())
            {
                dpiScale = Math.Max(1.0f, g.DpiX / 96.0f);
            }

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.DoubleBuffered = true;
            this.BackColor = Color.FromArgb(18, 20, 26);
            this.StartPosition = FormStartPosition.Manual;
            this.Cursor = Cursors.SizeAll;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            UpdateStyles();

            InitConfigPath();

            for (int i = 0; i < HistoryCount; i++)
            {
                downHistory.Add(0);
                upHistory.Add(0);
            }

            SetupContextMenu();
            SetupTrayIcon();
            LoadSettings();
            SyncMenuStates();
            SaveSettings();

            previous = ReadCounters();
            clock.Start();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = 500;
            timer.Tick += Timer_Tick;
            timer.Start();

            this.MouseDown += MainForm_MouseDown;
            this.FormClosing += MainForm_FormClosing;
        }

        private int S(int px)
        {
            return (int)Math.Round(px * dpiScale);
        }

        private void InitConfigPath()
        {
            string localConfig = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
            try
            {
                using (File.Open(localConfig, FileMode.OpenOrCreate, FileAccess.Write)) { }
                configPath = localConfig;
            }
            catch
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string configDir = Path.Combine(appData, "NetSpeedMeter");
                if (!Directory.Exists(configDir))
                {
                    try { Directory.CreateDirectory(configDir); } catch { }
                }
                configPath = Path.Combine(configDir, "settings.ini");
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW (hide from Alt+Tab)
                if (isLocked && clickThrough) cp.ExStyle |= 0x20;
                return cp;
            }
        }

        private void SetupContextMenu()
        {
            contextMenu = new ContextMenuStrip();
            contextMenu.Renderer = new DarkMenuRenderer();
            contextMenu.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            contextMenu.ShowCheckMargin = true;
            contextMenu.ShowImageMargin = false;

            ToolStripMenuItem titleItem = new ToolStripMenuItem("NetSpeedMeter");
            titleItem.Enabled = false;
            titleItem.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            contextMenu.Items.Add(titleItem);
            contextMenu.Items.Add(new ToolStripSeparator());

            itemShowHide = new ToolStripMenuItem("Show Floating Meter", null, (s, e) =>
            {
                ToggleOverlayVisibility();
            });
            contextMenu.Items.Add(itemShowHide);

            itemLock = new ToolStripMenuItem("Lock Position", null, (s, e) =>
            {
                isLocked = !isLocked;
                ApplyInteraction();
                this.Cursor = isLocked ? Cursors.Default : Cursors.SizeAll;
                SyncMenuStates();
                SaveSettings();
                this.Invalidate();
            });
            contextMenu.Items.Add(itemLock);
            itemPass = new ToolStripMenuItem("Click through when locked", null, (s, e) =>
            {
                clickThrough = !clickThrough;
                ApplyInteraction();
                SyncMenuStates();
                SaveSettings();
            });
            contextMenu.Items.Add(itemPass);
            itemCompact = new ToolStripMenuItem("Compact mode", null, (s, e) =>
            {
                compact = !compact;
                int right = Right;
                ApplyWindowSizeAndShape();
                Location = ClampToScreens(new Point(right - Width, Top));
                SyncMenuStates();
                SaveSettings();
            });
            contextMenu.Items.Add(itemCompact);
            itemAdapter = new ToolStripMenuItem("Network adapter");
            // WinForms needs a child before it offers to open a submenu.
            itemAdapter.DropDownItems.Add("Automatic");
            itemAdapter.DropDownOpening += PopulateAdapters;
            contextMenu.Items.Add(itemAdapter);

            itemTopMost = new ToolStripMenuItem("Always On Top", null, (s, e) =>
            {
                isAlwaysOnTop = !isAlwaysOnTop;
                this.TopMost = isAlwaysOnTop;
                if (isAlwaysOnTop)
                {
                    ForceTopMost();
                }
                SyncMenuStates();
                SaveSettings();
            });
            contextMenu.Items.Add(itemTopMost);

            itemBits = new ToolStripMenuItem("Show in bits/s (auto units)", null, (s, e) =>
            {
                bits = !bits;
                SyncMenuStates();
                SaveSettings();
                Invalidate();
            });
            contextMenu.Items.Add(itemBits);
            itemOpacity = new ToolStripMenuItem("Opacity");
            double[] levels = new double[] { 1.0, 0.94, 0.85, 0.72, 0.55 };
            string[] labels = new string[] { "100% (Solid)", "94% (Default)", "85%", "72%", "55% (Sheer)" };
            for (int i = 0; i < levels.Length; i++)
            {
                double val = levels[i];
                ToolStripMenuItem opt = new ToolStripMenuItem(labels[i], null, (s, e) =>
                {
                    savedOpacity = val;
                    ApplyInteraction();
                    SyncMenuStates();
                    SaveSettings();
                });
                opt.Tag = val;
                opacityItems.Add(opt);
                itemOpacity.DropDownItems.Add(opt);
            }
            contextMenu.Items.Add(itemOpacity);

            ToolStripMenuItem itemSnapTaskbar = new ToolStripMenuItem("Snap to Taskbar", null, (s, e) =>
            {
                ResetToDefaultPosition();
                if (!isOverlayVisible)
                {
                    ToggleOverlayVisibility();
                }
                SaveSettings();
            });
            contextMenu.Items.Add(itemSnapTaskbar);

            contextMenu.Items.Add(new ToolStripSeparator());

            itemAutoStart = new ToolStripMenuItem("Start with Windows", null, (s, e) =>
            {
                SetAutoStart(!IsAutoStartEnabled());
                SyncMenuStates();
            });
            contextMenu.Items.Add(itemAutoStart);

            contextMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem itemExit = new ToolStripMenuItem("Exit", null, (s, e) =>
            {
                allowRealExit = true;
                Close();
            });
            contextMenu.Items.Add(itemExit);

            this.ContextMenuStrip = contextMenu;
        }

        private void SetupTrayIcon()
        {
            trayIcon = new NotifyIcon();
            trayIcon.Icon = GenerateTrayIcon();
            trayIcon.ContextMenuStrip = contextMenu;
            trayIcon.Text = "NetSpeedMeter - Live";
            trayIcon.Visible = true;
            trayIcon.DoubleClick += (s, e) =>
            {
                if (!isOverlayVisible)
                {
                    ToggleOverlayVisibility();
                }
                else
                {
                    ForceTopMost();
                }
            };
        }

        private void SyncMenuStates()
        {
            itemShowHide.Text = isOverlayVisible ? "Hide Floating Meter" : "Show Floating Meter";
            itemBits.Checked = bits;
            itemCompact.Checked = compact;
            itemPass.Checked = clickThrough;
            if (itemLock != null) itemLock.Checked = isLocked;
            if (itemTopMost != null) itemTopMost.Checked = isAlwaysOnTop;
            if (itemAutoStart != null) itemAutoStart.Checked = IsAutoStartEnabled();
            this.Cursor = isLocked ? Cursors.Default : Cursors.SizeAll;

            foreach (ToolStripMenuItem opt in opacityItems)
            {
                double val = (double)opt.Tag;
                opt.Checked = Math.Abs(savedOpacity - val) < 0.03;
            }
        }

        private Icon GenerateTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(16, 16))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(20, 24, 32)))
                    using (Pen border = new Pen(Color.FromArgb(56, 189, 248), 1.0f))
                    {
                        g.FillRectangle(bg, 0, 0, 15, 15);
                        g.DrawRectangle(border, 0, 0, 15, 15);
                    }

                    using (Font font = new Font("Segoe UI", 7.0f, FontStyle.Bold))
                    using (SolidBrush downBrush = new SolidBrush(Color.FromArgb(56, 189, 248)))
                    using (SolidBrush upBrush = new SolidBrush(Color.FromArgb(244, 114, 182)))
                    {
                        g.DrawString("↓", font, downBrush, -1, 1);
                        g.DrawString("↑", font, upBrush, 7, 1);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);
                return icon;
            }
        }

        private void ToggleOverlayVisibility()
        {
            isOverlayVisible = !isOverlayVisible;
            if (isOverlayVisible)
            {
                this.Show();
                this.WindowState = FormWindowState.Normal;
                if (isAlwaysOnTop) ForceTopMost();
            }
            else
            {
                this.Hide();
            }
            SyncMenuStates();
            SaveSettings();
        }

        private void ForceTopMost()
        {
            if (this.IsHandleCreated && isOverlayVisible && isAlwaysOnTop)
            {
                SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }

        private void ApplyWindowSizeAndShape()
        {
            // DPI-scaled generous width so numbers never clip or overlap
            int w = S(compact ? 108 : 292);
            int h = S(34);
            this.Size = new Size(w, h);

            int rad = S(9);
            IntPtr rgn = CreateRoundRectRgn(0, 0, this.Width + 1, this.Height + 1, rad, rad);
            if (rgn != IntPtr.Zero)
            {
                this.Region = Region.FromHrgn(rgn);
                DeleteObject(rgn);
            }
            this.Invalidate();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }

        private int TaskbarX(Rectangle screen)
        {
            // Explorer's notification area can grow as tray icons appear.
            int edge = screen.Right - S(240);
            var taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar != IntPtr.Zero)
            {
                var tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
                NativeRect rect;
                if (tray != IntPtr.Zero && GetWindowRect(tray, out rect) &&
                    rect.Left > screen.Left + Width && rect.Left < screen.Right)
                    edge = rect.Left - S(8);
            }
            return edge - Width;
        }

        private void ResetToDefaultPosition()
        {
            Rectangle screen = Screen.PrimaryScreen.Bounds;
            Rectangle work = Screen.PrimaryScreen.WorkingArea;

            int bottomBar = screen.Bottom - work.Bottom;
            int topBar = work.Top - screen.Top;
            int leftBar = work.Left - screen.Left;
            int rightBar = screen.Right - work.Right;

            int x, y;
            if (bottomBar >= Height)
            {
                x = TaskbarX(screen);
                y = work.Bottom + (bottomBar - this.Height) / 2;
            }
            else if (topBar >= Height)
            {
                x = TaskbarX(screen);
                y = screen.Top + (topBar - this.Height) / 2;
            }
            else if (rightBar >= S(24))
            {
                x = work.Right - this.Width - S(8);
                y = work.Bottom - this.Height - S(12);
            }
            else if (leftBar >= S(24))
            {
                x = work.Left + S(8);
                y = work.Bottom - this.Height - S(12);
            }
            else
            {
                // Auto-hide or no taskbar detected
                x = work.Right - this.Width - S(12);
                y = work.Bottom - this.Height - S(8);
            }
            this.Location = ClampToScreens(new Point(x, y));
        }

        private Point ClampToScreens(Point pt)
        {
            foreach (Screen s in Screen.AllScreens)
            {
                Rectangle b = s.Bounds;
                if (b.Contains(pt.X + this.Width / 2, pt.Y + this.Height / 2))
                {
                    int cx = Math.Max(b.Left, Math.Min(b.Right - this.Width, pt.X));
                    int cy = Math.Max(b.Top, Math.Min(b.Bottom - this.Height, pt.Y));
                    return new Point(cx, cy);
                }
            }
            Rectangle pb = Screen.PrimaryScreen.Bounds;
            return new Point(
                Math.Max(pb.Left, Math.Min(pb.Right - this.Width, pt.X)),
                Math.Max(pb.Top, Math.Min(pb.Bottom - this.Height, pt.Y))
            );
        }

        private void MainForm_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !isLocked)
            {
                ReleaseCapture();
                SendMessage(this.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                this.Location = ClampToScreens(this.Location);
                SaveSettings();
                if (isAlwaysOnTop) ForceTopMost();
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // WM_POWERBROADCAST: resume from standby, including short sleeps.
            if (m.Msg == 0x218 && (m.WParam.ToInt32() == 18 || m.WParam.ToInt32() == 7) && previous != null)
            {
                previous.Clear();
                ClearGraph();
                clock.Restart();
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (clock.ElapsedMilliseconds < 100) return;
            var current = ReadCounters();
            double seconds = clock.Elapsed.TotalSeconds;
            clock.Restart();
            if (seconds > 5) ClearGraph();
            Rates(previous, current, seconds, out downSpeed, out upSpeed);
            previous = current;

            downHistory.Add(downSpeed);
            if (downHistory.Count > HistoryCount) downHistory.RemoveAt(0);
            upHistory.Add(upSpeed);
            if (upHistory.Count > HistoryCount) upHistory.RemoveAt(0);

            if (trayIcon != null)
            {
                string tip = string.Format("NetSpeedMeter\n↓ {0}  ↑ {1}", FormatSpeed(downSpeed), FormatSpeed(upSpeed));
                if (tip.Length >= 64) tip = tip.Substring(0, 63);
                try { if (trayIcon.Text != tip) trayIcon.Text = tip; } catch { }
            }

            // Re-assert topmost periodically so it stays permanently visible over taskbar
            topMostTickCounter++;
            if (isOverlayVisible && topMostTickCounter >= 4 && !contextMenu.Visible)
            {
                topMostTickCounter = 0;
                Point safe = ClampToScreens(Location);
                if (safe != Location) Location = safe;
                ForceTopMost();
            }

            if (isOverlayVisible)
            {
                this.Invalidate();
            }
        }

        private Dictionary<string, Counters> ReadCounters()
        {
            var physical = new Dictionary<string, Counters>();
            var all = new Dictionary<string, Counters>();

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface ni in interfaces)
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        (adapter == "" ? ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel : ni.Id != adapter))
                    {
                        continue;
                    }

                    try
                    {
                        IPInterfaceStatistics stats = ni.GetIPStatistics();
                        all[ni.Id] = new Counters(stats.BytesReceived, stats.BytesSent);

                        string desc = (ni.Description ?? "").ToLowerInvariant();
                        string name = (ni.Name ?? "").ToLowerInvariant();
                        bool isVirtual = ni.NetworkInterfaceType == NetworkInterfaceType.Ppp ||
                                         desc.Contains("vpn") || desc.Contains("wintun") ||
                                         desc.Contains("wireguard") || desc.Contains("tap-windows") ||
                                         desc.Contains("tailscale") || desc.Contains("virtual") || desc.Contains("vmware") ||
                                         desc.Contains("hyper-v") || desc.Contains("vethernet") ||
                                         desc.Contains("loopback") || name.Contains("vethernet");
                        if (!isVirtual)
                        {
                            physical[ni.Id] = all[ni.Id];
                        }
                    }
                    catch { }
                }

                return physical.Count == 0 ? all : physical;
            }
            catch (NetworkInformationException) { return new Dictionary<string, Counters>(); }
        }

        private string FormatSpeed(double bytesPerSec)
        {
            if (bits)
            {
                if (bytesPerSec < 125000)
                {
                    double kbps = bytesPerSec / 125.0;
                    if (kbps > 0 && kbps < 0.1) return "<0.1 Kbps";
                    return kbps.ToString(kbps < 100 ? "0.#" : "0") + " Kbps";
                }
                double mbps = bytesPerSec / 125000.0;
                if (mbps >= 1000) return (mbps / 1000).ToString("0.##") + " Gbps";
                return mbps.ToString(mbps < 10 ? "0.##" : "0.#") + " Mbps";
            }
            if (bytesPerSec < 1024.0)
            {
                return string.Format("{0:0} B/s", bytesPerSec);
            }
            if (bytesPerSec < 1024.0 * 1024.0)
            {
                double kb = bytesPerSec / 1024.0;
                return (kb >= 100.0) ? string.Format("{0:0} KB/s", kb) : string.Format("{0:0.0} KB/s", kb);
            }
            if (bytesPerSec < 1024.0 * 1024.0 * 1024.0)
            {
                double mb = bytesPerSec / (1024.0 * 1024.0);
                return (mb >= 100.0) ? string.Format("{0:0} MB/s", mb) : string.Format("{0:0.0} MB/s", mb);
            }
            return string.Format("{0:0.00} GB/s", bytesPerSec / (1024.0 * 1024.0 * 1024.0));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!isOverlayVisible) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = this.Width;
            int h = this.Height;

            // Background pill
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(20, 23, 30)))
            {
                g.FillRectangle(bg, 0, 0, w, h);
            }
            // Crisp border
            using (Pen border = new Pen(isLocked ? Color.FromArgb(71, 85, 105) : Color.FromArgb(56, 66, 86), 1f))
            {
                g.DrawRectangle(border, 0, 0, w - 1, h - 1);
            }

            if (compact)
            {
                using (var font = new Font("Segoe UI", S(12), FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    DrawCompactRow(g, font, 0, "↓", Color.FromArgb(56, 189, 248), downSpeed);
                    DrawCompactRow(g, font, h / 2, "↑", Color.FromArgb(244, 114, 182), upSpeed);
                }
                return;
            }

            // Left drag grip dots (6 dots)
            Color gripColor = isLocked ? Color.FromArgb(90, 100, 118) : Color.FromArgb(120, 134, 158);
            using (SolidBrush gripBrush = new SolidBrush(gripColor))
            {
                int gx = S(8);
                int dot = Math.Max(2, S(2));
                int gapY = S(6);
                int startY = (h - (gapY * 2 + dot)) / 2;
                for (int r = 0; r < 3; r++)
                {
                    g.FillEllipse(gripBrush, gx, startY + r * gapY, dot, dot);
                    g.FillEllipse(gripBrush, gx + S(5), startY + r * gapY, dot, dot);
                }
            }

            string downStr = FormatSpeed(downSpeed);
            string upStr = FormatSpeed(upSpeed);

            int textX = S(22);
            int midSepX = S(124);
            int upX = S(130);
            int graphW = S(52);
            int graphX = w - graphW - S(8);
            int graphH = h - S(12);
            int graphY = S(6);

            using (Font fontArrow = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (Font fontText = new Font("Segoe UI", 9.0f, FontStyle.Bold))
            using (SolidBrush downBrush = new SolidBrush(Color.FromArgb(56, 189, 248)))
            using (SolidBrush upBrush = new SolidBrush(Color.FromArgb(244, 114, 182)))
            using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (Pen sepPen = new Pen(Color.FromArgb(46, 54, 70), 1f))
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                // Download section
                g.DrawString("↓", fontArrow, downBrush, new RectangleF(textX, 0, S(16), h), sf);
                g.DrawString(downStr, fontText, textBrush, new RectangleF(textX + S(14), 0, midSepX - textX - S(16), h), sf);

                // Subtle divider
                g.DrawLine(sepPen, midSepX, S(8), midSepX, h - S(8));

                // Upload section
                g.DrawString("↑", fontArrow, upBrush, new RectangleF(upX, 0, S(16), h), sf);
                g.DrawString(upStr, fontText, textBrush, new RectangleF(upX + S(14), 0, graphX - upX - S(18), h), sf);
            }

            // Live moving sparkline graph
            using (SolidBrush gBg = new SolidBrush(Color.FromArgb(13, 15, 20)))
            {
                g.FillRectangle(gBg, graphX, graphY, graphW, graphH);
            }
            using (Pen gBorder = new Pen(Color.FromArgb(44, 50, 66), 1f))
            {
                g.DrawRectangle(gBorder, graphX, graphY, graphW, graphH);
            }

            double maxSpeed = 20480;
            for (int i = 0; i < downHistory.Count; i++)
            {
                if (downHistory[i] > maxSpeed) maxSpeed = downHistory[i];
                if (upHistory[i] > maxSpeed) maxSpeed = upHistory[i];
            }

            DrawWave(g, downHistory, maxSpeed, graphX, graphY, graphW, graphH, Color.FromArgb(56, 189, 248), true);
            DrawWave(g, upHistory, maxSpeed, graphX, graphY, graphW, graphH, Color.FromArgb(244, 114, 182), false);
        }

        private void DrawCompactRow(Graphics g, Font font, int y, string arrow, Color color, double speed)
        {
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, arrow, font, new Rectangle(S(7), y, S(15), Height / 2), color, flags);
            TextRenderer.DrawText(g, FormatSpeed(speed), font,
                new Rectangle(S(22), y, Width - S(30), Height / 2), Color.White, flags | TextFormatFlags.Right);
        }

        private void DrawWave(Graphics g, List<double> data, double maxSpeed, int gx, int gy, int gw, int gh, Color color, bool fillArea)
        {
            if (data.Count < 2) return;
            PointF[] pts = new PointF[data.Count];
            float step = (float)(gw - 2) / (HistoryCount - 1);
            for (int i = 0; i < data.Count; i++)
            {
                float px = gx + 1 + i * step;
                float ratio = (float)(data[i] / maxSpeed);
                if (ratio > 1f) ratio = 1f;
                float py = gy + gh - 2 - ratio * (gh - 4);
                pts[i] = new PointF(px, py);
            }

            if (fillArea)
            {
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddLine(gx + 1, gy + gh - 1, pts[0].X, pts[0].Y);
                    path.AddLines(pts);
                    path.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, gx + gw - 1, gy + gh - 1);
                    path.CloseFigure();
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(45, color.R, color.G, color.B)))
                    {
                        g.FillPath(fill, path);
                    }
                }
            }

            using (Pen pen = new Pen(color, 1.4f))
            {
                g.DrawLines(pen, pts);
            }
        }

        private void LoadSettings()
        {
            int x = int.MinValue, y = int.MinValue;
            double op = 0.94;
            bool locked = false;
            bool top = true;
            bool showOverlay = true;

            try
            {
                if (File.Exists(configPath))
                {
                    string[] lines = File.ReadAllLines(configPath);
                    foreach (string rawLine in lines)
                    {
                        string line = rawLine.Trim();
                        if (line.StartsWith("X=")) int.TryParse(line.Substring(2), out x);
                        if (line.StartsWith("Y=")) int.TryParse(line.Substring(2), out y);
                        if (line.StartsWith("Opacity="))
                            double.TryParse(line.Substring(8), NumberStyles.Float, CultureInfo.InvariantCulture, out op);
                        if (line.StartsWith("Compact=")) bool.TryParse(line.Substring(8), out compact);
                        if (line.StartsWith("Pass=")) bool.TryParse(line.Substring(5), out clickThrough);
                        if (line.StartsWith("Adapter=")) adapter = line.Substring(8);
                        if (line.StartsWith("Bits=")) bool.TryParse(line.Substring(5), out bits);
                        if (line.StartsWith("Locked=")) bool.TryParse(line.Substring(7), out locked);
                        if (line.StartsWith("TopMost=")) bool.TryParse(line.Substring(8), out top);
                        if (line.StartsWith("ShowOverlay=")) bool.TryParse(line.Substring(12), out showOverlay);
                    }
                }
            }
            catch { }

            isLocked = locked;
            isAlwaysOnTop = top;
            this.TopMost = top;
            isOverlayVisible = showOverlay;
            savedOpacity = (op >= 0.3 && op <= 1.0) ? op : 0.94;
            ApplyInteraction();
            ApplyWindowSizeAndShape();

            if (x != int.MinValue && y != int.MinValue)
            {
                Point pt = new Point(x, y);
                bool onScreen = false;
                foreach (Screen s in Screen.AllScreens)
                {
                    if (s.Bounds.Contains(pt.X + 20, pt.Y + 10))
                    {
                        onScreen = true;
                        break;
                    }
                }
                if (onScreen)
                {
                    this.Location = ClampToScreens(pt);
                    return;
                }
            }
            ResetToDefaultPosition();
        }

        private void SaveSettings()
        {
            try
            {
                using (StreamWriter sw = new StreamWriter(configPath, false))
                {
                    sw.WriteLine("X=" + this.Location.X);
                    sw.WriteLine("Y=" + this.Location.Y);
                    sw.WriteLine("Opacity=" + savedOpacity.ToString("0.00", CultureInfo.InvariantCulture));
                    sw.WriteLine("Bits=" + bits);
                    sw.WriteLine("Compact=" + compact);
                    sw.WriteLine("Pass=" + clickThrough);
                    sw.WriteLine("Adapter=" + adapter);
                    sw.WriteLine("Locked=" + isLocked);
                    sw.WriteLine("TopMost=" + isAlwaysOnTop);
                    sw.WriteLine("ShowOverlay=" + isOverlayVisible);
                }
            }
            catch { }
        }

        private bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    return key != null && key.GetValue("NetSpeedMeter") != null;
                }
            }
            catch { }
            return false;
        }

        private void SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null)
                    {
                        if (enable)
                            key.SetValue("NetSpeedMeter", "\"" + Application.ExecutablePath + "\"");
                        else
                            key.DeleteValue("NetSpeedMeter", false);
                    }
                }
            }
            catch { }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!allowRealExit && e.CloseReason == CloseReason.UserClosing)
            {
                // Never accidentally close; stay alive unless user explicitly clicks Exit
                e.Cancel = true;
                return;
            }
            timer.Dispose();
            SaveSettings();
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
            }
        }

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "NetSpeedMeter_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    return; // Already running in the background
                }

                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }
    }
}
