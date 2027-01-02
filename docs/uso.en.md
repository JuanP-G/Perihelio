# How to use it

[Español](uso.md)

Everything the clock does and how to handle it. How it works inside is in the [technical manual](manual/perihelio-manual.en.pdf).

## Gestures

| Where | Gesture | What it does |
|---|---|---|
| The time | down | Opens the panel: brightness, volume, radio, night, alarms and settings |
| Another page | down from the top edge | The same |
| The panel | up | Closes it |
| The time | left | Radio |
| The time | right | Alarms |
| Radio and the other pages | right | Goes back (in Alarms, left) |

After a minute without touching anything it goes back to the time.

## What it does

- Time, date and next alarm. The sizes, the colours and the movement of "Partly cloudy" were measured from a photo and a
  video of the original clock; the other skies follow the same style.
- The weather of a city chosen from a list of 52. Tapping the temperature shows the next 16 hours and 7 days. It comes from
  [open-meteo.com](https://open-meteo.com), free for personal use and without an account. It only receives the
  coordinates of the centre of that city.
- A background that follows the weather, by day and by night: sun, clouds, fog, drizzle, rain, snow and storm. At
  night, red on black and still.
- Brightness that follows the light in the room, or set by hand. With automatic on, moving the bar makes it a bit brighter
  or dimmer and it keeps adjusting itself. A change of light counts once it lasts 4 seconds: a hand or a car's headlights do
  not move it. By hand it
  remembers two levels, one for day and one for night. At night it never goes above 20 %, or whatever is chosen in
  Settings, and a full bar means that maximum. Night goes by the hours, from 23:00 to 7:00 unless they are
  changed. From the second one on it ends as soon as there is light, and in the dark it goes on for up to five hours more.
- Radio: more than 900 Spanish stations by style and by region, with search, favourites and "Apagar más tarde" (turn
  off later) to fall asleep to it (from 15 minutes to 2 hours). The list is in `src/Perihelio.Core/Radio/emisoras.txt`, one
  per line. It comes from the public directory [radio-browser.info](https://www.radio-browser.info), and every station
  was checked to be sending sound. The clock connects directly to the station, not through the directory. Addresses
  change without notice, so some will stop working. Some play an advert when you connect.
- One-off alarms or alarms by day of the week, which can be snoozed for 9 minutes. With the buttons too: volume snoozes,
  mute stops. Each one rings with one of seven tones or with a radio station; if the radio does not work, the tone rings.
  Tones are generated on the clock, so they do not need internet, and they get louder gradually. They can be tried with the radio on, which goes
  quiet for a moment. It has its own volume,
  never below 20 %, and it stops the radio.
- The buttons, when no alarm is ringing: volume is volume, and mute stops the radio.
- Settings: screen, wifi, alarm volume, city, updates and what goes out to the internet.
- Updates over wifi: it checks this repository for a new version, verifies the signature, installs it at night and goes
  back to the previous one if it does not start. How it works and how to publish one:
  [Updates](actualizaciones.en.md).
- The logo is drawn when it starts and gives way to the time after a couple of seconds. It is skipped if an alarm is
  ringing. Whatever shows before that, while the device loads, is still Xiaomi's: that part of the boot is left alone.
- A warning when the time may be wrong, because the clock has no battery.

## Before trusting it as an alarm clock

The clock has no battery. **Do not use it as your only alarm clock.** If the power goes:

- an alarm whose time passes while it is off only rings when it comes back if that was less than 10 minutes ago;
- a snoozed one is forgotten if more than 10 minutes have passed since its time;
- a one-off alarm is lost if the cut comes while it was already ringing.

While the time has not been checked, alarms ring anyway, and the clock says so on screen.
