# The first test on the clock

[Español](prueba.md)

A very small system of our own, to see which parts of the clock respond before bringing Perihelio. It is Xiaomi's original kernel
with a single program on top, [`dispositivo/prueba.c`](../dispositivo/prueba.c), 345 KB in size.

> **It works on a real X04G**, on 1 January 2027: screen, touch, buttons, light sensor and notes. That version rotated the touches
> by mistake and did not know the mute button. Version 2 fixes both and has only run on an imitation clock on the PC so far.
> [What was measured](aparato.en.md#seen-working).

## What it does

- It shows the screen, three colours, the temperature, the light sensor and the reason for the last start.
- It marks where you touch and which button you press. Volume + changes the way it draws and volume −, the brightness.
- It notes all that every 10 seconds.

It goes in the **recovery area**, the one that shows "No command". Xiaomi's system is not touched: plugging the clock in without
pressing anything starts it as usual. The notes are kept in a gap of that same area.

**If Xiaomi starts, it puts its own recovery back** and erases the test and its notes. That helps to go back, but the notes have to
be collected first.

For that same reason, **this test cannot catch the clock turning itself off**: if it restarts by itself, Xiaomi starts and the notes
are lost. They only survive if it stays off. That will need another version.

## What you need

- The [backup](copia.en.md) made, checked and on two disks.
- The clock connected to the PC as for the backup, with volume +, and its charger to turn it on.
- To build the image: the Android NDK, Pillow (`pip install pillow`) and having run `dotnet build` before.

## The steps

The commands run from the project's folder. The assistant says when to connect and asks for `SI` (yes) before every change. Its
messages are in Spanish.

| Step | Command | What it writes | Connections |
|---|---|---|---|
| Build the image | `python tools\prueba\montar.py` | Nothing: it is on the PC | 0 |
| See how it is | `python tools\prueba\grabar.py estado` | Nothing | 1 |
| 1. Rehearsal | `python tools\prueba\grabar.py ensayo` | A mark in an empty gap of the recovery, and removes it | 5 |
| 2. Unlock | `python tools\prueba\grabar.py desbloquear` | `seccfg` | 3 |
| 3. Start Xiaomi | With its charger, until the time shows | Whatever Android does | 0 |
| 4. Put the test in | `python tools\prueba\grabar.py prueba` | The recovery | 3 |
| 5. Turn it on | Volume + and volume − held while plugging the charger in | Only its notes | 0 |
| 6. Collect the notes | `python tools\prueba\grabar.py registro` | Nothing | 1 |
| Put the recovery back | `python tools\prueba\grabar.py reponer` | The original recovery, without locking again | 3 |
| Go back | `python tools\prueba\grabar.py deshacer` | The original recovery and `seccfg` | Up to 5 |

- **The rehearsal goes first** because it proves the clock can be written to. Once finished, the clock is as it was.
- **Step 3 cannot be skipped.** After unlocking, Android may ask for its data to be erased, and its own recovery does that, so it
  has to be there. Then the clock has to be set up again.
- Once unlocked, a warning will normally show for a few seconds on every start.
- After step 5, the clock goes **straight to the PC with volume +**. If it shows the time, the notes are lost.
- What is collected from the kernel includes the serial number. It stays in `copias/prueba`, which is never uploaded.

## If Android asks to erase its data

After unlocking, a screen may show "Can't load Android system. Your data may be corrupt" with two options, "Try again" and "Factory
data reset". These are the texts inside this clock's recovery; they have not been seen on its screen.

1. **This time it does have to be erased.** It is the only time, and only in step 3.
2. The screen itself says which button moves the selection and which one accepts. Choose "Factory data reset".
3. Confirm when it asks "Wipe all user data?".
4. Do not unplug it: the last erase took five and a half minutes. It ends when it asks to set the clock up.

If it stays on the logo for over ten minutes without asking anything, unplug it, connect it to the PC with volume + and run
`deshacer`.

## What the assistant prevents

- For this it only writes to `recovery` and `seccfg`; for [Perihelio](sistema.en.md), also to `boot` and `cache`. There is no way to ask it for another area.
- It looks at the clock first, and stops if it does not match the backup or if Android has something pending.
- It reads what it wrote again in another connection, because mtkclient ends without an error even when it fails.
- If the USB cuts out while connecting or writing, it says so and repeats that whole step. It happens now and then.
- It rejects an image if anything but the program changes: the kernel and the signatures are that clock's.

A write cut halfway leaves that area damaged, but it does not stop you from connecting with volume + and running `reponer` or `deshacer`.

## How it is tested

`tests/prueba/prueba_sistema.py` runs the ARM program taken from the image in an imitation clock: screen, touch, buttons and
partitions. It needs the backup, so it only works on the PC of whoever has it. `tests/prueba/prueba_grabar.py` tests the assistant
with a fake clock that fails when writing, halfway and when reading back.
