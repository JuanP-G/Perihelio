<img src="docs/logo.svg" alt="" width="96">

# Perihelio

[Español](README.md)

**Perihelio** is a home-made system for a Xiaomi Mi Smart Clock (model X04G): an interface written from scratch that works on a PC first
and will go on the clock later.

"Perihelio" is Spanish for perihelion, the point where the Earth passes closest to the Sun, in early January. In Spanish
"tiempo" means both time and weather, and this clock shows both. It is also what the logo draws when it starts: the
Earth goes round once and stops there.

The clock's interface is in Spanish only, so that it takes as little space as possible, and so are the code comments and
the release notes. The documentation is also in English so that anyone can understand the project and fork it.

## Try it on a PC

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

## Gestures

| Where | Gesture | What it does |
|---|---|---|
| The time | down | Opens the panel: brightness, volume, radio, night, alarms and settings |
| Another page | down from the top edge | The same |
| The panel | up | Closes it |
| The time | left | Radio |
| The time | right | Alarms |
| Radio and the other pages | right | Goes back (in Alarms, left) |

After a minute without touching anything it goes back to the time.

## What it does so far

- Time, date and next alarm. The sizes, the colours and the movement of "Partly cloudy" were measured from a photo and a
  video of the original clock; the other skies follow the same style.
- The weather of a city chosen from a list of 52. Tapping the temperature shows the next 16 hours and 7 days. It comes from
  [open-meteo.com](https://open-meteo.com), free for personal use and without an account. It only receives the
  coordinates of the centre of that city.
- A background that follows the weather, by day and by night: sun, clouds, fog, drizzle, rain, snow and storm. At
  night, red on black and still.
- Brightness that follows the light in the room, or set by hand. With automatic on, moving the bar makes it a bit brighter
  or dimmer and it keeps adjusting itself. A change of light counts once it lasts 4 seconds: a hand or a car's headlights do
  not move it. By hand it
  remembers two levels, one for day and one for night. At night it never goes above 20 %, or whatever is chosen in
  Settings, and a full bar means that maximum. Night goes by the hours, from 23:00 to 7:00 unless they are
  changed. From the second one on it ends as soon as there is light, and in the dark it goes on for up to five hours more.
- Radio: more than 900 Spanish stations by style and by region, with search, favourites and "Apagar más tarde" (turn
  off later) to fall asleep to it (from 15 minutes to 2 hours). The list is in `src/Perihelio.Core/Radio/emisoras.txt`, one
  per line. It comes from the public directory [radio-browser.info](https://www.radio-browser.info), and every station
  was checked to be sending sound. The clock connects directly to the station, not through the directory. Addresses
  change without notice, so some will stop working. Some play an advert when you connect.
- One-off alarms or alarms by day of the week, which can be snoozed for 9 minutes. With the buttons too: volume snoozes,
  mute stops. Each one rings with one of seven tones or with a radio station; if the radio does not work, the tone rings.
  Tones are generated on the clock, so they do not need internet, and they get louder gradually. They can be tried with the radio on, which goes
  quiet for a moment. It has its own volume,
  never below 20 %, and it stops the radio.
- The buttons, when no alarm is ringing: volume is volume, and mute stops the radio.
- Settings: screen, wifi, alarm volume, city, updates and what goes out to the internet.
- Updates over wifi: it checks this repository for a new version, verifies the signature, installs it at night and goes
  back to the previous one if it does not start. How it works and how to publish one:
  [Updates](docs/actualizaciones.en.md).
- The logo is drawn when it starts and gives way to the time after a couple of seconds. It is skipped if an alarm is
  ringing. Whatever shows before that, while the device loads, is still Xiaomi's: that part of the boot is left alone.
- A warning when the time may be wrong, because the clock has no battery.

## What is missing before trusting it as an alarm clock

- Surviving a power cut, which is a normal event for a clock without a battery. Today, if the power goes:
  - an alarm whose time passes while it is off only rings when it comes back if that was less than 10 minutes ago;
  - a snoozed one is forgotten if more than 10 minutes have passed since its time;
  - a one-off alarm is lost if the cut comes while it was already ringing.
- Deciding what an alarm does when the time has not been checked. Today it rings anyway.

## What else is missing

- **Always starting Perihelio**, also when the power comes back. It is in the [system](docs/sistema.en.md) now and works on an
  imitated clock; it has yet to be used on the real one.
- **A calendar** of the month and, later on, with Google Calendar's events.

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

## Making your own version

You can fork it and change whatever you like: the licence is [MIT](LICENSE). Before installing it on a clock,
**change where it updates from**. Otherwise your clock will download this repository's version and wipe out your changes.
There are two things to change:

1. In `Directory.Build.props`, put your repository in `UpdateRepository`.
2. In `src/Perihelio.Core/Updates/claves.txt`, delete any keys and create your own, as explained in
   [Updates](docs/actualizaciones.en.md).

## The device

| | |
|---|---|
| Processor | MediaTek MT8167, 4 Cortex-A35 cores at 1.5 GHz |
| Memory | 1 GB of RAM, 4 GB of storage |
| Screen | 4", 800×480, touch |
| Sound | one speaker, two microphones |
| Connection | 2.4 GHz wifi, Bluetooth 5.0, micro-USB (power and data) |
| Sensors and buttons | light and proximity; volume +, volume − and mute |
| Battery | none: without power it loses the time |

That is why the background moves with as few frames as possible (10 to 20 per second, and none when the sky is clear, in
the dark, under the panel or on another page). The tests write what each sky costs on the PC to `capturas/coste.txt`.
That does **not** prove it will run smoothly on the clock: it has to be measured there and, if needed, the frames lowered
in `SkyView.FramesPerSecond`.

The interface's animations (pages, tabs, buttons and icons) last tenths of a second and none of them repeats, so they
cost nothing at rest. They are in `Transitions.axaml` and `Touch/Motion.cs`; the time each frame takes on the PC is
written to `capturas/coste-movimientos.txt`. If they stutter on the clock, some must be removed or shortened.

## Next steps

1. [Backing up the clock](docs/copia.en.md), which only reads.
2. [What is inside](docs/aparato.en.md): parts, booting and what is still unknown.
3. [The first test](docs/prueba.en.md), which already worked on the clock.
4. [Perihelio on the clock](docs/sistema.en.md), already working in tests.
5. [How it will be installed](docs/instalacion.en.md): by cable the first time, over wifi afterwards.

This project is not affiliated with Xiaomi.
