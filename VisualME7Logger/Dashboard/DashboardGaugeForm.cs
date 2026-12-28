using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace VisualME7Logger.Dashboard
{
    /// <summary>Edits one gauge. The gauge is only changed when the user presses OK.</summary>
    public class DashboardGaugeForm : Form
    {
        readonly DashboardGauge gauge;
        readonly List<DashboardVariable> variables;
        readonly TableLayoutPanel table = new TableLayoutPanel();
        readonly ComboBox variable, target, gate, kind, sound;
        readonly TextBox title, min, max, gateMin;
        readonly NumericUpDown width, height, decimals, delay;
        readonly TextBox warnHigh, dangerHigh, warnLow, dangerLow, warnAbove, dangerAbove, warnBelow, dangerBelow;

        public DashboardGaugeForm(DashboardGauge gauge, List<DashboardVariable> variables)
        {
            this.gauge = gauge;
            this.variables = variables.OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList();
            this.Text = "Gauge";
            this.AutoScaleMode = AutoScaleMode.Font;
            this.AutoScaleDimensions = new SizeF(7F, 15F);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.AutoSize = true;
            this.AutoSizeMode = AutoSizeMode.GrowAndShrink;

            this.table.AutoSize = true;
            this.table.ColumnCount = 3;
            this.table.Padding = new Padding(10);

            this.variable = VariableBox(gauge.Variable);
            this.title = new TextBox { Text = gauge.Title };
            this.kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            this.kind.Items.AddRange(Enum.GetNames(typeof(GaugeKind)));
            this.kind.SelectedItem = gauge.Kind.ToString();
            this.width = Number(1, 4, gauge.Width);
            this.height = Number(1, 4, gauge.Height);
            this.min = Box(gauge.Min);
            this.max = Box(gauge.Max);
            this.decimals = Number(-1, 4, gauge.Decimals);
            this.target = VariableBox(gauge.TargetVariable);
            this.warnHigh = Box(gauge.WarnHigh);
            this.dangerHigh = Box(gauge.DangerHigh);
            this.warnLow = Box(gauge.WarnLow);
            this.dangerLow = Box(gauge.DangerLow);
            this.warnAbove = Box(gauge.WarnAboveTarget);
            this.dangerAbove = Box(gauge.DangerAboveTarget);
            this.warnBelow = Box(gauge.WarnBelowTarget);
            this.dangerBelow = Box(gauge.DangerBelowTarget);
            this.gate = VariableBox(gauge.GateVariable);
            this.gateMin = Box(gauge.GateMin);
            this.delay = Number(0, 10000, gauge.DelayMs);
            this.delay.Increment = 50;
            this.sound = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            // Same order as SoundMode.
            this.sound.Items.AddRange(new object[] { "Off", "Danger only", "Warning and danger" });
            this.sound.SelectedIndex = (int)gauge.Sound;

            Row("Variable", this.variable, null);
            Row("Title", this.title, null);
            Row("Type", this.kind, null);
            Row("Width / height (cells)", this.width, this.height);
            Row("Scale from / to", this.min, this.max);
            Row("Decimals (-1 = automatic)", this.decimals, null);
            Row("Target variable", this.target, null);
            Row("", Caption("Warning"), Caption("Danger"));
            Row("Value at or above", this.warnHigh, this.dangerHigh);
            Row("Value at or below", this.warnLow, this.dangerLow);
            Row("Above target by", this.warnAbove, this.dangerAbove);
            Row("Below target by", this.warnBelow, this.dangerBelow);
            Row("Alarms only while ... is at least", this.gate, this.gateMin);
            Row("Alarm delay (ms)", this.delay, null);
            Row("Alarm sound", this.sound, null);

            Button ok = new Button { Text = "OK", AutoSize = true };
            Button cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            ok.Click += ok_Click;
            Row("", ok, cancel);
            this.AcceptButton = ok;
            this.CancelButton = cancel;
            this.Controls.Add(this.table);
        }

        static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = new Font(DefaultFont, FontStyle.Bold) };
        }

        void Row(string label, Control first, Control second)
        {
            int row = this.table.RowCount++;
            this.table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            first.Width = second == null ? 330 : 160;
            this.table.Controls.Add(first, 1, row);
            if (second == null)
            {
                this.table.SetColumnSpan(first, 2);
            }
            else
            {
                second.Width = 160;
                this.table.Controls.Add(second, 2, row);
            }
        }

        ComboBox VariableBox(string selected)
        {
            ComboBox box = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown,
                AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                AutoCompleteSource = AutoCompleteSource.ListItems,
                DropDownWidth = 420
            };
            box.Items.AddRange(this.variables.Select(v => (object)Describe(v)).ToArray());
            DashboardVariable match = this.variables.FirstOrDefault(v => string.Equals(v.Name, selected, StringComparison.OrdinalIgnoreCase));
            box.Text = match == null ? selected : Describe(match);
            return box;
        }

        static string Describe(DashboardVariable v)
        {
            return v.Name + (v.Alias.Length > 0 && v.Alias != v.Name ? "  |  " + v.Alias : "") + (v.Unit.Length > 0 ? "  |  " + v.Unit : "");
        }

        /// <summary>The variable name is everything before the first separator.</summary>
        static string NameOf(ComboBox box)
        {
            return box.Text.Split('|')[0].Trim();
        }

        static NumericUpDown Number(int min, int max, int value)
        {
            return new NumericUpDown { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max) };
        }

        static TextBox Box(decimal? value)
        {
            return new TextBox { Text = value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty };
        }

        /// <summary>Accepts both decimal point and decimal comma. Empty means "not set".</summary>
        public static bool TryParse(string text, out decimal? value)
        {
            value = null;
            text = text.Trim();
            if (text.Length == 0)
            {
                return true;
            }
            decimal d;
            if (!decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d))
            {
                return false;
            }
            value = d;
            return true;
        }

        void ok_Click(object sender, EventArgs e)
        {
            TextBox[] boxes = { min, max, gateMin, warnHigh, dangerHigh, warnLow, dangerLow, warnAbove, dangerAbove, warnBelow, dangerBelow };
            decimal?[] values = new decimal?[boxes.Length];
            for (int i = 0; i < boxes.Length; ++i)
            {
                if (!TryParse(boxes[i].Text, out values[i]))
                {
                    Reject(boxes[i], "\"" + boxes[i].Text + "\" is not a number.");
                    return;
                }
            }
            if (NameOf(this.variable).Length == 0)
            {
                Reject(this.variable, "Choose a variable.");
                return;
            }
            if (!values[0].HasValue || !values[1].HasValue || values[0] >= values[1])
            {
                Reject(this.min, "The scale needs a start value below its end value.");
                return;
            }
            if ((values[7] ?? values[8] ?? values[9] ?? values[10]).HasValue && NameOf(this.target).Length == 0)
            {
                Reject(this.target, "The \"above/below target\" limits need a target variable.");
                return;
            }

            gauge.Variable = NameOf(this.variable);
            gauge.Title = this.title.Text.Trim();
            gauge.Kind = (GaugeKind)Enum.Parse(typeof(GaugeKind), (string)this.kind.SelectedItem);
            gauge.Width = (int)this.width.Value;
            gauge.Height = (int)this.height.Value;
            gauge.Decimals = (int)this.decimals.Value;
            gauge.TargetVariable = NameOf(this.target);
            gauge.GateVariable = NameOf(this.gate);
            gauge.DelayMs = (int)this.delay.Value;
            gauge.Sound = (SoundMode)this.sound.SelectedIndex;
            gauge.Min = values[0].Value;
            gauge.Max = values[1].Value;
            gauge.GateMin = values[2] ?? 0;
            gauge.WarnHigh = values[3];
            gauge.DangerHigh = values[4];
            gauge.WarnLow = values[5];
            gauge.DangerLow = values[6];
            gauge.WarnAboveTarget = values[7];
            gauge.DangerAboveTarget = values[8];
            gauge.WarnBelowTarget = values[9];
            gauge.DangerBelowTarget = values[10];
            this.DialogResult = DialogResult.OK;
        }

        void Reject(Control c, string message)
        {
            MessageBox.Show(this, message, "Gauge", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            c.Focus();
        }
    }
}
