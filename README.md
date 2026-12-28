# VisualME7Logger

Graphical tools for logging real time performance statistics from VW and Audi automobiles

![Dashboard](docs/dashboard.png)

This is a fork of [sbloom82/VisualME7Logger](https://github.com/sbloom82/VisualME7Logger). It adds:

- A live dashboard with large values, dials, bars and warning colors. **F2** switches between it and the graph.
- A base dashboard that builds itself from the variables of your car.
- A fix for the graph, which could draw every point on one vertical line.

**Status:** the dashboard was tested by playing back log files and with a simulated logger. It has not been tested with the real me7-logger or on a car yet. Try it with the car standing still first.

## Documentation

- [Install](docs/INSTALL.md)
- [Building](docs/BUILDING.md)

## Install

1. Install the [.NET 10 Desktop Runtime (x64)](https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe).
2. Install the MSI from the [releases of this fork](../../releases). It is not signed, so Windows may show a warning. It replaces a VisualME7Logger that was installed from an MSI before.
3. Download the Windows zip of [me7-logger](https://github.com/nyetlabs/me7-logger/releases) and unpack it. It is a separate program and does the actual logging. **File > Set Logger Folder...** selects its folder.

[INSTALL.md](docs/INSTALL.md) has the details and file locations.

## Quick start

1. **File > Load ECU File** loads the `.ecu` file of your ECU. If you have none, **Tools > Create ECU File** makes one from the flash image.
2. **Options** sets the connection: default USB, COM port, or a log file for playback.
3. Tick the variables to log, or open **Dashboard...** and let it select the ones the gauges need. More variables can lower the sample rate.
4. **Start Log**, then **F2** for the dashboard.

To try it without a car, choose a log file in **Options** and start the log.

## Dashboard

| Key | Action |
| --- | --- |
| F2 | Switch between graph and dashboard |
| F11 | Full screen on and off |
| Esc | Leave full screen |
| F3 | Beep on and off |

Logging and the graph history continue in both views. A gauge has the color of its line in the graph.

![Graph](docs/graph-view.png)

### Base dashboard

Without a layout of your own, the dashboard shows what is available out of: engine speed, boost and its target, lambda and its target, load, exhaust temperature, knock retard per cylinder, ignition angle, injection time, wastegate duty cycle, intake air and coolant temperature, battery voltage.

- It knows several names for most values, such as `nmot_w` and `nmot`, or `wkr_0` and `dwkrz_0`. A gauge without a matching variable is left out.
- The number of knock gauges follows the engine named in the `.ecu` file. While logging it follows the logged variables.
- Cars without a wideband sensor have no measured lambda. They get the lambda target instead, titled **Lambda target**.
- Boost is absolute pressure, so about 1000 mbar means no boost.
- It sets **no warning limits**, because they depend on the engine.

It was checked with the `.ecu` files of a 1.8T and of two 2.7T engines that come with the program.

### Your own layout

**Dashboard...** in the main window edits the layout without a running log and offers every variable of the loaded `.ecu` file.

![Dashboard setup](docs/dashboard-setup.png)

- Right-click to add, edit, move, resize or remove a gauge. Types: digital, round, bar, indicator.
- The layout is stored in the profile. **Save layout as...** writes it to a `.dash.xml` file for another profile or computer, **Load layout...** reads it.
- **Default layout** brings back the base dashboard.

### Warnings

![Gauge editor](docs/dashboard-gauge.png)

- **Warning** turns the gauge amber, **Danger** red. An empty field means no limit.
- A limit is a fixed value or a distance from the target variable, such as measured lambda above desired lambda.
- *Alarms only while ... is at least* checks the limits only under load, for example. *Alarm delay* ignores shorter spikes.
- The color stays for two seconds after the value is back in range.
- The beep is off until you switch it on with **F3**. It is short and sounds once when a gauge turns red. The same gauge stays silent until it was not red for five seconds.
- Values turn grey with **NO DATA** when no new samples arrive.

The limits in the pictures only show the function. They are not verified for any engine. The dashboard does not replace knowing the safe limits of your car, and somebody other than the driver should watch it.

## Features

Integrates software commonly used to log engine performance of Audi and VW automobiles and make a graphical user interface to aid in ease of use and user experience:

- me7logger
- me7info
- ME7Check

Display real time logged data onto chart and labels.
Features:

- UI allows for easy configuration of logged variables and communication settings
- Playback from a log file
- Customize variables shown on the chart including min/max range, line color and thickness
- Display calculated values on the chart
- Zoom in and out
- Fast Forward data from log file
- Integration between chart and grid control
- Dashboard with large live values, dials, bars and warning colors

COM and default USB logging work with me7-logger. Stop sends `SIGINT` and waits so the logger can end the session. `Process.Kill` runs only if that fails. The log window shows live logger stderr in Session Output. A lone `\r` status refresh rewrites that line in place, matching the CLI. Modern me7-logger stdout and stderr are read as UTF-8 so units such as `°C` stay intact. `.ecu`, `.cfg`, and CSV are read as UTF-8 when the bytes are valid, otherwise Latin-1. `.cfg` is written as UTF-8. Known GUI gaps: FTDI flags `-f`/`-S`/`-D`/`-L` are rejected, and `Log started at:` uses the Windows locale date format.

![Measurements](docs/measurements.png)
![Options](docs/options.png)
![Expressions](docs/expressions.png)
![Graphdata](docs/graphdata.png)
![Profiles](docs/profiles.png)
![Example Graph](docs/graph1.png)
![Example Graph](docs/graph2.png)

Extras:

Checksum validation:

![Checkums](docs/checksum.png)

EEProm Tools:

Read/Write/Clone VIN, IMMO AND SKC as well as Checksum correction and Death Code Fix.

![EEPROM](docs/eeprom.png)

## Credits and license

VisualME7Logger is by [sbloom82](https://github.com/sbloom82/VisualME7Logger) and its contributors. This fork keeps its license, the [Microsoft Public License](license.md). [me7-logger](https://github.com/nyetlabs/me7-logger) is a separate project with its own license and is not included.
