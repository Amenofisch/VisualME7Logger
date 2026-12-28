using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using VisualME7Logger.Dashboard;
using VisualME7Logger.Log;
using VisualME7Logger.Session;

namespace VisualME7Logger
{
    /// <summary>
    /// Dashboard view of the log window. It reads the lines the graph already
    /// receives, so switching views never touches the logger or the graph history.
    /// </summary>
    public partial class Form1
    {
        const double StaleSeconds = 1.5;

        DashboardView dashboard;
        ToolStripMenuItem viewMenuItem;
        ToolStripMenuItem fullScreenMenuItem;
        ToolStripMenuItem soundMenuItem;
        readonly AlarmSoundTimer soundTimer = new AlarmSoundTimer();
        // Not saved, so a forgotten mute does not silence the next run.
        bool muted;
        readonly Timer dashboardTimer = new Timer();
        readonly Queue<DateTime> recentLines = new Queue<DateTime>();
        LogLine lastLine;
        bool fullScreen;
        FormBorderStyle normalBorder;
        FormWindowState normalState;

        void SetupDashboard()
        {
            this.dashboard = new DashboardView();
            this.dashboard.Dock = DockStyle.Fill;
            this.dashboard.Visible = false;
            this.dashboard.VariableSource = LoggedVariables;
            this.dashboard.GraphColor = this.DisplayOptions.GetGraphColor;
            this.dashboard.LayoutEdited += delegate { this.DisplayOptions.Dashboard = this.dashboard.GaugeLayout; };
            this.Controls.Add(this.dashboard);
            // Index 0 is laid out last, so it fills what the menu and status bar leave.
            this.dashboard.BringToFront();

            this.viewMenuItem = new ToolStripMenuItem();
            this.viewMenuItem.Click += delegate { ShowDashboard(!this.DisplayOptions.ShowDashboard); };
            this.fullScreenMenuItem = new ToolStripMenuItem("Full screen (F11)");
            this.fullScreenMenuItem.Click += delegate { SetFullScreen(!this.fullScreen); };
            this.menuStrip1.Items.Add(this.viewMenuItem);
            this.menuStrip1.Items.Add(this.fullScreenMenuItem);

            this.soundMenuItem = new ToolStripMenuItem();
            this.soundMenuItem.Click += delegate { SetMuted(!this.muted); };
            this.menuStrip1.Items.Add(this.soundMenuItem);
            SetMuted(false);

            this.dashboardTimer.Interval = 250;
            this.dashboardTimer.Tick += delegate { UpdateDashboardStatus(); };
            this.dashboardTimer.Start();
            this.FormClosed += delegate { this.dashboardTimer.Dispose(); };

            ShowDashboard(this.DisplayOptions.ShowDashboard);
        }

        IEnumerable<DashboardVariable> LoggedVariables()
        {
            if (this.session == null || this.session.Variables == null)
            {
                return Enumerable.Empty<DashboardVariable>();
            }
            return this.session.Variables.Values.Select(v => new DashboardVariable(v.Name, v.Alias, v.Unit));
        }

        void ShowDashboard(bool show)
        {
            this.DisplayOptions.ShowDashboard = show;
            this.viewMenuItem.Text = show ? "Show Graph (F2)" : "Show Dashboard (F2)";
            this.panel1.Visible = !show;
            this.dashboard.Visible = show;
            UpdateDashboardStatus();
            if (show)
            {
                this.dashboard.Focus();
            }
            else if (this.lastLine != null)
            {
                // The value list is not refreshed while the dashboard covers it.
                this.DisplayLine(this.lastLine);
            }
        }

        void SetMuted(bool mute)
        {
            this.muted = mute;
            this.soundMenuItem.Text = mute ? "Sound is OFF (F3)" : "Mute Sound (F3)";
            UpdateDashboardStatus();
        }

        void SetFullScreen(bool on)
        {
            if (on == this.fullScreen)
            {
                return;
            }
            this.fullScreen = on;
            this.menuStrip1.Visible = this.statusStrip1.Visible = !on;
            if (on)
            {
                this.normalBorder = this.FormBorderStyle;
                this.normalState = this.WindowState;
                // A window that is already maximized would keep the taskbar visible.
                this.WindowState = FormWindowState.Normal;
                this.FormBorderStyle = FormBorderStyle.None;
                this.WindowState = FormWindowState.Maximized;
            }
            else
            {
                this.WindowState = FormWindowState.Normal;
                this.FormBorderStyle = this.normalBorder;
                this.WindowState = this.normalState;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F2)
            {
                ShowDashboard(!this.DisplayOptions.ShowDashboard);
                return true;
            }
            if (keyData == Keys.F3)
            {
                SetMuted(!this.muted);
                return true;
            }
            if (keyData == Keys.F11)
            {
                SetFullScreen(!this.fullScreen);
                return true;
            }
            if (keyData == Keys.Escape && this.fullScreen)
            {
                SetFullScreen(false);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>A new session is ready and its variables are known.</summary>
        void InitDashboard()
        {
            this.lastLine = null;
            this.recentLines.Clear();
            this.dashboard.GaugeLayout = this.DisplayOptions.Dashboard ?? DashboardLayout.CreateDefault(LoggedVariables());
            this.dashboard.ClearValues();
        }

        void PushToDashboard(List<LogLine> lines)
        {
            if (lines.Count == 0)
            {
                return;
            }
            DateTime now = DateTime.UtcNow;
            foreach (LogLine line in lines)
            {
                this.dashboard.Push(line);
                this.recentLines.Enqueue(now);
            }
            this.lastLine = lines[lines.Count - 1];
            UpdateDashboardStatus();
            if (this.dashboard.Visible)
            {
                this.dashboard.Invalidate();
            }
        }

        void UpdateDashboardStatus()
        {
            if (this.session == null || this.dashboard.IsDisposed)
            {
                return;
            }
            DateTime now = DateTime.UtcNow;
            // Two seconds of arrivals give a steady rate.
            while (this.recentLines.Count > 0 && (now - this.recentLines.Peek()).TotalSeconds > 2)
            {
                this.recentLines.Dequeue();
            }
            bool fresh = this.recentLines.Count > 0 && (now - this.recentLines.Last()).TotalSeconds < StaleSeconds;
            bool live = this.session.SessionType == ME7LoggerSession.SessionTypes.RealTime;

            string text;
            bool stale = true;
            if (this.session.Status != ME7LoggerSession.Statuses.Open)
            {
                text = "LOG " + this.session.Status.ToString().ToUpperInvariant();
            }
            else if (this.freezeToolStripMenuItem.Checked)
            {
                text = "FROZEN - display stopped (Options > Freeze)";
            }
            else if (!fresh)
            {
                text = "NO DATA";
            }
            else
            {
                stale = false;
                text = live ? "LIVE" : "PLAYBACK " + this.session.FileName;
            }
            if (this.lastLine != null)
            {
                text += string.Format(System.Globalization.CultureInfo.InvariantCulture, "   |   {0:0.0} s   |   {1:0} samples/s", this.lastLine.TimeStamp, this.recentLines.Count / 2.0);
            }
            if (this.muted)
            {
                text += "   |   SOUND OFF";
            }
            // Also while the graph is shown. No sound for values that are no longer current.
            AlarmLevel tone = this.soundTimer.Next(stale || this.muted ? AlarmLevel.None : this.dashboard.AudibleAlarm(), Environment.TickCount64);
            this.dashboard.PlaySound(tone);
            this.dashboard.SetStatus(text + (this.fullScreen ? "   |   F2 graph, Esc window" : string.Empty), stale);
        }
    }
}
