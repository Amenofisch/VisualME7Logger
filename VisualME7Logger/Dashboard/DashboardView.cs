using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;
using VisualME7Logger.Log;

namespace VisualME7Logger.Dashboard
{
    /// <summary>
    /// Full-area gauge display. Drawn in one pass from the latest values, so its cost
    /// does not depend on the sample rate. Gauges are edited by right-click.
    /// </summary>
    public class DashboardView : Control
    {
        // Same look as the log window: control gray around sunken dark gray fields with white text.
        static readonly Color Background = SystemColors.Control;
        static readonly Color TileColor = Color.FromArgb(64, 64, 64);
        static readonly Color TrackColor = Color.FromArgb(36, 36, 36);
        static readonly Color TextColor = Color.White;
        static readonly Color MutedColor = Color.White;
        static readonly Color StaleColor = Color.FromArgb(150, 150, 150);
        static readonly Color NeedleColor = Color.RoyalBlue;
        static readonly Color TargetColor = Color.White;
        static readonly Color LampColor = Color.LimeGreen;
        static readonly Color WarnColor = Color.FromArgb(255, 176, 0);
        static readonly Color DangerColor = Color.FromArgb(214, 0, 28);

        static readonly StringFormat Typographic = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces
        };

        DashboardLayout layout = new DashboardLayout();
        List<GaugeState> states = new List<GaugeState>();
        readonly List<RectangleF> tiles = new List<RectangleF>();
        readonly Dictionary<(int, bool), Font> fonts = new Dictionary<(int, bool), Font>();
        readonly AlarmSound sound = new AlarmSound();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        string statusText = string.Empty;
        bool stale = true;
        int menuIndex = -1;

        /// <summary>Raised after the user changed the layout.</summary>
        public event EventHandler LayoutEdited;

        /// <summary>Variables offered in the gauge editor.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<IEnumerable<DashboardVariable>> VariableSource { get; set; }

        /// <summary>Line color of a variable that is on the graph, or null. The gauge uses the same color.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<string, Color?> GraphColor { get; set; }

        /// <summary>Shown in place of values that are not there yet.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string EmptyText { get; set; }

        public DashboardView()
        {
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.BackColor = Background;
            this.EmptyText = "not logged";
            this.menu.Opening += menu_Opening;
            this.ContextMenuStrip = this.menu;
        }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DashboardLayout GaugeLayout
        {
            get { return this.layout; }
            set
            {
                this.layout = value ?? new DashboardLayout();
                RebuildStates();
            }
        }

        public IReadOnlyList<GaugeState> States { get { return this.states; } }

        void RebuildStates()
        {
            // Unchanged gauges keep their value and min/max.
            this.states = this.layout.Gauges
                .Select(g => this.states.FirstOrDefault(s => s.Gauge == g) ?? new GaugeState(g))
                .ToList();
            this.Invalidate();
        }

        /// <summary>Takes one log line. Does not paint. Call Invalidate after the last line of a batch.</summary>
        public void Push(LogLine line)
        {
            foreach (GaugeState s in this.states)
            {
                s.Update(line);
            }
        }

        /// <summary>Highest alarm of the gauges that have their sound switched on for it.</summary>
        public AlarmLevel AudibleAlarm()
        {
            AlarmLevel level = AlarmLevel.None;
            foreach (GaugeState s in this.states)
            {
                bool audible = s.Alarm == AlarmLevel.Danger && s.Gauge.Sound != SoundMode.Off ||
                    s.Alarm == AlarmLevel.Warning && s.Gauge.Sound == SoundMode.WarningAndDanger;
                if (audible && s.Alarm > level)
                {
                    level = s.Alarm;
                }
            }
            return level;
        }

        public void PlaySound(AlarmLevel level)
        {
            this.sound.Play(level);
        }

        public void ClearValues()
        {
            this.states = this.layout.Gauges.Select(g => new GaugeState(g)).ToList();
            this.Invalidate();
        }

        /// <summary>isStale greys out the values so that old numbers cannot be taken for live ones.</summary>
        public void SetStatus(string text, bool isStale)
        {
            if (text != this.statusText || isStale != this.stale)
            {
                this.statusText = text;
                this.stale = isStale;
                this.Invalidate();
            }
        }

        #region Editing

        void menu_Opening(object sender, CancelEventArgs e)
        {
            Point p = this.PointToClient(Cursor.Position);
            this.menuIndex = this.tiles.FindIndex(r => r.Contains(p));
            BuildMenu(this.menuIndex);
            e.Cancel = false;
        }

        void BuildMenu(int index)
        {
            foreach (ToolStripItem old in this.menu.Items.Cast<ToolStripItem>().ToList())
            {
                old.Dispose();
            }
            this.menu.Items.Clear();
            if (index >= 0 && index < this.layout.Gauges.Count)
            {
                DashboardGauge g = this.layout.Gauges[index];
                AddItem("Edit \"" + g.DisplayTitle.Replace("&", "&&") + "\"...", delegate { EditGauge(index); });
                ToolStripMenuItem kind = new ToolStripMenuItem("Type");
                foreach (GaugeKind k in Enum.GetValues(typeof(GaugeKind)))
                {
                    GaugeKind captured = k;
                    ToolStripMenuItem item = new ToolStripMenuItem(k.ToString(), null, delegate { g.Kind = captured; Edited(); });
                    item.Checked = g.Kind == k;
                    kind.DropDownItems.Add(item);
                }
                this.menu.Items.Add(kind);
                ToolStripMenuItem size = new ToolStripMenuItem("Size");
                foreach (int[] wh in new[] { new[] { 1, 1 }, new[] { 2, 1 }, new[] { 1, 2 }, new[] { 2, 2 }, new[] { 3, 2 }, new[] { 3, 3 } })
                {
                    int w = wh[0], h = wh[1];
                    ToolStripMenuItem item = new ToolStripMenuItem(w + " x " + h, null, delegate { g.Width = w; g.Height = h; Edited(); });
                    item.Checked = g.Width == w && g.Height == h;
                    size.DropDownItems.Add(item);
                }
                this.menu.Items.Add(size);
                AddItem("Move forward", delegate { MoveGauge(index, -1); }).Enabled = index > 0;
                AddItem("Move back", delegate { MoveGauge(index, 1); }).Enabled = index < this.layout.Gauges.Count - 1;
                AddItem("Remove", delegate { this.layout.Gauges.RemoveAt(index); Edited(); });
                this.menu.Items.Add(new ToolStripSeparator());
            }
            AddItem("Add gauge...", delegate { AddGauge(); });
            AddItem("Test danger sound", delegate { PlaySound(AlarmLevel.Danger); });
            AddItem("Test warning sound", delegate { PlaySound(AlarmLevel.Warning); });
            AddItem("Reset min/max", delegate { foreach (GaugeState s in this.states) s.ResetMinMax(); this.Invalidate(); });
            this.menu.Items.Add(new ToolStripSeparator());
            AddItem("Load layout...", delegate { LoadLayoutFile(); });
            AddItem("Save layout as...", delegate { SaveLayoutFile(); });
            AddItem("Default layout", delegate { ResetLayout(); });
        }

        ToolStripMenuItem AddItem(string text, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text, null, click);
            this.menu.Items.Add(item);
            return item;
        }

        void Edited()
        {
            RebuildStates();
            if (this.LayoutEdited != null)
            {
                this.LayoutEdited(this, EventArgs.Empty);
            }
        }

        List<DashboardVariable> AvailableVariables()
        {
            return this.VariableSource == null ? new List<DashboardVariable>() : this.VariableSource().ToList();
        }

        void EditGauge(int index)
        {
            DashboardGauge copy = this.layout.Gauges[index].Clone();
            using (DashboardGaugeForm form = new DashboardGaugeForm(copy, AvailableVariables()))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    this.layout.Gauges[index] = copy;
                    Edited();
                }
            }
        }

        public void AddGauge()
        {
            DashboardGauge gauge = new DashboardGauge();
            using (DashboardGaugeForm form = new DashboardGaugeForm(gauge, AvailableVariables()))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    this.layout.Gauges.Add(gauge);
                    Edited();
                }
            }
        }

        void MoveGauge(int index, int by)
        {
            DashboardGauge g = this.layout.Gauges[index];
            this.layout.Gauges.RemoveAt(index);
            this.layout.Gauges.Insert(index + by, g);
            Edited();
        }

        void ResetLayout()
        {
            if (DialogResult.Yes == MessageBox.Show(this, "Replace the current dashboard with the default layout?", "Dashboard",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2))
            {
                this.layout.Gauges.Clear();
                this.layout.Gauges.AddRange(DashboardLayout.CreateDefault(AvailableVariables()).Gauges);
                Edited();
            }
        }

        void LoadLayoutFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Dashboard layout (*.dash.xml)|*.dash.xml|All files (*.*)|*.*";
                if (d.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    XElement root = XElement.Load(d.FileName);
                    if (root.Name.LocalName != "Dashboard")
                    {
                        throw new FormatException("This is not a dashboard layout.");
                    }
                    DashboardLayout loaded = DashboardLayout.Read(root);
                    this.layout.Gauges.Clear();
                    this.layout.Gauges.AddRange(loaded.Gauges);
                    Edited();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Load layout", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void SaveLayoutFile()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Dashboard layout (*.dash.xml)|*.dash.xml";
                if (d.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    this.layout.Write().Save(d.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Save layout", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            int index = this.tiles.FindIndex(r => r.Contains(e.Location));
            if (e.Button == MouseButtons.Left && index >= 0)
            {
                EditGauge(index);
            }
        }

        #endregion

        #region Tile placement

        /// <summary>
        /// Places the gauges in order, first fit, and picks the column count that
        /// gives the largest cells for this window shape.
        /// </summary>
        public static List<Rectangle> Place(IList<DashboardGauge> gauges, SizeF area, out int columns, out int rows)
        {
            List<Rectangle> best = new List<Rectangle>();
            columns = rows = 1;
            if (gauges.Count == 0)
            {
                return best;
            }
            float bestScore = -1;
            int minColumns = gauges.Max(g => g.Width);
            int maxColumns = Math.Max(minColumns, gauges.Sum(g => g.Width));
            for (int c = minColumns; c <= maxColumns; ++c)
            {
                int r;
                List<Rectangle> cells = PlaceIn(gauges, c, out r);
                // Numbers are wider than tall, so a cell is best used at about 1.5 : 1.
                float score = Math.Min(area.Width / c, area.Height / r * 1.5f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cells;
                    columns = c;
                    rows = r;
                }
            }
            return best;
        }

        static List<Rectangle> PlaceIn(IList<DashboardGauge> gauges, int columns, out int rows)
        {
            HashSet<Point> used = new HashSet<Point>();
            List<Rectangle> cells = new List<Rectangle>();
            rows = 0;
            foreach (DashboardGauge g in gauges)
            {
                for (int slot = 0; ; ++slot)
                {
                    Rectangle r = new Rectangle(slot % columns, slot / columns, g.Width, g.Height);
                    if (r.Right > columns || Cells(r).Any(used.Contains))
                    {
                        continue;
                    }
                    used.UnionWith(Cells(r));
                    cells.Add(r);
                    rows = Math.Max(rows, r.Bottom);
                    break;
                }
            }
            return cells;
        }

        static IEnumerable<Point> Cells(Rectangle r)
        {
            for (int y = r.Top; y < r.Bottom; ++y)
            {
                for (int x = r.Left; x < r.Right; ++x)
                {
                    yield return new Point(x, y);
                }
            }
        }

        #endregion

        #region Drawing

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            this.tiles.Clear();
            if (this.Width < 40 || this.Height < 40)
            {
                return;
            }

            float strip = Math.Clamp(this.Height * 0.04f, 22f, 44f);
            RectangleF bar = new RectangleF(0, 0, this.Width, strip);
            if (this.stale)
            {
                using (Brush b = new SolidBrush(SystemColors.ControlDark))
                {
                    g.FillRectangle(b, bar);
                }
            }
            DrawFit(g, this.statusText, RectangleF.Inflate(bar, -8, -3), SystemColors.ControlText, StringAlignment.Near);

            if (this.states.Count == 0)
            {
                DrawFit(g, "Right-click to add a gauge", new RectangleF(this.Width * 0.2f, this.Height * 0.45f, this.Width * 0.6f, this.Height * 0.1f),
                    SystemColors.ControlText, StringAlignment.Center);
                return;
            }

            RectangleF area = new RectangleF(4, strip + 2, this.Width - 8, this.Height - strip - 6);
            int columns, rows;
            List<Rectangle> cells = Place(this.layout.Gauges, area.Size, out columns, out rows);
            float cw = area.Width / columns, ch = area.Height / rows;
            for (int i = 0; i < this.states.Count; ++i)
            {
                RectangleF tile = new RectangleF(area.X + cells[i].X * cw, area.Y + cells[i].Y * ch, cells[i].Width * cw, cells[i].Height * ch);
                tile.Inflate(-2, -2);
                this.tiles.Add(tile);
                DrawTile(g, this.states[i], tile);
            }
        }

        void DrawTile(Graphics g, GaugeState s, RectangleF tile)
        {
            DashboardGauge gauge = s.Gauge;
            AlarmLevel alarm = this.stale ? AlarmLevel.None : s.Alarm;
            bool lamp = gauge.Kind == GaugeKind.Indicator && s.HasValue && !this.stale && s.Value != 0 && alarm == AlarmLevel.None;
            Color back = alarm == AlarmLevel.Danger ? DangerColor : alarm == AlarmLevel.Warning ? WarnColor : lamp ? LampColor : TileColor;
            bool darkText = alarm == AlarmLevel.Warning || lamp;
            Color text = this.stale || !s.HasValue ? StaleColor : darkText ? Color.Black : TextColor;
            Color muted = this.stale ? StaleColor : darkText ? Color.Black : alarm == AlarmLevel.Danger ? Color.White : MutedColor;
            using (Brush b = new SolidBrush(back))
            {
                g.FillRectangle(b, tile);
            }
            ControlPaint.DrawBorder3D(g, Rectangle.Round(tile), Border3DStyle.Sunken);

            Color? graph = this.stale || alarm != AlarmLevel.None || lamp || this.GraphColor == null ? null : this.GraphColor(gauge.Variable);
            Color caption = graph ?? muted;

            float pad = Math.Max(4, Math.Min(tile.Width, tile.Height) * 0.05f);
            RectangleF inner = RectangleF.Inflate(tile, -pad, -pad);
            float line = Math.Max(11, Math.Min(inner.Height * 0.17f, inner.Width * 0.13f));
            if (gauge.Width * gauge.Height > 1)
            {
                line = Math.Max(11, line * 0.7f);
            }

            RectangleF title = new RectangleF(inner.X, inner.Y, inner.Width, line);
            string unit = s.Unit.Trim();
            float unitWidth = 0;
            if (unit.Length > 0 && unit != "-")
            {
                unitWidth = Math.Min(inner.Width * 0.35f, g.MeasureString(unit, GetFont(line * 0.8f, false), PointF.Empty, Typographic).Width + 2);
                DrawFit(g, unit, new RectangleF(inner.Right - unitWidth, inner.Y, unitWidth, line), muted, StringAlignment.Far);
            }
            DrawFit(g, gauge.DisplayTitle, new RectangleF(title.X, title.Y, title.Width - unitWidth - 6, line), caption, StringAlignment.Near);

            RectangleF foot = new RectangleF(inner.X, inner.Bottom - line, inner.Width, line);
            RectangleF body = new RectangleF(inner.X, title.Bottom, inner.Width, foot.Top - title.Bottom);

            if (!s.HasValue)
            {
                DrawFit(g, "---", body, StaleColor, StringAlignment.Center);
                DrawFit(g, gauge.Variable + " " + this.EmptyText, foot, StaleColor, StringAlignment.Center);
                return;
            }

            DrawFooter(g, s, foot, muted);
            if (gauge.Kind == GaugeKind.Round)
            {
                DrawRound(g, s, body, text, alarm, graph);
            }
            else if (gauge.Kind == GaugeKind.Indicator)
            {
                DrawFit(g, s.Value != 0 ? "ON" : "OFF", body, text, StringAlignment.Center, "OFF");
            }
            else if (gauge.Kind == GaugeKind.Bar)
            {
                float h = body.Height * 0.24f;
                DrawNumber(g, s, new RectangleF(body.X, body.Y, body.Width, body.Height - h), text);
                DrawBar(g, s, new RectangleF(body.X, body.Bottom - h * 0.8f, body.Width, h * 0.7f), alarm, graph);
            }
            else
            {
                DrawNumber(g, s, body, text);
            }
        }

        void DrawFooter(Graphics g, GaugeState s, RectangleF foot, Color color)
        {
            string left;
            if (s.AlarmProblem != null)
            {
                left = "! " + s.AlarmProblem;
            }
            else if (s.Target.HasValue)
            {
                left = "target " + s.Gauge.Format(s.Target.Value);
            }
            else if (s.Gauge.Kind == GaugeKind.Indicator)
            {
                return;
            }
            else
            {
                left = s.Gauge.Format(s.Lowest) + " \u2026 " + s.Gauge.Format(s.Highest);
            }
            DrawFit(g, left, foot, color, StringAlignment.Center);
        }

        void DrawNumber(Graphics g, GaugeState s, RectangleF r, Color color)
        {
            DrawFit(g, s.Gauge.Format(s.Value), r, color, StringAlignment.Center, WidestNumber(s.Gauge));
        }

        /// <summary>Sizing by the widest number in the range keeps the digits from changing size.</summary>
        static string WidestNumber(DashboardGauge gauge)
        {
            string min = gauge.Format(gauge.Min), max = gauge.Format(gauge.Max);
            return min.Length > max.Length ? min : max;
        }

        static float Fraction(DashboardGauge gauge, decimal value)
        {
            if (gauge.Max == gauge.Min)
            {
                return 0;
            }
            return Math.Clamp((float)((value - gauge.Min) / (gauge.Max - gauge.Min)), 0f, 1f);
        }

        void DrawBar(Graphics g, GaugeState s, RectangleF r, AlarmLevel alarm, Color? graph)
        {
            Color fill = this.stale ? StaleColor : alarm == AlarmLevel.Warning ? Color.Black : alarm == AlarmLevel.Danger ? Color.White : graph ?? NeedleColor;
            using (Brush track = new SolidBrush(TrackColor))
            using (Brush value = new SolidBrush(fill))
            {
                g.FillRectangle(track, r);
                foreach (Zone z in Zones(s.Gauge))
                {
                    using (Brush b = new SolidBrush(z.Color))
                    {
                        g.FillRectangle(b, r.X + r.Width * z.From, r.Bottom - r.Height * 0.25f, r.Width * (z.To - z.From), r.Height * 0.25f);
                    }
                }
                g.FillRectangle(value, r.X, r.Y, r.Width * Fraction(s.Gauge, s.Value), r.Height * 0.75f);
            }
            if (s.Target.HasValue)
            {
                float x = r.X + r.Width * Fraction(s.Gauge, s.Target.Value);
                using (Pen p = new Pen(TargetColor, Math.Max(3, r.Height * 0.2f)))
                {
                    g.DrawLine(p, x, r.Y - 2, x, r.Bottom + 2);
                }
            }
        }

        const float StartAngle = 150, SweepAngle = 240;

        void DrawRound(Graphics g, GaugeState s, RectangleF r, Color text, AlarmLevel alarm, Color? graph)
        {
            // The arc spans 240 degrees: full width, three quarters of the height.
            float d = Math.Min(r.Width, r.Height / 0.77f);
            float thick = d * 0.09f;
            RectangleF circle = new RectangleF(r.X + (r.Width - d) / 2, r.Y + (r.Height - d * 0.77f) / 2, d, d);
            RectangleF arc = RectangleF.Inflate(circle, -thick / 2 - 1, -thick / 2 - 1);
            if (arc.Width < 10)
            {
                return;
            }
            Color fill = this.stale ? StaleColor : alarm == AlarmLevel.Warning ? Color.Black : alarm == AlarmLevel.Danger ? Color.White : graph ?? NeedleColor;
            using (Pen track = new Pen(TrackColor, thick))
            using (Pen value = new Pen(fill, thick))
            {
                g.DrawArc(track, arc, StartAngle, SweepAngle);
                float sweep = SweepAngle * Fraction(s.Gauge, s.Value);
                if (sweep > 0.1f)
                {
                    g.DrawArc(value, arc, StartAngle, sweep);
                }
            }
            RectangleF zoneArc = RectangleF.Inflate(circle, -thick * 1.25f, -thick * 1.25f);
            foreach (Zone z in Zones(s.Gauge))
            {
                using (Pen p = new Pen(z.Color, thick * 0.3f))
                {
                    g.DrawArc(p, zoneArc, StartAngle + SweepAngle * z.From, Math.Max(0.5f, SweepAngle * (z.To - z.From)));
                }
            }
            if (s.Target.HasValue)
            {
                using (Pen p = new Pen(TargetColor, thick * 1.5f))
                {
                    g.DrawArc(p, arc, StartAngle + SweepAngle * Fraction(s.Gauge, s.Target.Value) - 1.5f, 3f);
                }
            }
            RectangleF number = new RectangleF(circle.X + d * 0.17f, circle.Y + d * 0.28f, d * 0.66f, d * 0.4f);
            DrawNumber(g, s, number, text);
        }

        struct Zone
        {
            public float From, To;
            public Color Color;
        }

        static IEnumerable<Zone> Zones(DashboardGauge gauge)
        {
            if (gauge.WarnHigh.HasValue)
            {
                yield return new Zone { From = Fraction(gauge, gauge.WarnHigh.Value), To = 1, Color = WarnColor };
            }
            if (gauge.WarnLow.HasValue)
            {
                yield return new Zone { From = 0, To = Fraction(gauge, gauge.WarnLow.Value), Color = WarnColor };
            }
            if (gauge.DangerHigh.HasValue)
            {
                yield return new Zone { From = Fraction(gauge, gauge.DangerHigh.Value), To = 1, Color = DangerColor };
            }
            if (gauge.DangerLow.HasValue)
            {
                yield return new Zone { From = 0, To = Fraction(gauge, gauge.DangerLow.Value), Color = DangerColor };
            }
        }

        Font GetFont(float pixels, bool bold)
        {
            int size = Math.Clamp((int)pixels, 6, 600);
            Font f;
            if (!this.fonts.TryGetValue((size, bold), out f))
            {
                if (this.fonts.Count > 200)
                {
                    ClearFonts();
                }
                f = new Font(this.Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                this.fonts[(size, bold)] = f;
            }
            return f;
        }

        void ClearFonts()
        {
            foreach (Font f in this.fonts.Values)
            {
                f.Dispose();
            }
            this.fonts.Clear();
        }

        /// <summary>Draws text as large as the rectangle allows. sizeBy reserves room for a longer text.</summary>
        void DrawFit(Graphics g, string text, RectangleF r, Color color, StringAlignment align, string sizeBy = null)
        {
            if (string.IsNullOrEmpty(text) || r.Width < 4 || r.Height < 4)
            {
                return;
            }
            // Numbers are bold, captions regular.
            bool bold = sizeBy != null;
            Font reference = GetFont(100, bold);
            float width = g.MeasureString(text, reference, PointF.Empty, Typographic).Width;
            if (sizeBy != null)
            {
                width = Math.Max(width, g.MeasureString(sizeBy, reference, PointF.Empty, Typographic).Width);
            }
            // Digits fill about 0.72 em, so the em box may be taller than the rectangle.
            float em = sizeBy != null ? r.Height / 0.80f : r.Height / 1.15f;
            Font font = GetFont(Math.Min(em, 100f * r.Width / Math.Max(1f, width)), bold);
            SizeF size = g.MeasureString(text, font, PointF.Empty, Typographic);
            float x = align == StringAlignment.Near ? r.X : align == StringAlignment.Far ? r.Right - size.Width : r.X + (r.Width - size.Width) / 2;
            using (Brush b = new SolidBrush(color))
            {
                g.DrawString(text, font, b, x, r.Y + (r.Height - size.Height) / 2, Typographic);
            }
        }

        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearFonts();
                this.menu.Dispose();
                this.sound.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
