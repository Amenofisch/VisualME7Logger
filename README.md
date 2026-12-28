# VisualME7Logger

Graphical tools for logging real time performance statistics from VW and Audi automobiles

## Documentation

- [Building](docs/BUILDING.md)
- [Install](docs/INSTALL.md)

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

## Dashboard

Press **F2** in the log window to switch between graph and dashboard. Logging and the graph history continue in both views. **F11** toggles full screen.

- Right-click to add, edit, move, resize or remove a gauge. Types: digital, round, bar, indicator.
- **Dashboard...** in the main window edits the same layout without a running log. It offers every variable of the loaded `.ecu` file and can select the ones you use for logging.
- Limits per gauge: fixed values, or distance from a target variable such as desired lambda. Optional: check them only while another variable is above a value, and only after a delay. The tile turns amber or red and stays that way for two seconds after the value is back in range.
- Alarm sound per gauge: off, danger only (default), or warning and danger. The danger tone repeats while the alarm lasts, also in the graph view. **F3** mutes all sounds until the log window is closed. Right-click to test the tones.
- No limits are set by default. They depend on the car.
- Values turn grey with **NO DATA** when no new samples arrive.
- The layout is stored in the profile. **Save layout as...** writes it to a file for another profile or computer.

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
