# How it will be installed

[Español](instalacion.md)

This is the plan, not a guide to follow yet. It has no commands on purpose: they will be written once the backup has
been made and checked.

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

- [ ] The clock no longer turns itself off. Losing power halfway through a write can leave it unable to start.
- [ ] The [backup](copia.en.md) is made, checked and on two disks.
- [ ] Connecting with volume + works every time. It is the way to rescue it.

Never touch MediaTek's boot chain (`preloader`, `lk`, `tee`), the partition table or the unit's own data (`nvram`,
`nvdata`, `proinfo`, `persist`).

## The two possible bases

**Our own Linux**, the preferred one: you choose almost everything in it.

- For: there is a [kernel adapted to this clock](https://github.com/lscorcia/linux) that is updated often (`x04g-*`
  branches). Its author reports the screen as
  [tested on this model](https://ratatoskr.run/linux-devicetree/2026/05/3546264/t).
- Against: [someone else](https://github.com/adamk324/X04G_LINUX) could not get it to start in November 2026. The
  original system uses a 32-bit kernel, which complicates booting.
- Wifi and Bluetooth depend on a [separate driver](https://github.com/lscorcia/linux-mt8167-consys) that is not finished.
- The graphics chip is not supported: the processor does the drawing.

**The original Android, trimmed down**, plan B: the system it already has, with this interface as its home screen and
without what is not needed.

- For: screen, wifi and sound already work.
- Against: it is Android 10, without patches, and closed Xiaomi parts remain.

In both cases MediaTek's boot chain and the wifi firmware stay closed.

## Order

1. Backup.
2. Unlock. It may erase the clock's settings.
3. Start Linux temporarily, without installing it. Unplugging the clock brings Xiaomi's system back.
4. Try the interface there and measure whether it runs smoothly.
5. Choose the base and install it.
