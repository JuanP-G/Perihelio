"""Monta el sistema del reloj: el núcleo original, un Linux mínimo y Perihelio.

    python sistema.py

Hace tres imágenes en copias/sistema:

    recovery-perihelio.bin   La recuperación original con dispositivo/inicio.c y arranque.sh en lugar de Android.
    boot-perihelio.bin       Lo mismo para el arranque normal, que es el que usa el reloj al enchufarlo sin pulsar nada.
    cache-perihelio.bin      El sistema comprimido y Perihelio, para la partición cache.

Necesita la copia del reloj, las piezas de Alpine (bajar.py), el NDK y mke2fs, que vienen con el SDK de Android, y .NET.
No toca el reloj. La guía está en docs/sistema.md.
"""
import gzip
import hashlib
import io
import os
import re
import struct
import subprocess
import sys
import tarfile
import time
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "prueba"))
import bajar  # noqa: E402
import ext4  # noqa: E402
import montar as base  # noqa: E402

PROJECT = base.PROJECT
DEVICE = PROJECT / "dispositivo"
OUTPUT = PROJECT / "copias" / "sistema"
RUNTIME = "linux-musl-arm"
LABEL = "perihelio"  # Con este nombre se sabe que la partición cache es nuestra.
CACHE_MB = 128  # Lo que mide la partición. Por cable solo se escribe lo ocupado, que va todo al principio.
FREE_MB = 8  # Lo menos que tiene que quedar, para los datos, aun con otra versión recién bajada.
NOTES_SIZE = 256 * 1024
KEPT_SIZE = 128 * 1024

# Cosas que traen las piezas y el reloj no usa.
LEFTOVERS = re.compile(r"^(\.|usr/share/(man|doc|info|bash-completion|sounds|alsa/speaker-test)/|etc/(init|conf)\.d/|usr/share/locale/)"
                       r"|^usr/s?bin/(alsabat|aconnect|aplaymidi|arecordmidi|aseq|alsamixer|alsaconf|alsa-info)")


class Tar:
    """El sistema entero. Siempre en el mismo orden y con la misma fecha: lo mismo da siempre la misma huella."""

    def __init__(self):
        self.entries = {}

    def add(self, name, data=b"", mode=0o644, kind=tarfile.REGTYPE, link=""):
        for parent in reversed(Path(name).parents):
            if parent.as_posix() not in (".", "/") and parent.as_posix() not in self.entries:
                self.add(parent.as_posix(), mode=0o755, kind=tarfile.DIRTYPE)
        entry = tarfile.TarInfo(name)
        entry.size, entry.mode, entry.type, entry.linkname = len(data), mode, kind, link
        self.entries[name] = (entry, data)

    def add_package(self, data):
        package = bajar.open_apk(data)
        for entry in package:
            if LEFTOVERS.search(entry.name) or (entry.isdir() and entry.name in self.entries):
                continue
            content = package.extractfile(entry).read() if entry.isreg() else b""
            self.add(entry.name, content, entry.mode, entry.type, entry.linkname)

    def pack(self):
        archive = io.BytesIO()
        with tarfile.open(fileobj=archive, mode="w", format=tarfile.GNU_FORMAT) as tar:
            # Las carpetas y los archivos antes que los enlaces que apuntan a ellos.
            for name in sorted(self.entries, key=lambda name: (self.entries[name][0].type == tarfile.LNKTYPE, name)):
                entry, data = self.entries[name]
                tar.addfile(entry, io.BytesIO(data))
        return archive.getvalue()


def publish(folder=OUTPUT / "programa", *options):
    """Solo si ha cambiado algo desde la última vez: tarda casi un minuto."""
    sources = [PROJECT / "Directory.Build.props", *(path for path in (PROJECT / "src").rglob("*")
               if path.is_file() and not {"bin", "obj"} & set(path.parts))]
    done = folder / "Perihelio.dll"
    if done.exists() and done.stat().st_mtime > max(path.stat().st_mtime for path in sources):
        return folder
    for old in folder.glob("*"):
        old.unlink()
    subprocess.run(["dotnet", "publish", str(PROJECT / "src" / "Perihelio.Device"), "-c", "Release", "-r", RUNTIME,
                    "-o", str(folder), "-v", "q", "-nologo", *options], check=True)
    for file in folder.iterdir():
        # Solo sirven para buscar fallos desde un PC.
        if file.suffix in (".pdb", ".dbg") or file.name.startswith(("libmscordaccore", "libmscordbi", "libcoreclrtraceptprovider")):
            file.unlink()
    return folder


def pack_program(program):
    """Igual que los que se bajan por wifi."""
    package = io.BytesIO()
    with zipfile.ZipFile(package, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for file in sorted(program.iterdir()):
            archive.writestr(zipfile.ZipInfo(file.name), file.read_bytes(), zipfile.ZIP_DEFLATED, 9)
    return package.getvalue()


def build_system():
    tar = Tar()
    for _, data in bajar.packages("reloj"):
        tar.add_package(data)
    applets = busybox_commands(tar.entries["etc/busybox-paths.d/busybox"][1])
    for path in applets:
        if path not in tar.entries:
            tar.add(path, kind=tarfile.SYMTYPE, mode=0o777, link="/bin/busybox")
    tar.add("opt/perihelio/arranque.sh", read_script(DEVICE / "arranque.sh"), 0o755)
    tar.add("var/lib/perihelio", kind=tarfile.SYMTYPE, mode=0o777, link="/datos/perihelio")
    tar.add("etc/passwd", b"root:x:0:0:root:/datos/perihelio:/bin/sh\n")
    tar.add("etc/group", b"root:x:0:\naudio:x:29:\n")
    tar.add("etc/hosts", b"127.0.0.1 localhost perihelio\n")
    for name, options in (("propiedades", ["-Wl,--as-needed"]), ("llamadas", ["-nostdlib", "-Wl,-z,max-page-size=4096"])):
        tar.add(f"usr/lib/perihelio/{name}.so", base.compile_program(
            OUTPUT / "obra", source=DEVICE / "sistema" / f"{name}.c", version="", shared=options), 0o755)
    places = find_android(PROJECT / "copias" / "original" / "particiones" / "super.bin")
    tar.add("etc/super.txt", "".join(f"{name} {start}\n" for name, start in places.items()).encode())
    for file in sorted((DEVICE / "sistema" / "raiz").rglob("*")):
        if file.is_file():
            tar.add(file.relative_to(DEVICE / "sistema" / "raiz").as_posix(), read_script(file), 0o755 if file.suffix == ".sh" else 0o644)
    return tar.pack()


def busybox_commands(listing):
    """Las órdenes que sabe hacer BusyBox, que en Alpine crea un programa al instalarlo."""
    return [line.strip("/") for line in listing.decode().split()]


def find_android(path):
    """Dónde empiezan system y vendor dentro de super. Vienen seguidos en su primer trozo, que es lo que aquí se comprueba."""
    places = {}
    with path.open("rb") as disk:
        disk.seek(4096)
        magic, _ = struct.unpack("<II", disk.read(8))
        disk.seek(4096 * 3)  # Detrás de las dos copias de la geometría.
        table = disk.read(65536)
        header, = struct.unpack_from("<I", table, 8)
        if magic != 0x616C4467 or table[:4] != b"0PLA":
            raise base.Problem("la partición super no es como se esperaba")
        parts, part_count, part_size, extents, _, extent_size = struct.unpack_from("<6I", table, 80)
        for number in range(part_count):
            name, _, first, _, _ = struct.unpack_from("<36s4I", table, header + parts + number * part_size)
            name = name.rstrip(b"\0").decode()
            sectors, _, start, _ = struct.unpack_from("<QIQI", table, header + extents + first * extent_size)
            if name in ("system", "vendor"):
                disk.seek(start * 512 + 1024)
                inside = disk.read(1024)
                blocks, = struct.unpack_from("<I", inside, 4)
                if inside[56:58] != b"\x53\xef" or blocks * 4096 > sectors * 512:
                    raise base.Problem(f"{name} no está seguida dentro de super")
                places[name] = start * 512
    if len(places) != 2:
        raise base.Problem("super no tiene las particiones de Android")
    return places


def read_script(path):
    """En Windows los saltos de línea pueden ser otros, y sh no los entiende."""
    return path.read_bytes().replace(b"\r\n", b"\n")


def find_mke2fs():
    tools = Path(os.environ.get("ANDROID_HOME") or Path.home() / "dev" / "android-sdk") / "platform-tools"
    for name in ("mke2fs.exe", "mke2fs"):
        if (tools / name).exists():
            return tools / name
    raise base.Problem("falta mke2fs, que viene con las platform-tools del SDK de Android")


def build_cache(files, program, target=OUTPUT / "cache-perihelio.bin"):
    """Un ext4 normal con esos archivos: si arranca Android, lo encuentra como espera."""
    if sum(map(len, files.values())) + len(program) > (CACHE_MB - FREE_MB - 6) * 2**20:
        raise base.Problem("el sistema y dos versiones del programa ya no caben en la partición cache")
    target.unlink(missing_ok=True)
    tool = find_mke2fs()
    # Lo que no entendería el núcleo del reloj, que es de 2017, se deja fuera.
    subprocess.run([str(tool), "-q", "-F", "-t", "ext4", "-b", "4096", "-I", "256", "-m", "0", "-J", "size=4",
                    "-O", "none,has_journal,ext_attr,dir_index,filetype,extent,sparse_super,large_file,huge_file,extra_isize",
                    "-E", "lazy_itable_init=0,lazy_journal_init=0", "-L", LABEL, str(target), f"{CACHE_MB}M"],
                   check=True, env={**os.environ, "MKE2FS_CONFIG": str(tool.with_name("mke2fs.conf"))})
    image = bytearray(target.read_bytes())
    ext4.add_files(image, files, int(time.time()))
    target.write_bytes(ext4.without_free_end(image))
    return target


def cache_files(system, version, program):
    """Lo que lleva cache recién grabada."""
    return {
        "sistema.tar.gz": system,
        "sistema.sha256": f"{hashlib.sha256(system).hexdigest()}  sistema.tar.gz\n".encode(),
        "hora": f"{int(time.time())}\n".encode(),
        "semilla": os.urandom(64),
        # Ya con su sitio reservado: así lo que se apunte se puede leer por cable aunque el reloj se apague de golpe.
        "wifi.txt": bytes(NOTES_SIZE),
        # Aquí deja el reloj lo del usuario, y grabar.py lo pasa de una versión a la siguiente.
        "guardado.tar": bytes(KEPT_SIZE),
        # La primera versión. Las siguientes llegan por wifi.
        f"perihelio-{version}.zip": program,
    }


def main():
    if not base.ORIGINAL.exists():
        raise base.Problem("falta la copia del reloj. Se hace con tools/copia/copia.py")
    version = re.search("<Version>(.+)</Version>", (PROJECT / "Directory.Build.props").read_text(encoding="utf-8"))[1]
    OUTPUT.mkdir(parents=True, exist_ok=True)
    archive = build_system()
    system = gzip.compress(archive, 9, mtime=0)
    cache = build_cache(cache_files(system, version, program := pack_program(publish())), program)
    start = base.compile_program(OUTPUT / "obra", source=DEVICE / "inicio.c", version=version)
    busybox = next(bajar.open_apk(data).extractfile("bin/busybox.static").read() for _, data in bajar.packages("arranque"))
    others = {"busybox": busybox, "arranque.sh": read_script(DEVICE / "sistema" / "arranque.sh")}
    image, ramdisk = base.build_image(base.ORIGINAL.read_bytes(), start, others), base.make_ramdisk(start, others)
    recovery = OUTPUT / "recovery-perihelio.bin"
    recovery.write_bytes(image)
    boot = OUTPUT / "boot-perihelio.bin"
    boot.write_bytes(base.build_boot(base.ORIGINAL.with_name("boot.bin").read_bytes(), ramdisk))
    print(f"Sistema: {len(archive) / 2**20:.0f} MB abierto, {len(system) / 2**20:.0f} MB comprimido. Perihelio: {len(program) / 2**20:.0f} MB")
    for path in (recovery, boot, cache):
        print(f"{path.name}: {path.stat().st_size / 2**20:.0f} MB  {hashlib.sha256(path.read_bytes()).hexdigest()}")


if __name__ == "__main__":
    try:
        main()
    except (base.Problem, bajar.Problem) as problem:
        sys.exit(f"\nPARADO: {problem}.")
    except subprocess.CalledProcessError:
        sys.exit("\nPARADO: no se ha podido montar. El motivo está justo encima.")
