# Wifi Warning

A tray utility for the race-timing laptop. It watches for **more than one active network
adapter** and puts an unmissable red banner across the bottom of the screen when it finds one,
because Ethernet + Wi-Fi at the same time can send timing traffic down the wrong route.

## Why "more than one adapter" and not "Wi-Fi is on"

The two-adapter rule makes the app self-silencing away from the track:

| Situation | Adapters up | Result |
|---|---|---|
| Timing, Wi-Fi disabled | Ethernet | silent |
| Timing, forgot to disable Wi-Fi | Ethernet + Wi-Fi | **warning** |
| Both holding a default gateway | Ethernet + Wi-Fi | **critical** (pulsing) |
| Normal laptop use at home | Wi-Fi | silent |

It also catches USB tethering, a second NIC, and anything else that quietly brings up a
second route — not just Wi-Fi.

## What it does

- **Banner** — borderless red strip along the bottom of the primary screen, always on top,
  never takes focus from Lynx, absent from Alt-Tab and the taskbar. Carries a
  **Disable Wi-Fi** button.
- **Lynx pre-flight** — when `Lynx.exe` starts while adapters are conflicting, a modal dialog
  interrupts with the adapter list and the same one-click fix.
- **Tray icon** — green / red / grey dot. Its real job is proving the monitor is still
  running; a warning-only app that has crashed looks identical to one reporting all-clear.

## Elevation

The app runs **unelevated**, so autostart never triggers UAC. Disabling an adapter needs admin
rights, so clicking **Disable Wi-Fi** shells out to an elevated `netsh` and you get a single
UAC prompt at that moment.

## Detection

Adapter state is read from `GetIfTable2`, not `NetworkInterface`. Only `MIB_IF_ROW2.AdminStatus`
distinguishes *disabled in Network Connections* from *enabled but not connected to anything* —
and the second one is exactly what needs catching. Default-gateway data still comes from
`NetworkInterface`, joined on the interface GUID.

An adapter counts toward the tally when it is admin-enabled, hardware-backed with a physical
connector, not a loopback/tunnel, and not matched by `ExcludedAdapterPatterns`.

Changes are picked up from `NetworkChange` events plus a 3-second poll, because enabling or
disabling an adapter does not reliably raise either event.

## Build and run

```
dotnet build
dotnet test
dotnet run --project src/WifiWarning.App
```

Output lands in `src/WifiWarning.App/bin/Debug/net10.0-windows/WifiWarning.exe`.

### Command-line flags

| Flag | Effect |
|---|---|
| `--diagnose` | Writes an adapter report to the temp folder and opens it, then exits |
| `--test-banner` | Shows a synthetic banner for 15 seconds so you can confirm it is visible |

Both are also on the tray menu.

## Configuration

`wifiwarning.config.json` sits next to the executable and is created on first run. Tray →
**Open config file...**. Restart after editing.

| Key | Default | Notes |
|---|---|---|
| `ExcludedAdapterPatterns` | Hyper-V, WSL, Zscaler, Bluetooth, ... | Case-insensitive substring against name *and* description |
| `WatchedProcesses` | `["Lynx"]` | `.exe` optional |
| `BannerPosition` | `Bottom` | or `Top` |
| `BannerHeight` | `46` | DPI-scaled |
| `BannerOnAllMonitors` | `false` | |
| `AdapterPollSeconds` | `3` | |
| `ProcessPollSeconds` | `2` | |
| `SnoozeMinutes` | `15` | Tray **Snooze** length; also pre-fills **Snooze for...** (1–1440 minutes) |

A blank string in `ExcludedAdapterPatterns` is ignored rather than matching every adapter —
that would silence the app permanently, which is the worst failure available to it.

### Tuning the exclusion list

Run `--diagnose`. It lists every interface, whether it was counted, and why. The timing laptop
has a Zscaler adapter, a Bluetooth PAN adapter, three USB Wi-Fi dongles and a stack of WFP/QoS
filter pseudo-interfaces; all but the real NICs are filtered automatically by the
physical-connector flag. If something still gets through, paste part of its name or description
into the config.

## Startup

Tray → **Start with Windows** writes to `HKCU\...\CurrentVersion\Run`. No elevation needed.

## Layout

```
src/WifiWarning.Core    detection + rules, no UI, fully unit-tested
src/WifiWarning.App     WPF banner, dialog, tray icon
tests                   92 tests
```

`AdapterEvaluator` is deliberately pure — no I/O, no clock, no statics. Every rule that decides
whether you get warned is decided there and tested directly against adapter fixtures modelled
on the real machine.
