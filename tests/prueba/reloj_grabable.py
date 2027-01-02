"""Hace de mtkclient con un reloj en el que se puede escribir. Como el de verdad, termina sin error aunque falle."""
import json
import os
import struct
import sys
from pathlib import Path

clock = Path(os.environ["RELOJ"])
failure = os.environ.get("FALLO", "")
arguments = sys.argv[1:]
with open(clock / "ordenes.txt", "a", encoding="utf-8") as orders:
    orders.write(" ".join(arguments[:3 if arguments[0] == "da" else 2]) + "\n")
wrote = (clock / "escrito").exists()

# Uno de cada dos intentos se corta al conectar, o todos.
if failure == "nunca conecta" or failure == "se corta" and not (clock / "cortado").exists():
    (clock / "cortado").touch()
    sys.exit("Failed to upload da.")
(clock / "cortado").unlink(missing_ok=True)
print("Main - Handling da commands ...")


def write(name, data):
    path, now = clock / f"{name}.bin", (clock / f"{name}.bin").read_bytes()
    (clock / "escrito").touch()
    if failure == "se corta escribiendo" and not (clock / "a medias").exists():
        (clock / "a medias").touch()
        path.write_bytes(data[:4096] + now[4096:])
        print("Failed to write")
        return
    # Las demás mienten: dicen que han escrito.
    print("Wrote ", name)
    data += now[len(data):]
    if failure == "no escribe":
        return
    path.write_bytes(data[:len(data) // 2] + now[len(data) // 2:] if failure == "a medias" else data)


match arguments:
    case ["r", names, files, "--noreconnect"]:
        if failure == "no lee después" and wrote:
            sys.exit(0)
        for name, file in zip(names.split(","), files.split(",")):
            Path(file).write_bytes((clock / f"{name}.bin").read_bytes())
            if failure == "se corta leyendo" and not (clock / "leido a medias").exists():
                (clock / "leido a medias").touch()
                Path(file).write_bytes(b"a medias")
                break
    case ["w", names, files, "--noreconnect"]:
        for name, file in zip(names.split(","), files.split(",")):
            write(name, Path(file).read_bytes())
    case ["da", "seccfg", "unlock", "--noreconnect"]:
        data = bytearray((clock / "seccfg.bin").read_bytes())
        struct.pack_into("<I", data, 12, 3)
        data[28:60] = bytes(32)
        if failure == "bloqueo roto":
            data[:4] = bytes(4)
        write("seccfg", bytes(data))
    case _:
        sys.exit("orden que no debería salir: " + json.dumps(arguments))
