using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VisualME7Logger.Dashboard
{
    public enum GaugeKind
    {
        Digital,
        Round,
        Bar,
        Indicator
    }

    /// <summary>A variable the user can put on a gauge: from the .ecu file, an expression, or the running log.</summary>
    public class DashboardVariable
    {
        public string Name { get; private set; }
        public string Alias { get; private set; }
        public string Unit { get; private set; }

        public DashboardVariable(string name, string alias, string unit)
        {
            this.Name = name ?? string.Empty;
            this.Alias = alias ?? string.Empty;
            this.Unit = unit ?? string.Empty;
        }
    }

    public class DashboardGauge
    {
        public string Variable = string.Empty;
        public string Title = string.Empty;
        public GaugeKind Kind = GaugeKind.Digital;
        public int Width = 1;
        public int Height = 1;
        public decimal Min = 0;
        public decimal Max = 100;
        /// <summary>-1 picks the number of decimals from the range.</summary>
        public int Decimals = -1;
        public string TargetVariable = string.Empty;

        // Alarm limits. null = not set. No limit is ever set by default.
        public decimal? WarnHigh;
        public decimal? DangerHigh;
        public decimal? WarnLow;
        public decimal? DangerLow;
        // Distance from TargetVariable.
        public decimal? WarnAboveTarget;
        public decimal? DangerAboveTarget;
        public decimal? WarnBelowTarget;
        public decimal? DangerBelowTarget;
        // Alarms are only checked while GateVariable >= GateMin.
        public string GateVariable = string.Empty;
        public decimal GateMin = 0;
        /// <summary>The limit has to be exceeded for this long (log time) before the alarm shows.</summary>
        public int DelayMs = 0;

        public bool HasTargetAlarm
        {
            get
            {
                return WarnAboveTarget.HasValue || DangerAboveTarget.HasValue ||
                    WarnBelowTarget.HasValue || DangerBelowTarget.HasValue;
            }
        }

        public bool HasAlarm
        {
            get
            {
                return HasTargetAlarm || WarnHigh.HasValue || DangerHigh.HasValue ||
                    WarnLow.HasValue || DangerLow.HasValue;
            }
        }

        public string DisplayTitle { get { return string.IsNullOrWhiteSpace(Title) ? Variable : Title; } }

        public string Format(decimal value)
        {
            int decimals = Decimals;
            if (decimals < 0)
            {
                decimal range = Math.Abs(Max - Min);
                decimals = range >= 200 ? 0 : range >= 10 ? 1 : 2;
            }
            decimal rounded = Math.Round(value, Math.Min(decimals, 6), MidpointRounding.AwayFromZero);
            // The logger writes "-0" for idle signed channels.
            return (rounded == 0 ? 0m : rounded).ToString("F" + decimals, CultureInfo.InvariantCulture);
        }

        public DashboardGauge Clone()
        {
            return (DashboardGauge)this.MemberwiseClone();
        }

        public XElement Write()
        {
            XElement e = new XElement("Gauge",
                new XAttribute("Variable", Variable),
                new XAttribute("Title", Title),
                new XAttribute("Kind", Kind),
                new XAttribute("Width", Width),
                new XAttribute("Height", Height),
                new XAttribute("Min", Min),
                new XAttribute("Max", Max),
                new XAttribute("Decimals", Decimals),
                new XAttribute("Target", TargetVariable),
                new XAttribute("Gate", GateVariable),
                new XAttribute("GateMin", GateMin),
                new XAttribute("DelayMs", DelayMs));
            AddLimit(e, "WarnHigh", WarnHigh);
            AddLimit(e, "DangerHigh", DangerHigh);
            AddLimit(e, "WarnLow", WarnLow);
            AddLimit(e, "DangerLow", DangerLow);
            AddLimit(e, "WarnAboveTarget", WarnAboveTarget);
            AddLimit(e, "DangerAboveTarget", DangerAboveTarget);
            AddLimit(e, "WarnBelowTarget", WarnBelowTarget);
            AddLimit(e, "DangerBelowTarget", DangerBelowTarget);
            return e;
        }

        static void AddLimit(XElement e, string name, decimal? value)
        {
            if (value.HasValue)
            {
                e.Add(new XAttribute(name, value.Value));
            }
        }

        public static DashboardGauge Read(XElement e)
        {
            DashboardGauge g = new DashboardGauge();
            g.Variable = (string)e.Attribute("Variable") ?? string.Empty;
            g.Title = (string)e.Attribute("Title") ?? string.Empty;
            GaugeKind kind;
            if (Enum.TryParse((string)e.Attribute("Kind"), out kind) && Enum.IsDefined(typeof(GaugeKind), kind))
            {
                g.Kind = kind;
            }
            g.Width = Math.Clamp((int?)e.Attribute("Width") ?? 1, 1, 4);
            g.Height = Math.Clamp((int?)e.Attribute("Height") ?? 1, 1, 4);
            g.Min = (decimal?)e.Attribute("Min") ?? 0;
            g.Max = (decimal?)e.Attribute("Max") ?? 100;
            g.Decimals = Math.Clamp((int?)e.Attribute("Decimals") ?? -1, -1, 4);
            g.TargetVariable = (string)e.Attribute("Target") ?? string.Empty;
            g.GateVariable = (string)e.Attribute("Gate") ?? string.Empty;
            g.GateMin = (decimal?)e.Attribute("GateMin") ?? 0;
            g.DelayMs = Math.Max(0, (int?)e.Attribute("DelayMs") ?? 0);
            g.WarnHigh = (decimal?)e.Attribute("WarnHigh");
            g.DangerHigh = (decimal?)e.Attribute("DangerHigh");
            g.WarnLow = (decimal?)e.Attribute("WarnLow");
            g.DangerLow = (decimal?)e.Attribute("DangerLow");
            g.WarnAboveTarget = (decimal?)e.Attribute("WarnAboveTarget");
            g.DangerAboveTarget = (decimal?)e.Attribute("DangerAboveTarget");
            g.WarnBelowTarget = (decimal?)e.Attribute("WarnBelowTarget");
            g.DangerBelowTarget = (decimal?)e.Attribute("DangerBelowTarget");
            return g;
        }
    }

    public class DashboardLayout
    {
        public const int MaxCylinders = 8;

        public List<DashboardGauge> Gauges = new List<DashboardGauge>();

        public DashboardLayout Clone()
        {
            DashboardLayout clone = new DashboardLayout();
            clone.Gauges.AddRange(this.Gauges.Select(g => g.Clone()));
            return clone;
        }

        public XElement Write()
        {
            return new XElement("Dashboard", this.Gauges.Select(g => g.Write()));
        }

        public static DashboardLayout Read(XElement e)
        {
            DashboardLayout layout = new DashboardLayout();
            layout.Gauges.AddRange(e.Elements("Gauge").Select(DashboardGauge.Read));
            return layout;
        }

        /// <summary>Every variable the layout needs in the log, including targets and alarm conditions.</summary>
        public IEnumerable<string> RequiredVariables()
        {
            return this.Gauges
                .SelectMany(g => new[] { g.Variable, g.TargetVariable, g.GateVariable })
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Base layout for any ME7 car, from whatever is available: each gauge takes the
        /// first name that exists and is left out if none does. The ranges only scale the
        /// dials. No alarm limits are set, because they depend on the car.
        /// </summary>
        /// <param name="cylinders">An .ecu file can list 8 cylinders for a 4 cylinder engine.</param>
        public static DashboardLayout CreateDefault(IEnumerable<DashboardVariable> available, int cylinders = MaxCylinders)
        {
            List<DashboardVariable> vars = available.ToList();
            DashboardLayout layout = new DashboardLayout();
            Add(layout, vars, "RPM", GaugeKind.Round, 2, 0, 8000, null, "nmot_w", "nmot");
            Add(layout, vars, "Boost", GaugeKind.Round, 2, 0, 3000, new[] { "plsol_w", "plsol" }, "pvdkds_w", "pvdks_w", "pvdkds", "pvdks");
            if (First(vars, new[] { "pvdkds_w", "pvdks_w", "pvdkds", "pvdks" }) == null)
            {
                Add(layout, vars, "Manifold", GaugeKind.Round, 2, 0, 3000, new[] { "pssol_w" }, "ps_w");
            }
            Add(layout, vars, "Lambda", GaugeKind.Digital, 2, 0.6m, 1.4m, new[] { "lamsbg_w" }, "lamsoni_w");
            if (First(vars, new[] { "lamsoni_w" }) == null)
            {
                // Narrowband cars have no measured value to show.
                Add(layout, vars, "Lambda target", GaugeKind.Digital, 2, 0.6m, 1.4m, null, "lamsbg_w");
            }
            Add(layout, vars, "Load", GaugeKind.Bar, 1, 0, 200, null, "rl_w", "rl");
            Add(layout, vars, "EGT", GaugeKind.Bar, 1, 0, 1100, null, "tabgbts_w", "tats_w", "tabgm_w", "tabgm");
            string knock = First(vars, new[] { "wkr_0" }) != null ? "wkr_" : "dwkrz_";
            for (int i = 0; i < Math.Min(cylinders, MaxCylinders); ++i)
            {
                Add(layout, vars, "Knock " + knock + i, GaugeKind.Digital, 1, -15, 0, null, knock + i);
            }
            Add(layout, vars, "Ignition", GaugeKind.Digital, 1, -30, 50, null, "zwout", "zwist");
            Add(layout, vars, "Injection", GaugeKind.Digital, 1, 0, 25, null, "te_w", "ti_b1");
            Add(layout, vars, "Wastegate", GaugeKind.Digital, 1, 0, 100, null, "ldtvm");
            Add(layout, vars, "Intake air", GaugeKind.Digital, 1, -20, 100, null, "tans", "tanslin");
            Add(layout, vars, "Coolant", GaugeKind.Digital, 1, 0, 130, null, "tmot", "tmotlin");
            Add(layout, vars, "Battery", GaugeKind.Digital, 1, 8, 16, null, "wub", "ub");

            if (layout.Gauges.Count == 0)
            {
                foreach (DashboardVariable v in vars.Take(12))
                {
                    layout.Gauges.Add(new DashboardGauge { Variable = v.Name, Title = v.Alias });
                }
            }
            return layout;
        }

        /// <summary>Cylinder count from an engine name such as "1.8L R4/5VT", or the maximum if it is not stated.</summary>
        public static int CylindersOf(string engineId)
        {
            Match m = Regex.Match(engineId ?? string.Empty, @"\b[RVWI](\d{1,2})\b", RegexOptions.IgnoreCase);
            return m.Success && int.Parse(m.Groups[1].Value) > 0 ? int.Parse(m.Groups[1].Value) : MaxCylinders;
        }

        static void Add(DashboardLayout layout, List<DashboardVariable> vars, string title, GaugeKind kind,
            int size, decimal min, decimal max, string[] targets, params string[] names)
        {
            string name = First(vars, names);
            if (name == null)
            {
                return;
            }
            layout.Gauges.Add(new DashboardGauge
            {
                Variable = name,
                Title = title,
                Kind = kind,
                Width = size,
                Height = size,
                Min = min,
                Max = max,
                TargetVariable = targets == null ? string.Empty : First(vars, targets) ?? string.Empty
            });
        }

        static string First(List<DashboardVariable> vars, string[] names)
        {
            return names.FirstOrDefault(n => vars.Any(v => string.Equals(v.Name, n, StringComparison.OrdinalIgnoreCase)));
        }
    }
}
