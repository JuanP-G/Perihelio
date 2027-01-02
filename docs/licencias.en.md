# Licences of what it uses

[Español](licencias.md)

The code in this repository is [MIT](../LICENSE). Everything on this page belongs to others and keeps its own licence.

## What is in the downloadable package

Each release's `.zip` carries the compiled Perihelio together with:

| Part | Licence |
|---|---|
| [.NET 10](https://github.com/dotnet/runtime) | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | MIT |
| [SkiaSharp and HarfBuzzSharp](https://github.com/mono/SkiaSharp) | MIT |
| [Skia](https://skia.org) | BSD-3-Clause |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | MIT |
| [Inter](https://github.com/rsms/inter) | OFL-1.1 |

## What the clock's system carries

The system is built on each person's PC from [Alpine Linux](https://alpinelinux.org) packages, downloaded from its servers. **They are not
distributed here.** The whole list, with versions and hashes, is in [`piezas.txt`](../tools/sistema/piezas.txt). The main ones:

| Package | Licence declared by Alpine |
|---|---|
| `ffmpeg` | GPL-2.0-or-later, LGPL-2.1-or-later |
| `busybox` | GPL-2.0-only |
| `bash`, `readline` | GPL-3.0-or-later |
| `alsa-lib`, `alsa-utils` | LGPL-2.1-or-later, GPL-2.0-or-later |
| `wpa_supplicant` | BSD-3-Clause |
| `openssl` (`libssl3`, `libcrypto3`) | Apache-2.0 |
| `musl` | MIT |
| `ca-certificates-bundle` | MPL-2.0, MIT |
| `tzdata` | Public domain |

If you distribute a built image, you have to comply with those licences. The GPL ones require offering those programs' source code too.

## What belongs to Xiaomi and MediaTek

The kernel, the wifi drivers and firmware, the bootloader and the original system **are not here and cannot be downloaded from this project**.
The tools take them from the backup each person makes of their clock. Do not distribute images that contain them.

## Data

- **Weather**: [Open-Meteo](https://open-meteo.com), CC BY 4.0. Its free service is for non-commercial use.
- **Stations**: the starting list is from [radio-browser.info](https://www.radio-browser.info). What you hear belongs to each station.

## Tools

[mtkclient](https://github.com/bkerler/mtkclient), [UsbDk](https://github.com/daynix/UsbDk) and [QEMU](https://www.qemu.org) are installed separately, each with its own licence.
