# Contributing

[Español](CONTRIBUTING.md)

Thanks for looking at the project. This is what you need to change something without breaking anyone's clock.

## Setting up the PC

You need the .NET 10 SDK and, for the radio, the `ffmpeg` program installed.

```powershell
dotnet run --project src/Perihelio.Desktop
```

The clock opens in a window, with controls next to it to simulate the light in the room (or a sensor that does not
work), the three buttons, time passing, a time that has not been checked, a complete update and every kind of sky.
**It plays real sound** through the PC's speakers: the radio and the alarm too. The mouse acts as a finger. Alarms, city
and settings are stored in `%LOCALAPPDATA%\Perihelio`.

To see an update: choose what will happen under "Actualizaciones" (Updates), press "Abrir su pantalla" (Open its
screen), then "Buscar" (Search) and "Instalar" (Install). "Ir a las 3 de la madrugada" (Go to 3 a.m.) does everything on
its own and restarts. It runs the same code the clock will use, with a fake GitHub and in a temporary folder.

## How it is organised

| Folder | What is in it |
|---|---|
| `src/Perihelio.Core` | Alarms, weather, radio, sound, settings, light, updates and the list of what the device must provide (`IClockHardware`, `ISpeaker`). No screen. |
| `src/Perihelio.UI` | The interface: one view per page in `Views`, gestures in `Touch` and shared sizes in `Theme.axaml`. It does not know whether it is on a PC or on the clock. |
| `src/Perihelio.Desktop` | The PC simulator. |
| `src/Perihelio.Device` | The [clock's program](docs/programa.en.md), for Linux. |
| `tools/Perihelio.Publish` | Packages and signs versions. |
| `tools/copia` | The assistant for the clock's [backup](docs/copia.en.md), for Windows. |
| `tools/prueba` | Builds the [first test](docs/prueba.en.md), and writes both the test and the system to the clock. |
| `tools/sistema` | Builds the [clock's system](docs/sistema.en.md): original kernel, minimal Linux and Perihelio. |
| `dispositivo` | What starts on the clock before Perihelio, the first test's program and the script that goes back if a version fails. |
| `actualizacion` | The signed file the clocks look at. It appears when the first version is prepared. |
| `tests/Perihelio.Tests` | Tests. They also save captures of every screen in `bin/Debug/net10.0/capturas`. |
| `tests/sistema` | Boots the complete system on an ARM device imitated with QEMU. |
| `tests/linux` | Starts the clock's program on any Linux, with the device imitated. |

```powershell
dotnet test
```

On Windows, the tests of the start script use the `sh` that comes with Git.

## Before sending a change

1. Run `dotnet test`. The tests save captures of every screen: if you change the interface, look at them.
2. If you touch `tools/copia` or `tools/prueba`, also run `python tests/copia/prueba_copia.py` and `python tests/prueba/prueba_grabar.py`.
3. If you touch what starts on the clock, run `python tests/sistema/prueba_arranque.py`. It needs QEMU and a clock's backup; if you have none, say so in the pull request.
4. Change the documentation together with the code, in Spanish and English. If the way something works changes, the manual too.

GitHub repeats the PC ones on every change, on an ARM processor.

## Rules

- **The interface, comments and commits are in Spanish.** Pull requests and issues can be in English too.
- **Light above all.** A new library or an animation that never stops has to be worth its cost.
- **Rules go in `Core`, with no screen**, each with its test. What belongs to the device goes in `Device`, behind an interface.
- **Nothing that writes to the clock outside the allowed partitions.** They are in `WRITABLE`, in `tools/prueba/grabar.py`.
- **Say how far you tested it**: on the PC, on the emulated clock or on a real one.
- **Never upload** clock backups, Xiaomi's files, serial numbers, network addresses or keys.

## Performance

The clock has no usable graphics chip: the processor draws every pixel. That is why the background moves with as few frames as possible (10 to 20 per second, and none when the sky is clear, in
the dark, under the panel or on another page). The tests write what each sky costs on the PC to `capturas/coste.txt`.
That does **not** prove it will run smoothly on the clock: it has to be measured there and, if needed, the frames lowered
in `SkyView.FramesPerSecond`.

The interface's animations (pages, tabs, buttons and icons) last tenths of a second and none of them repeats, so they
cost nothing at rest. They are in `Transitions.axaml` and `Touch/Motion.cs`; the time each frame takes on the PC is
written to `capturas/coste-movimientos.txt`. If they stutter on the clock, some must be removed or shortened.

## The manual

It is in `docs/manual`, in LaTeX. Building it needs MiKTeX or TeX Live. From that folder, three times so that the contents settle:

```powershell
pdflatex perihelio-manual.en.tex
```

When you change it, commit the PDF too and note the edition in the "Document history" table.
