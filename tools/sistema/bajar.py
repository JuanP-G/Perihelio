"""Baja las piezas de Alpine Linux que necesita el sistema del reloj y las comprueba.

    python bajar.py             Baja lo que dice piezas.txt y comprueba la huella de cada archivo.
    python bajar.py renovar     Busca las versiones de hoy y escribe otra vez piezas.txt.

Alpine solo guarda la última versión de cada pieza: si una ya no está, hay que renovar y volver a probarlo todo.
"""
import hashlib
import io
import re
import sys
import tarfile
import urllib.request
import zlib
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[2]
LIST = Path(__file__).with_name("piezas.txt")
FOLDER = PROJECT / "herramientas" / "alpine"
SOURCE = "https://dl-cdn.alpinelinux.org/alpine/v3.25"

# Lo que se pide. Lo demás de la lista son las piezas que estas necesitan.
WANTED = {
    "reloj": ["busybox", "musl", "libgcc", "libstdc++", "libssl3", "ca-certificates-bundle", "tzdata", "fontconfig",
              "alsa-lib", "alsa-utils", "wpa_supplicant", "ffmpeg"],
    "arranque": ["busybox-static"],
    "pruebas": ["linux-virt", "e2fsprogs", "e2fsprogs-libs", "libcom_err", "libblkid", "libuuid", "libeconf"],
}


# Las piden otras piezas para cosas que el reloj no hace.
UNUSED = {"bash", "bash-binsh", "dialog", "fftw-single-libs", "alsa-ucm-conf", "hwdata-pci"}


class Problem(Exception):
    """Algo que hay que contarle a quien baja las piezas."""


def fetch(path):
    request = urllib.request.Request(f"{SOURCE}/{path}", headers={"User-Agent": "python"})
    with urllib.request.urlopen(request, timeout=60) as answer:
        return answer.read()


def open_apk(data):
    """Un apk son varios tar.gz pegados; lo que se instala va en el último."""
    parts = []
    while data:
        part = zlib.decompressobj(31)
        parts.append(part.decompress(data))
        data = part.unused_data
    return tarfile.open(fileobj=io.BytesIO(parts[-1]))


def read_index():
    packages, providers = {}, {}
    for section in ("main", "community"):
        for block in open_apk(fetch(f"{section}/armv7/APKINDEX.tar.gz")).extractfile("APKINDEX").read().decode().split("\n\n"):
            fields = {line[0]: line[2:] for line in block.splitlines()}
            name = fields.get("P")
            if name and name not in packages:
                packages[name] = (section, fields["V"], fields.get("D", "").split())
                for provided in [name, *fields.get("p", "").split()]:
                    providers.setdefault(re.split("[<>=~]", provided)[0], []).append(name)
    return packages, providers


def renew():
    packages, providers = read_index()
    lines = ["# Las hace tools/sistema/bajar.py. Para qué, dónde está, nombre, versión y huella SHA-256."]
    known = set()
    for purpose, names in WANTED.items():
        waiting, found = list(names), {}
        # El núcleo de las pruebas se usa suelto: no hace falta lo que pide para instalarse.
        while waiting:
            need = re.split("[<>=~]", waiting.pop())[0]
            if need.startswith("!") or need not in providers:
                continue
            name = need if need in providers[need] else providers[need][0]
            if name not in found and name not in known and name not in UNUSED:
                found[name] = packages[name]
                waiting += packages[name][2] if purpose == "reloj" else []
        known |= set(found) if purpose == "reloj" else set()
        with ThreadPoolExecutor(8) as pool:
            files = pool.map(lambda item: fetch(f"{item[1][0]}/armv7/{item[0]}-{item[1][1]}.apk"), sorted(found.items()))
            lines += [f"{purpose} {section} {name} {version} {hashlib.sha256(data).hexdigest()}"
                      for (name, (section, version, _)), data in zip(sorted(found.items()), files)]
    LIST.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


def read_list(purpose):
    """Los archivos ya bajados para eso, comprobados."""
    files = []
    for line in LIST.read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("#"):
            use, section, name, version, digest = line.split()
            if use == purpose:
                files.append((name, section, FOLDER / f"{name}-{version}.apk", digest))
    return files


def packages(purpose):
    for name, _, path, digest in read_list(purpose):
        if not path.exists():
            raise Problem("faltan piezas de Alpine. Lanza antes: python tools/sistema/bajar.py")
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != digest:
            raise Problem(f"{path.name} no es el que dice piezas.txt")
        yield name, data


def download():
    FOLDER.mkdir(parents=True, exist_ok=True)

    def get(piece):
        name, section, path, digest = piece
        if path.exists() and hashlib.sha256(path.read_bytes()).hexdigest() == digest:
            return 0
        data = fetch(f"{section}/armv7/{path.name}")
        if hashlib.sha256(data).hexdigest() != digest:
            raise Problem(f"{path.name} no es el que dice piezas.txt")
        path.write_bytes(data)
        return len(data)

    pieces = [piece for purpose in WANTED for piece in read_list(purpose)]
    with ThreadPoolExecutor(8) as pool:
        total = sum(pool.map(get, pieces))
    print(f"{len(pieces)} piezas comprobadas en {FOLDER}. Bajados: {total / 2**20:.1f} MB")


if __name__ == "__main__":
    try:
        if sys.argv[1:] == ["renovar"]:
            renew()
        elif sys.argv[1:]:
            sys.exit(__doc__)
        download()
    except Problem as problem:
        sys.exit(f"\nPARADO: {problem}.")
    except OSError as error:
        sys.exit(f"\nPARADO: no se ha podido bajar ({error}).")
