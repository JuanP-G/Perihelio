# Backing up the clock

[Español](copia.md)

Everything on this page **only reads**: it changes nothing on the clock. The backup is what lets you go back, because
there is no official download of the X04G's system. It also keeps data that only your unit has (the wifi and Bluetooth
addresses and their calibration).

> These steps come from the guides by [octathorp](https://github.com/octathorp/x04g_tools/blob/HEAD/howtos/BackupFlash.md)
> and [adamk324](https://github.com/adamk324/X04G_LINUX/blob/main/docs/RECOVERY.md). **They have not been tried on this
> clock yet.** If something does not go as described, stop and look into it before going on.

## What you need

- A micro-USB **data** cable. Many only charge: if the PC detects nothing, try another one.
- A USB port on the PC itself, preferably at the back. No hub: the cable also powers the clock.
- About 10 GB of free space.
- [Python](https://www.python.org/) 3.10 or later and [Git](https://git-scm.com/).
- [UsbDk](https://github.com/daynix/UsbDk/releases), 64-bit. It is a USB driver, asks for administrator permission and
  may need a restart.

## 1. Prepare mtkclient

This is the program that talks to the clock's processor. A fixed version is used, the one reviewed in adamk324's guide,
so that it does not change unexpectedly. Note that the guide reviewed it by reading the code: there is no record of
anyone backing up an X04G with it, and there was a report of backups of this model failing with newer versions.

```powershell
git clone https://github.com/bkerler/mtkclient herramientas/mtkclient
```

```powershell
git -C herramientas/mtkclient checkout 118a000
```

```powershell
python -m venv herramientas/mtkclient/.venv
```

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe -m pip install -r herramientas/mtkclient/requirements.txt
```

```powershell
New-Item -ItemType Directory -Force copias/original
```

## 2. Connect the clock

Repeat this **before each command** in step 3:

1. Unplug the clock.
2. Run the command. It waits.
3. Hold down **volume +** and, without letting go, connect the cable to the PC.
4. Let go when messages start to appear.

If nothing happens, unplug it and start again. As long as you write nothing, a mistake here does not harm the clock:
unplug it, plug it back in and it starts as usual.

## 3. Read everything

First, a short test: it shows the list of partitions. If it fails, **stop here**: do not try other mtkclient commands,
because some of them erase or write.

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py printgpt --noreconnect
```

The two boot areas:

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py r preloader copias/original/boot1.bin --parttype boot1 --noreconnect
```

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py r preloader copias/original/boot2.bin --parttype boot2 --noreconnect
```

Every partition, separately:

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py rl copias/original/particiones --noreconnect
```

And the whole memory in one file of about 3.7 GB:

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py rf copias/original/completa.bin --noreconnect
```

## 4. Check that it is good

- `completa.bin` takes about 3.7 GB, and the `particiones` folder adds up to almost the same.
- `particiones` contains at least `seccfg`, `lk`, `boot`, `recovery`, `vbmeta`, `super`, `nvram`, `nvdata`, `proinfo`
  and `persist`.
- The commands finished without errors.

A program that compares each partition with the full copy is still missing. It must be written **before writing
anything** to the clock.

## 5. Keep it safe

- Copy it to a second disk. A single copy does not count.
- **Do not publish it or upload it to GitHub**: it contains the serial number, the network addresses and Xiaomi's
  software. Git already ignores the `copias/` folder and the logs mtkclient leaves behind (`logs/`, `.state`,
  `hwparam.json`).
