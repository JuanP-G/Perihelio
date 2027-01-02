# Updates

[Español](actualizaciones.md)

The clock reads one file from this repository's `main` branch. If it announces a version newer than its own and the
signature is good, the clock downloads it, installs it and restarts. If the new version does not work, it goes back to
the previous one.

> This is tested on a PC, with the complete system on an imitated clock. On the real one, 0.5.0 was installed this way.

## What the clock does

1. **It checks** a minute after starting, every 6 hours and when you tap "Buscar" (Search). If there is a new one the panel says
   so, and at night, between 3:00 and 5:00, it installs itself. With "Instalar de madrugada" off, it only tells you. It reads
   `actualizacion/version.txt`, which holds the version, what is new, the package's size and hash, and the signature.
2. **It verifies the signature** with the keys in `src/Perihelio.Core/Updates/claves.txt`. Without a good signature it goes
   no further. It also refuses a version that is the same or older, or that is for another device.
3. **It downloads the package** from that version's release and checks its hash.
4. **It stores it separately.** The working version is not touched, so a power cut cannot break it. It is unpacked into memory
   when the clock starts.
5. **It restarts**, but never with the radio on, while an alarm is ringing or within 15 minutes of one: it waits. The
   "Reiniciar" (Restart) button does it at once and turns the radio off, but not near an alarm either. At
   night it does not even begin if the next alarm is less than an hour away.
6. **It tries it out.** If the new version runs for a minute, it stays. If it closes or hangs three times, the start
   script goes back to the previous one and never installs that version again: it waits for the next.

Alarms and settings are stored separately. GitHub sees the clock's internet address, as it does when anyone
opens a page; the clock sends nothing else.

This is how it looks on the clock:

```text
/datos/programa/estado                 which version is in use and which one is on trial
/datos/programa/versiones/0.3.0.zip    each version's package
```

Only Perihelio changes over wifi. The [system](sistema.en.md) below it (the kernel, the wifi, `ffmpeg` and the start script) is
flashed by cable, which also puts on the version of Perihelio it carries.

## Creating the key

Only once, and always by a person. The command asks for a new password, 4 characters or more, and then for the same one
again. Nothing shows on screen while you type: that is normal. It is asked for again every time you sign a version.

```powershell
dotnet run --project tools/Perihelio.Publish -- clave
```

The private key is stored encrypted in `.perihelio-firma`, in your user folder (or wherever the `PERIHELIO_FIRMA` variable
points). The public key is added to `claves.txt`, which does belong in the repository.

- **Never upload the private key**, not even as a GitHub secret: the signature is there precisely in case someone gets
  into your account.
- **Keep a copy** of the key and the password outside your PC. If you lose them, clocks already installed can only be
  updated by cable.

To change it later, publish a version signed with the old key that already lists both in `claves.txt`. Once every clock
has it, sign with the new key and remove the old one.

## Publishing a version

1. Raise `Version` in `Directory.Build.props` and say what is new in `NOVEDADES.md`. That text is shown on the clock:
   up to 8 sentences of 70 characters at most.
2. With the key already created, run the tests and [build the system](sistema.en.md#the-steps), which also builds the program.
3. Package and sign it:

   ```powershell
   dotnet run --project tools/Perihelio.Publish -- preparar copias/sistema/programa
   ```

4. Create the release `v0.3.0` (with your number) and upload the `.zip` from `paquetes/` to it.
5. **Only then**, push `actualizacion/version.txt` to `main`. Clocks see it as soon as it is there.
6. Check what you published the same way a clock would:

   ```powershell
   dotnet run --project tools/Perihelio.Publish -- comprobar
   ```

To withdraw a bad version, publish another one with a higher number. Restoring the previous file stops more clocks from
installing it, but does not remove it from those that already have it.
