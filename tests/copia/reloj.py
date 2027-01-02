"""Hace de mtkclient con un reloj conectado: lee de una imagen. Como el de verdad, termina sin error aunque falle."""
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools" / "copia"))
from copia import read_table

image = Path(os.environ["RELOJ"])
failure = os.environ.get("FALLO", "")
arguments = sys.argv[1:]
with open(image.with_name("ordenes.txt"), "a", encoding="utf-8") as orders:
    orders.write(" ".join(arguments[:1] + [a for a in arguments if a.startswith("--skip") or "," in a]) + "\n")

if Path(".state").exists():
    sys.exit("se ha quedado el estado de la conexión anterior")
Path(".state").write_text("{}")
data = image.read_bytes()
table = read_table(image)

match arguments:
    case ["printgpt", "--noreconnect"]:
        print("" if failure == "conexion" else "\n".join(table))
    case ["r", "preloader", path, "--parttype", "boot1" | "boot2", "--noreconnect"]:
        Path(path).write_bytes(b"EMMC_BOOT".ljust(2 * 1024 * 1024, b"\0"))
    case ["rf", path, "--noreconnect"]:
        Path(path).write_bytes(data[:len(data) // 2] if failure == "corte" else data)
    case ["rl", folder, *rest, "--noreconnect"]:
        skip = rest[1].split(",") if rest else []
        os.makedirs(folder, exist_ok=True)
        for name, (start, length) in table.items():
            if name in skip:
                continue
            if failure == "corte" and name == "userdata":
                break
            part = bytearray(data[start:start + length])
            if failure == "ruido" and name == "nvram":
                part[100] ^= 1
            Path(folder, f"{name}.bin").write_bytes(part)
    case _:
        sys.exit(f"orden que no es de lectura: {arguments}")
