# How it will be installed

[Español](instalacion.md)

This is the plan, not a guide to follow yet. Only
[the first test](prueba.en.md) has its commands already.

## Cable or wifi

| What | How | When |
|---|---|---|
| Backup | Cable | Once |
| Unlock | Cable | Once |
| Install the system | Cable | The first time, and when its base changes |
| Update the interface | Wifi | Every other time |
| Rescue it if it does not start | Cable | Hopefully never |

The cable is the usual micro-USB one and the clock does not have to be opened. Wifi does not work for the first time
because Xiaomi's system does not let you install anything. It does not work for a rescue either, because the system has
to start first.

Updates over wifi only accept [signed](actualizaciones.en.md) versions, and it is the clock that looks for them: it
leaves nothing open on your home network. They are made for Linux. Plan B, Android, would need another way to install.

## Before writing anything to the clock

- [ ] The clock no longer turns itself off. Losing power halfway through a write can leave it unable to start. For the test it is
      enough that it holds while connected to the PC with volume +, where the backup was read for almost 3 hours without a drop.
- [ ] The [backup](copia.en.md) is made, checked and on two disks.
- [ ] Connecting with volume + works every time. It is the way to rescue it.

Never touch MediaTek's boot chain (`preloader`, `lk`, `tee`), the partition table or the unit's own data (`nvram`,
`nvdata`, `proinfo`, `persist`).

## The three possible bases

What is known about the device is in [What is inside the clock](aparato.en.md).

**Our own Linux on the original kernel**, where it starts: Xiaomi's kernel with its drivers, and only our own software on top,
without Android.

- For: that kernel already handles this clock's screen, touch, sound, sensor and wifi.
- Against: it is 32-bit, from 2021 and without patches. Wifi also needs two closed MediaTek programs (`wmt_loader` and
  `wmt_launcher`), which use Android libraries.
- It lacks common features: `/dev` has to be filled by hand (no `DEVTMPFS`), it cannot run `systemd` (no `FHANDLE` or
  `NAMESPACES`), and only root and Android's groups may use the network.
- The [program](programa.en.md) has to be adapted: built for 32 bits, and reading the light sensor, the brightness and the
  screen size from other places, because MediaTek does not use the usual Linux ones.
- Not tried: **there is no record of anyone starting their own system on that kernel on this clock**. When adamk324 loaded the
  original boot image with `fastboot boot`, the clock restarted after 6.5 seconds.

**Our own Linux on a modern kernel**, the goal. The interface is the same; what changes is the part that talks to the hardware,
which is already written for this one.

- For: there is a [kernel adapted to this clock](https://github.com/lscorcia/linux) that is updated often (`x04g-*`
  branches). Its author reports the screen as
  [tested on this model](https://ratatoskr.run/linux-devicetree/2026/05/3546264/t).
- Against: for [someone else](https://github.com/adamk324/X04G_LINUX) it hung halfway through booting in November 2026.
- Wifi and Bluetooth depend on a [separate driver](https://github.com/lscorcia/linux-mt8167-consys) that is not finished.
- The graphics chip is not supported: the processor does the drawing.

**The original Android, trimmed down**, plan B: the system it already has, with this interface as its home screen and
without what is not needed.

- For: screen, wifi and sound already work.
- Against: it is Android 10, without patches, and closed Xiaomi parts remain.

In all three cases MediaTek's boot chain and the wifi firmware stay closed.

## How to go back

| What was done | What it writes | How to undo it |
|---|---|---|
| Unlocking | `seccfg`, 256 KB | Write the backup's one and read it again to compare |
| Putting the test in | The recovery, 16 MB | The same. Xiaomi also puts it back when it starts |
| Putting Perihelio on as a rehearsal | The recovery and the start of `cache` | The same, with what was in `cache` just before |
| Installing | Whatever is decided then | Write those same partitions from the backup |

It is done over the cable with volume +, even if the system does not start. mtkclient ends without an error even when it fails,
so a write only counts once it has been read again. **Putting the backup back has not been tried yet.**

If Android erases its data after unlocking, that is separate. The last time an X04G was erased it took five and a half minutes,
and it must not be unplugged meanwhile.

## Order

1. Backup.
2. [Writing rehearsal](prueba.en.md): putting a mark in an empty gap and removing it.
3. Unlock. It only changes `seccfg`, but Android may ask for its data to be erased.
4. The test in the recovery area, to see which parts respond. Another version will look for why it turns itself off.
5. [The whole of Perihelio](sistema.en.md) in the recovery and in `cache`, to measure whether it runs smoothly and find out how to turn
   on the wifi and the speaker.
6. Choose the base and install it.

The plan was to start from memory with `fastboot boot`, writing nothing. It does not work with this clock: it has to be connected to
the PC, and with the power of the USB ports tried it restarts while turning on.
