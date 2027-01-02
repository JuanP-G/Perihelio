<p align="center"><img src="docs/logo.svg" alt="" width="96"></p>

<h1 align="center">Perihelio</h1>

<p align="center">A lightweight home-made system for the Xiaomi Mi Smart Clock: time, weather, alarms and radio.</p>

<p align="center">
  <a href="https://github.com/JuanP-G/Perihelio/actions/workflows/pruebas.yml"><img src="https://github.com/JuanP-G/Perihelio/actions/workflows/pruebas.yml/badge.svg?branch=main" alt="Tests"></a>
  <a href="https://github.com/JuanP-G/Perihelio/releases/latest"><img src="https://img.shields.io/github/v/release/JuanP-G/Perihelio" alt="Latest version"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/JuanP-G/Perihelio" alt="MIT licence"></a>
</p>

<p align="center"><a href="README.md">Español</a> · <a href="docs/manual/perihelio-manual.en.pdf"><b>Technical manual (PDF)</b></a> · <a href="docs/uso.en.md">How to use it</a> · <a href="CONTRIBUTING.en.md">Contributing</a></p>

![The main screen: 10:09, 12 degrees and an alarm at 7:30](docs/manual/img/hora.png)

Perihelio replaces the clock's Android (model **X04G**) with a minimal Linux and an interface written from scratch. No accounts, no
assistant, and the microphones are not used.

"Perihelio" is Spanish for perihelion, the point where the Earth passes closest to the Sun, in early January. In Spanish
"tiempo" means both time and weather, and this clock shows both.

The clock's interface is in Spanish only, so that it takes as little space as possible, and so are the code comments and the release
notes. The documentation is also in English so that anyone can understand the project and fork it.

| | |
|---|---|
| ![The panel with brightness, volume and shortcuts](docs/manual/img/panel.png) | ![The radio, with the list of stations](docs/manual/img/radio.png) |
| ![The weather by hours](docs/manual/img/tiempo.png) | ![The time in red on black](docs/manual/img/a-oscuras.png) |

## What it does

- **Time and weather**, with a sky that changes with your city's.
- **Radio**: over 900 Spanish stations, with favourites, search and a sleep timer.
- **Alarms**, one-off or by weekday, with seven tones or a station.
- **Automatic brightness** and a red night mode that ends when you get up.
- **It updates itself over wifi**, with signed versions, and goes back if one fails.
- **It survives power cuts**: the system works in memory and is never left half written.

The details are in [How to use it](docs/uso.en.md).

## Status

It works on a real clock: screen, touch, wifi, radio, alarms and updates. Starting by itself when the power returns is tested on an
emulated clock and has yet to be tried on the real one.

> **Do not use it as your only alarm clock.** The clock has no battery: without power it does not ring.

Next comes a month calendar and, later on, Google Calendar's events. The whole list is in the manual.

## Try it on a PC

You do not need the clock. With the .NET 10 SDK and, for the radio, `ffmpeg`:

```powershell
dotnet run --project src/Perihelio.Desktop
```

The clock opens in a window, with controls to simulate the light, the buttons, the weather and an update. It plays through the speakers.

## Putting it on a clock

It is written by cable the first time, without opening the clock. **It can leave the clock unable to start**, so the steps go in order and
the first is the backup:

1. [Backing up the clock](docs/copia.en.md), which only reads.
2. [The first test](docs/prueba.en.md), with the rehearsal and the unlocking.
3. [Perihelio on the clock](docs/sistema.en.md).

There are no images to download: they contain Xiaomi's kernel, and each one is built from its own clock's backup.

## Documentation

| Document | What for |
|---|---|
| [**Technical manual**](docs/manual/perihelio-manual.en.pdf) | The whole system explained: startup, data, program, security, tests and decisions |
| [How to use it](docs/uso.en.md) | Gestures and features |
| [What is inside the clock](docs/aparato.en.md) | The parts and what has been measured |
| [The system](docs/sistema.en.md) and [the program](docs/programa.en.md) | What each partition holds and where each piece of data comes from |
| [How it is installed](docs/instalacion.en.md) | The options there were and how to go back |
| [Updates](docs/actualizaciones.en.md) | How they work, the signature and how to publish one |
| [Release notes](NOVEDADES.md) | What each version brings (in Spanish) |
| [Security](SECURITY.md) and [licences](docs/licencias.en.md) | How to report a flaw and whose each part is |

## Making your own version

You can fork it and change whatever you like: the licence is [MIT](LICENSE). Before installing it on a clock,
**change where it updates from**. Otherwise your clock will download this repository's version and wipe out your changes.
There are two things to change:

1. In `Directory.Build.props`, put your repository in `UpdateRepository`.
2. In `src/Perihelio.Core/Updates/claves.txt`, delete any keys and create your own, as explained in
   [Updates](docs/actualizaciones.en.md).

## Licence

The code is [MIT](LICENSE). What it uses keeps [its own](docs/licencias.en.md). This project is not affiliated with Xiaomi.
