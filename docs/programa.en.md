# The clock's program

[Español](programa.md)

It is `src/Perihelio.Device`: the same interface as the simulator, but drawn straight onto the device's screen, without a
desktop. It is made for Linux and for the kernel adapted to this clock that
[How it will be installed](instalacion.en.md) talks about.

> It has not been started on the clock yet. What this page says about the device comes from that kernel's description of it.

## Where everything comes from

| What | From where | If it is missing |
|---|---|---|
| Screen | `/dev/fb0`, 32 bits. It is mounted upright and the program turns the picture | It does not start |
| Touch and buttons | everything in `/dev/input` | It looks again every 3 seconds |
| Brightness | `/sys/class/backlight`. It only has 16 steps | It does not change |
| Light in the room | `/sys/bus/iio`. It is off at first and the program turns it on | Brightness is only set by hand |
| Sound | ALSA, `default` output | The radio says so; the alarm still shows and keeps trying |
| Wifi name | the `iw dev` command | It is not shown |
| Whether the time is right | what the kernel says, whichever program sets the time | It warns that the time has not been checked |

That kernel only describes the volume buttons. Where the mute one is still has to be found out.

## What the Linux needs

- `ffmpeg`, `iw`, ALSA (`libasound2`), `libfontconfig1`, OpenSSL, `ca-certificates` and `tzdata`. Those are their names on Debian
  and Ubuntu, or close to it. .NET is not needed: it is included.
- A program that sets the time over the internet, such as `systemd-timesyncd`, because the clock loses it without power.
- Wifi already set up. It cannot be done from the screen yet.
- ALSA's `default` output with mixing, which is the usual, and the speaker turned on and not muted.
- Permission to use everything in the table. The easiest way is to run it as administrator.

If the system is on universal time, which is how an unconfigured Linux comes, the program uses mainland Spain's time. For
another zone, change `/etc/localtime`.

## Building it

```powershell
dotnet publish src/Perihelio.Device -c Release -r linux-arm64 -o publicado
```

What it leaves in `publicado` goes on the clock in `/opt/perihelio/versiones/0.3.0` (with its number), next to
[`arranque.sh`](../dispositivo/arranque.sh) and a file called `estado` that says which one is in use:

```text
/opt/perihelio/arranque.sh
/opt/perihelio/estado                      actual=0.3.0
/opt/perihelio/versiones/0.3.0/Perihelio   executable
```

The system has to run `arranque.sh` when it starts. From then on it [updates itself](actualizaciones.en.md). Alarms, the city
and settings are stored in `/var/lib/perihelio`.

## Trying it without the clock

`tests/linux/probar.sh` starts the built program on any Linux, with the device's files imitated in a folder
(`PERIHELIO_RAIZ`). It swipes, presses a button, turns the light off and waits for an alarm to ring. It saves a picture of each
step and what was heard. GitHub does it on every change, on the same kind of processor as the clock's.
