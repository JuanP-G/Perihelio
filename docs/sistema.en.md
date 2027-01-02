# Perihelio on the clock

[Español](sistema.md)

A complete system of its own: Xiaomi's original kernel, a minimal Linux (Alpine, 81 MB unpacked) and Perihelio. Nothing of Android is
left running.

> **Being tested.** It already boots on a real clock, where it joins the wifi, sets the time and plays the radio.

## Where it goes

| Area | What it holds |
|---|---|
| `recovery`, 16 MB | The original kernel, [`inicio.c`](../dispositivo/inicio.c), BusyBox and [`arranque.sh`](../dispositivo/sistema/arranque.sh) |
| `cache`, 128 MB | The compressed system with its checksum, Perihelio in its package, the alarms, the settings, the wifi and the last known time. Android used it for temporary downloads |

Xiaomi's system stays whole in its own areas. **This is a rehearsal**: Perihelio only starts with volume + and volume − held down while
plugging in the charger. Plugged in without pressing anything, or after a power cut, Xiaomi starts and puts its recovery back. Making it
permanent will be another step.

## How it starts

1. The kernel runs `inicio.c`, which creates the files in `/dev`, turns the screen on and writes down what happens.
2. `arranque.sh` opens `cache`, checks the system's checksum and unpacks it into memory. It is never written over, so a power cut
   cannot leave it half done.
3. Another [`arranque.sh`](../dispositivo/arranque.sh) opens Perihelio, in whichever version is due: [Updates](actualizaciones.en.md). If it closes, it is opened again. If it fails three times in a row, it rests for a minute and shows the reason.

## What is missing

- **Power cuts.** The alarm already rings on time on the clock, but it is missed if the power is out. Until that changes, **do not use
  it as your only alarm clock.**
- **Updates over wifi.** They are included now, but have yet to be used on the clock.

It does protect itself from **heat**: above 85 °C in three readings in a row, it switches off. Xiaomi's kernel can do it too, but a program of Android sets the
limits, and it is not here.

## The wifi

A few seconds after Perihelio opens, [`wifi.sh`](../dispositivo/sistema/raiz/wifi.sh) turns it on, which takes about a minute:

1. It loads Xiaomi's drivers, read from their areas with no way to write to them.
2. It opens `wpa_supplicant`, which runs the connection. The network and the password are chosen in Ajustes → Wifi.
3. Once connected, [`red.sh`](../dispositivo/sistema/raiz/etc/perihelio/red.sh) asks for an address and sets the time.

- It only sees **2.4 GHz** networks, with WPA2 or no password. WPA3-only networks do not work.
- The password is not stored as typed, only the key that comes from it. **That key also opens the network**, and it is in `cache`
  and in the copies in `copias/prueba`: do not share them.
- Neither network names nor addresses are written in the notes.
- If two starts in a row are cut short while it turns on, the next one leaves it off, in case it is what restarts the clock.

## What you need

- The [backup](copia.en.md) and steps 1 to 3 of [the first test](prueba.en.md): the clock has to be unlocked.
- To build it: the Android SDK with the NDK and `platform-tools`, .NET 10, Pillow and Python.

## The steps

| Step | Command | What it writes | Connections |
|---|---|---|---|
| Download the Alpine packages | `python tools\sistema\bajar.py` | Nothing: on the PC | 0 |
| Build the images | `python tools\sistema\sistema.py` | Nothing: on the PC | 0 |
| Flash it | `python tools\prueba\grabar.py sistema` | `cache`, then `recovery` | 3 |
| Switch it on | Hold volume + and volume − while plugging in the charger | Its data, in `cache` | 0 |
| Get the notes out | `python tools\prueba\grabar.py registro` | Nothing | 1 |
| Remove it | `python tools\prueba\grabar.py reponer` | The original recovery and what was in `cache` | 3 |

- Each read of `cache` takes about four minutes, so flashing takes around a quarter of an hour.
- Whatever is in `cache` is saved before writing, so it can be put back as it was.
- Flashing it again keeps the alarms, the settings and the wifi, if the version that was there already saved them. They are saved every minute.
- The notes contain the serial number. They stay in `copias/prueba`, which is not uploaded.

## How it is tested

`tests/sistema/prueba_arranque.py` boots both images with [QEMU](https://www.qemu.org), with no window or sound. It checks that the time
shows, that it changes with nobody touching it, that a finger pulls the panel down, that it survives losing power suddenly, that it says so when the system is badly flashed, and
that it joins a wired network, gets an address, sets the time, opens a station and keeps the settings, and that the clock carries on without the wifi chip. It also checks that `cache` is formatted properly.

It uses Alpine's kernel, not the clock's. **It says nothing about the wifi, the speaker, the brightness or how smooth it is**: only the
clock can tell.

`tests/sistema/prueba_actualizar.py` updates it over the network from the PC: it discards a version that does not work and keeps a good
one, also after a power cut.

The Alpine packages are listed with their version and checksum in [`piezas.txt`](../tools/sistema/piezas.txt).
