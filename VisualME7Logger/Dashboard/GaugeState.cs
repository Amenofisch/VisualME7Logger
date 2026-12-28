using System;
using VisualME7Logger.Log;

namespace VisualME7Logger.Dashboard
{
    public enum AlarmLevel
    {
        None,
        Warning,
        Danger
    }

    /// <summary>
    /// Current value and alarm of one gauge. Every log line goes through Update, so
    /// a spike between two screen refreshes still raises the alarm. Times are log
    /// times, which keeps playback at any speed identical to the live run.
    /// </summary>
    public class GaugeState
    {
        /// <summary>An alarm stays visible this long after the value is back in range.</summary>
        public const decimal HoldSeconds = 2m;

        /// <summary>No second beep until the gauge was not red for this long.</summary>
        public const decimal BeepPauseSeconds = 5m;

        public DashboardGauge Gauge { get; private set; }
        public bool HasValue { get; private set; }
        public decimal Value { get; private set; }
        public decimal Lowest { get; private set; }
        public decimal Highest { get; private set; }
        public decimal? Target { get; private set; }
        public string Unit { get; private set; }
        public AlarmLevel Alarm { get; private set; }
        /// <summary>Why a configured alarm cannot be checked, or null.</summary>
        public string AlarmProblem { get; private set; }

        /// <summary>True for the log line that calls for a beep.</summary>
        public bool Beep { get; private set; }

        decimal? lastRed;
        decimal? warnSince;
        decimal? dangerSince;
        decimal warnUntil = decimal.MinValue;
        decimal dangerUntil = decimal.MinValue;
        decimal lastTime = decimal.MinValue;

        public GaugeState(DashboardGauge gauge)
        {
            this.Gauge = gauge;
            this.Unit = string.Empty;
        }

        public void ResetMinMax()
        {
            this.Lowest = this.Highest = this.Value;
        }

        public void Update(LogLine line)
        {
            this.Beep = false;
            Variable v = line.GetVariableByName(Gauge.Variable);
            if (v == null)
            {
                this.HasValue = false;
                this.Alarm = AlarmLevel.None;
                return;
            }

            decimal now = line.TimeStamp;
            if (now < lastTime)
            {
                // Playback jumped back or a new log started.
                warnSince = dangerSince = lastRed = null;
                warnUntil = dangerUntil = decimal.MinValue;
            }
            lastTime = now;

            this.Value = v.Value;
            this.Unit = v.SessionVariable.Unit ?? string.Empty;
            this.Lowest = this.HasValue ? Math.Min(this.Lowest, v.Value) : v.Value;
            this.Highest = this.HasValue ? Math.Max(this.Highest, v.Value) : v.Value;
            this.HasValue = true;

            Variable target = Find(line, Gauge.TargetVariable);
            this.Target = target == null ? (decimal?)null : target.Value;
            Variable gate = Find(line, Gauge.GateVariable);

            this.AlarmProblem = null;
            if (!Gauge.HasAlarm)
            {
                this.Alarm = AlarmLevel.None;
                return;
            }
            bool gateOpen = true;
            if (!string.IsNullOrEmpty(Gauge.GateVariable))
            {
                if (gate == null)
                {
                    // Fail towards showing alarms, and say that the condition is ignored.
                    this.AlarmProblem = Gauge.GateVariable + " not logged";
                }
                else
                {
                    gateOpen = gate.Value >= Gauge.GateMin;
                }
            }
            if (Gauge.HasTargetAlarm && target == null)
            {
                this.AlarmProblem = "no target: alarm off";
            }

            bool danger = gateOpen && Exceeded(Gauge.DangerHigh, Gauge.DangerLow, Gauge.DangerAboveTarget, Gauge.DangerBelowTarget);
            bool warn = danger || gateOpen && Exceeded(Gauge.WarnHigh, Gauge.WarnLow, Gauge.WarnAboveTarget, Gauge.WarnBelowTarget);
            Track(warn, now, ref warnSince, ref warnUntil);
            Track(danger, now, ref dangerSince, ref dangerUntil);
            this.Alarm = now <= dangerUntil ? AlarmLevel.Danger :
                now <= warnUntil ? AlarmLevel.Warning : AlarmLevel.None;
            if (this.Alarm == AlarmLevel.Danger)
            {
                this.Beep = lastRed == null || now - lastRed.Value > BeepPauseSeconds;
                lastRed = now;
            }
        }

        void Track(bool active, decimal now, ref decimal? since, ref decimal until)
        {
            if (!active)
            {
                since = null;
                return;
            }
            if (!since.HasValue)
            {
                since = now;
            }
            if ((now - since.Value) * 1000m >= Gauge.DelayMs)
            {
                until = now + HoldSeconds;
            }
        }

        bool Exceeded(decimal? high, decimal? low, decimal? above, decimal? below)
        {
            return high.HasValue && Value >= high.Value ||
                low.HasValue && Value <= low.Value ||
                Target.HasValue && above.HasValue && Value - Target.Value >= above.Value ||
                Target.HasValue && below.HasValue && Target.Value - Value >= below.Value;
        }

        static Variable Find(LogLine line, string name)
        {
            return string.IsNullOrEmpty(name) ? null : line.GetVariableByName(name);
        }
    }
}
