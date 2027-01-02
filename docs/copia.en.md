# Backing up the clock

[Español](copia.md)

Everything on this page **only reads**: it changes nothing on the clock. It is what makes it possible to go back, because
Xiaomi offers no download of the X04G's system. It also keeps data only your unit has (its wifi and Bluetooth addresses and
their calibration).

> An assistant does it, `tools/copia/copia.py`; its messages are in Spanish. **It has copied a real X04G in full**, on
> 1 January 2027, with both readings equal. Putting that backup back on the clock has not been tried. The steps and the
> mtkclient version are the ones [chchaoo](https://github.com/chchaoo/lx04-flashing-guide) used on Windows with an LX04, the
> same device with the Chinese system. If something does not go as described here, stop and look into it before going on.

## What you need

- A PC with 64-bit Windows 10 or 11, 10 GB free, [Python](https://www.python.org/) 3.12 and [Git](https://git-scm.com/).
- A USB to micro-USB **data** cable. Many only charge.
- An afternoon: a few minutes of attention and almost 3 hours of waiting.

## How it is connected

The cable goes from the **clock's micro-USB**, where its charger plugs in, to a **USB port on the PC**. The charger is not
used: the PC powers the clock. A port at the back is better, without USB hubs. Nothing has to be opened.

## 1. Get the PC ready

Once, and without the clock. It downloads [mtkclient](https://github.com/bkerler/mtkclient), the program that talks to the
clock's processor, and what it needs: about 80 MB, always the same versions. It all stays in the `herramientas` folder.

```powershell
python tools/copia/copia.py preparar
```

And the USB driver, [UsbDk](https://github.com/daynix/UsbDk). It asks for administrator permission. Restart the PC afterwards.

```powershell
winget install --id daynix.UsbDk --exact
```

mtkclient uses a flaw in the processor to be able to read it, so an antivirus may distrust it. If a warning appears, do not
turn the antivirus off: look at which file it points to first.

## 2. Check the cable

With the clock connected to the PC and **without touching any button**. It says whether the PC sees it:

```powershell
python tools/copia/copia.py cable
```

## 3. Make the backup

```powershell
python tools/copia/copia.py
```

It goes step by step and asks for the same thing in each one:

1. Unplug the clock and wait until it tells you: about 5 seconds.
2. Hold **volume +** and, without letting go, connect it to the PC.
3. Let go when messages start to appear.

| Step | Takes |
|---|---|
| Connection test | Under a minute |
| Boot areas, 1 and 2 | Under a minute each |
| The whole memory | 1 hour and 20 minutes |
| Second reading, to compare it | 1 hour and 20 minutes |

The screen stays black while it reads. Do not move the cable or turn the PC off; the assistant keeps it from going to
sleep. If it is cut short, run the same command again: it goes on where it was. Cutting a reading does not damage the clock,
which starts as always after unplugging it and plugging it in.

At the end it compares both readings. The backup is only good if it finishes with **COPIA COMPROBADA** (backup verified).

If the connection test fails, **stop there** and do not try other mtkclient commands: some of them erase or write.

## 4. Keep it on another disk

A single copy does not count. With a USB stick or an external disk, changing `E:\` for its letter:

```powershell
python tools/copia/copia.py guardar E:\
```

**Do not publish it or upload it to GitHub**: it contains the serial number, the network addresses and Xiaomi's software. The
`copias/` folder is already left out of Git.

When you are not going to connect the clock any more, `winget uninstall --id daynix.UsbDk` removes the driver.
