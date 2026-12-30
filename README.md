# MouseBattery

A small Windows tray app that shows the battery level of a Razer wireless mouse.

![MouseBattery's menu with the DPI choices open, its tray icon and a battery reading](screenshot.png)

The menu, tray icon and reading, enlarged and placed together.

## Features

- Shows battery percentage and charging status in the system tray
- Notifies you when the battery drops to 15% or lower
- Changes DPI from the tray menu, including a custom value (100 to 35000)
- Changes the polling rate from the tray menu
- Can start with Windows

## Requirements

- Windows with .NET Framework 4.x
- A Razer wireless mouse. Not every model has been tested.

## Usage

1. Download `MouseBattery.exe` and run it. There is no installer.
2. Right-click the tray icon for DPI, polling rate, **Refresh now**, **Start with Windows** and **Exit**.

If it shows no reading, the mouse may be asleep or turned off. Move it, then choose **Refresh now**.

The app isn't code-signed, so Windows may show a SmartScreen warning the first time you run it.

## Build from source

Run `build.bat`. It uses the C# compiler that comes with .NET Framework, so there is nothing else to install. The app is a single file, `MouseBattery.cs`.

## Privacy

The app has no network code. If you turn on **Start with Windows**, it adds one entry to your user startup settings in the registry.

## Uninstall

Turn off **Start with Windows**, choose **Exit**, then delete the file.

---

Not affiliated with or endorsed by Razer.
