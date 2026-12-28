using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VisualME7Logger.Dashboard
{
    /// <summary>Edits the layout without a running log, with every variable of the loaded .ecu file on offer.</summary>
    public class DashboardSetupForm : Form
    {
        public DashboardLayout Result { get { return this.view.GaugeLayout; } }

        readonly DashboardView view = new DashboardView();

        public DashboardSetupForm(DashboardLayout layout, Func<IEnumerable<DashboardVariable>> variables, Func<string, Color?> graphColor, int cylinders)
        {
            this.Text = "Dashboard setup - right-click to add or change gauges";
            this.ClientSize = new Size(1100, 680);
            this.StartPosition = FormStartPosition.CenterParent;
            this.MinimizeBox = false;

            this.view.Dock = DockStyle.Fill;
            this.view.VariableSource = variables;
            this.view.GraphColor = graphColor;
            this.view.Cylinders = cylinders;
            this.view.EmptyText = string.Empty;
            this.view.GaugeLayout = layout;
            this.view.SetStatus("SETUP - values appear while logging", true);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            Button cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            Button ok = new Button { Text = "OK", AutoSize = true, DialogResult = DialogResult.OK };
            Button add = new Button { Text = "Add gauge...", AutoSize = true };
            add.Click += delegate { this.view.AddGauge(); };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(add);
            this.CancelButton = cancel;

            this.Controls.Add(this.view);
            this.Controls.Add(buttons);
        }
    }
}
