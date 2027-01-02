# What is inside the clock

[Español](aparato.md)

What has been learnt about the X04G by reading its [backup](copia.en.md) on 1 January 2027, version 1.7.5. Each item says where it
comes from, because reading it is not the same as seeing it work. There is no data from the unit here, and no Xiaomi files.

The boot log in the backup is older than version 1.7.5: its kernel is from July 2021.

## Parts

| What | Which | Where it comes from |
|---|---|---|
| Processor | MediaTek MT8167, 4 cores | Cable connection |
| Memory | 1 GB, and 3.7 GB of storage | Boot log |
| Screen | 480×800, portrait and rotated, JD9161Z controller | Boot log |
| Touch | TLSC6x, two fingers (i2c `0x2e`) | Boot log |
| Light and proximity sensor | EM3071x (i2c `0x24`) | Boot log: the kernel starts it without errors |
| Microphone | ES7243, two microphones | Boot log |
| Speaker | The processor's own, with a separate amplifier | Hardware description |
| Wifi and Bluetooth | The processor's own, with closed firmware | System files |

The original system supports eight different screens, so another unit may have another one.

## Seen working

With [the first test](prueba.en.md), on 1 January 2027, 17 minutes on its charger without restarting:

| What | What was seen |
|---|---|
| Screen | 480×800 portrait, 32-bit, red first, three pages of memory. Drawing all of it takes 9 to 26 ms |
| Touch | `mtk-tpd`, `ABS_MT_POSITION` axes up to 800×480, **already landscape**: they must not be rotated |
| Volume + | Code 115, on `mtk-kpd` |
| Volume − and mute | Codes 114 and **248** (microphone mute), on `mtk-pmic-keys` |
| Light sensor | 12 or 13 in the room, 1 to 2 when covered |
| Brightness | It responds |
| Processor temperature | 35 to 39 °C |
| Free memory | 927 MB with that minimal system |

## Booting

- The bootloader (`lk`, `mico_x04g-451d69f-20210619014509-20211214131701`) is **locked**: it only starts Xiaomi's systems.
- `fastboot flashing unlock` does not work as it is: the permission, kept in `frp`, is zero. The known way is to change `seccfg`
  over the cable with mtkclient, as [Informatic](https://github.com/Informatic/xiaomi-x04g-research) did.
- It has the `fastboot boot` command, which **starts a system from memory without installing it**. It has to be unlocked first.
- The original kernel is 32-bit. The bootloader takes 64-bit ones too: `bootopt` in the boot image decides.
- Holding both volume buttons when it powers on opens the recovery ("No command"). According to Informatic, mute and volume + bring
  up its menu, not always the first time, and `fastboot` is reached from there.
- On every normal start, Android checks its recovery and puts it back if it has changed (`flash_recovery`).

It is the same bootloader version [adamk324](https://github.com/adamk324/X04G_LINUX) studied. There, `fastboot boot` started a tiny
program of their own on a real clock, both 32-bit and 64-bit.

## Why it is slow

The kernel and the apps share 1 GB of memory with the Google Assistant screen (130 MB), another whole web browser (55 MB) and
mobile phone services a clock does not use. It is a reasonable explanation, not a measurement.

## Why it turns itself off

**Not known.** The kernel's crash dump is empty, and the everyday logs are encrypted with a key that never leaves the clock. What
has been seen:

- Xiaomi turns it off if the processor reaches **100 °C**, and restarts it at 117 °C. There is also a 62 °C limit for the battery,
  which this clock does not have; its temperature seems fixed at 25 °C.
- It has no battery: any drop in power turns it off. On three USB ports of a PC it restarted while turning on, and with its charger it did not.

The reason for the last start can be read from a system of our own (`androidboot.bootreason`). [The first test](prueba.en.md) notes it.
