# The clock's program

[Español](programa.md)

It is `src/Perihelio.Device`: the same interface as the simulator, but drawn straight onto the device's screen, without a
desktop. It works with Xiaomi's original kernel, the one in [the clock's system](sistema.en.md), and with the modern kernel that
[How it will be installed](instalacion.en.md) talks about.

> It has not been started on the clock yet. What is said of the original kernel was measured with [the first test](prueba.en.md);
> what is said of the modern one comes from its description of the device.

## Where everything comes from

| What | From where | If it is missing |
|---|---|---|
| Screen | `/dev/fb0`, 32 bits. It is mounted upright and the program turns the picture. If two fit, it draws on the hidden one | It does not start |
| Touch and buttons | everything in `/dev/input` | It looks again every 3 seconds |
| Brightness | `/sys/class/backlight`, with 16 steps, or `/sys/class/leds/lcd-backlight`, with 255, on the original | It does not change |
| Light in the room | `/sys/bus/iio`, or the driver's `als` file on the original. It is off at first and the program turns it on | Brightness is only set by hand |
| Sound | ALSA, `default` output | The radio says so; the alarm still shows and keeps trying |
| Wifi | `wpa_supplicant`, through `/run/wpa_supplicant/red` | It shows as off |
| Whether the time is right | what the kernel says, whichever program sets the time | It warns that the time has not been checked |

The modern kernel only describes the volume buttons. On the original, the mute one is 248.

## What the Linux needs

- With Alpine on 32-bit ARM, also [`llamadas.c`](../dispositivo/sistema/llamadas.c), which explains why.
- `ffmpeg`, ALSA (`libasound2`), `libfontconfig1`, OpenSSL, `ca-certificates` and `tzdata`. Those are their names on Debian
  and Ubuntu, or close to it. .NET is not needed: it is included.
- A program that sets the time over the internet, such as `systemd-timesyncd`, because the clock loses it without power.
- `wpa_supplicant` running, with `update_config=1` and the interface linked as `red` in `/run/wpa_supplicant`, and something
  that asks for an address once connected. Without that the network cannot be chosen from the screen.
- ALSA's `default` output and the speaker turned on and not muted.
- Permission to use everything in the table. The easiest way is to run it as administrator.

If the system is on universal time, which is how an unconfigured Linux comes, the program uses mainland Spain's time. For
another zone, change `/etc/localtime`.

## Building it

For the clock, `tools/sistema/sistema.py` does everything: [Perihelio on the clock](sistema.en.md). By hand, for another Linux
(to package an update for the clock, with `-r linux-musl-arm`):

```powershell
dotnet publish src/Perihelio.Device -c Release -r linux-arm64 -o publicado
```

What it leaves in `publicado` goes in a `.zip`, with no folder around it, next to a file called `estado` that says which one is
in use:

```text
/datos/programa/estado                 actual=0.3.0
/datos/programa/versiones/0.3.0.zip    what was in publicado
```

When it starts, the system has to run [`arranque.sh`](../dispositivo/arranque.sh), and again every time it ends:
`arranque.sh /datos/programa /opt/perihelio/versiones`. The second folder is where the package is opened, ideally in memory. From
then on it [updates itself](actualizaciones.en.md). Alarms, the city and settings are stored in `/var/lib/perihelio`.

## Trying it without the clock

`tests/linux/probar.sh` starts the built program on any Linux, with the device's files imitated in a folder
(`PERIHELIO_RAIZ`). It swipes, presses a button, turns the light off and waits for an alarm to ring. It saves a picture of each
step and what was heard. GitHub does it on every change, on the same kind of processor as the clock's.
