"""Hace la copia de seguridad del reloj desde Windows. Solo lee: aquí no hay ninguna orden que escriba en él.

    python copia.py preparar          baja lo necesario; una vez
    python copia.py cable             mira si el cable sirve, con el reloj encendido como siempre
    python copia.py                   hace la copia y la comprueba; si se corta, sigue por donde iba
    python copia.py guardar CARPETA   la duplica en otro disco

La guía está en docs/copia.md.
"""
import ctypes
import hashlib
import os
import shutil
import struct
import subprocess
import sys
import time
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[2]
TOOL = PROJECT / "herramientas" / "mtkclient"
TOOL_URL = "https://github.com/bkerler/mtkclient"
# La versión con la que otra persona copió este mismo aparato desde Windows.
TOOL_COMMIT = "cd25cf9c1ff6d36e82697ac2c798e69e9cfb78c3"
USB_DRIVER = Path(r"C:\Program Files\UsbDk Runtime Library\UsbDkController.exe")

SECTOR = 512
BLOCK = 8 * 1024 * 1024
FREE_SPACE = 10 * 1000**3

# Sin estas no se podría volver atrás.
ESSENTIAL = {"boot", "lk", "nvdata", "nvram", "persist", "proinfo", "recovery", "seccfg", "super", "vbmeta"}


class Problem(Exception):
    """Algo que hay que contarle a quien hace la copia."""


def read_table(image):
    """Las particiones de la copia completa, con su sitio y su tamaño. Falla si la tabla está mal o falta el final."""
    with open(image, "rb") as file:
        file.seek(SECTOR)
        header = bytearray(file.read(SECTOR))
        if header[:8] != b"EFI PART":
            raise Problem("la copia completa no tiene tabla de particiones")
        length, checksum = struct.unpack_from("<II", header, 12)
        last_sector = struct.unpack_from("<Q", header, 32)[0]
        first_entry, count, entry_size, entries_checksum = struct.unpack_from("<QIII", header, 72)
        header[16:20] = bytes(4)
        file.seek(first_entry * SECTOR)
        entries = file.read(count * entry_size)
        if zlib.crc32(header[:length]) != checksum or zlib.crc32(entries) != entries_checksum:
            raise Problem("la tabla de particiones de la copia completa está dañada")

        # En el último sector de la memoria hay otra tabla: si está, la copia llega hasta el final.
        file.seek(last_sector * SECTOR)
        if file.read(8) != b"EFI PART":
            raise Problem("a la copia completa le falta el final")

    table = {}
    for start in range(0, len(entries), entry_size):
        entry = entries[start:start + entry_size]
        if any(entry[:16]):
            first, last = struct.unpack_from("<QQ", entry, 32)
            name = entry[56:128].decode("utf-16-le").rstrip("\0")
            table[name] = (first * SECTOR, (last - first + 1) * SECTOR)
    return table


def fingerprint(path, start=0, length=None):
    total = hashlib.sha256()
    left = path.stat().st_size - start if length is None else length
    with open(path, "rb") as file:
        file.seek(start)
        while left > 0 and (block := file.read(min(BLOCK, left))):
            total.update(block)
            left -= len(block)
    return total.hexdigest()


def clock_is_connected():
    """Si Windows ve ahora mismo un aparato de MediaTek por USB, en cualquiera de sus modos."""
    only_usb_and_present = 0x00000001 | 0x00000100
    windows = ctypes.windll.cfgmgr32
    size = ctypes.c_ulong()
    if windows.CM_Get_Device_ID_List_SizeW(ctypes.byref(size), "USB", only_usb_and_present) != 0:
        raise Problem("Windows no dice qué hay conectado por USB")
    devices = ctypes.create_unicode_buffer(size.value + 1024)
    if windows.CM_Get_Device_ID_ListW("USB", devices, len(devices), only_usb_and_present) != 0:
        raise Problem("Windows no dice qué hay conectado por USB")
    return "VID_0E8D" in devices[:].upper()


class Backup:
    def __init__(self, folder, command, is_connected=clock_is_connected, rest=5):
        self.folder = Path(folder)
        self.command = command
        self.is_connected = is_connected
        self.rest = rest
        self.full = self.folder / "completa.bin"
        self.parts = self.folder / "particiones"
        self.boots = [self.folder / "boot1.bin", self.folder / "boot2.bin"]
        self.logs = self.folder / "registro"
        self.sums = self.folder / "SHA256SUMS.txt"

    def run(self):
        self.logs.mkdir(parents=True, exist_ok=True)
        self.sums.unlink(missing_ok=True)
        if not self.full_is_whole():
            self.step("Prueba de conexión (menos de un minuto)", ["printgpt"], self.connected)
        for number, boot in enumerate(self.boots, start=1):
            if not boot.exists():
                self.read_file(f"Arranque {number} de 2 (menos de un minuto)", boot,
                               lambda path, n=number: ["r", "preloader", path, "--parttype", f"boot{n}"], self.boot_is_whole)
        if not self.full.exists():
            self.read_file("La memoria entera (1 hora y 20 minutos)", self.full, lambda path: ["rf", path], read_table)
        table = read_table(self.full)
        if missing := self.missing(table):
            done = sorted(set(table) - set(missing))
            skip = ["--skip", ",".join(done)] if done else []
            self.step("Segunda lectura, para compararla (1 hora y 20 minutos)", ["rl", str(self.parts), *skip],
                      lambda _: self.require_parts(table))
        self.verify(table)

    def full_is_whole(self):
        try:
            return self.full.exists() and bool(read_table(self.full))
        except Problem:
            return False

    def read_file(self, title, path, arguments, check):
        """Lee a un nombre provisional: el definitivo solo existe si está entero."""
        partial = path.with_suffix(".parcial")
        partial.unlink(missing_ok=True)

        def finish(_):
            if not partial.exists():
                raise Problem("no se ha leído nada")
            check(partial)
            partial.replace(path)

        self.step(title, arguments(str(partial)), finish)

    def step(self, title, arguments, check):
        # mtkclient lo deja para seguir con la misma conexión. Aquí cada paso conecta de nuevo, y le confundiría.
        for state in self.folder.rglob(".state"):
            state.unlink()

        print(f"\n=== {title} ===\n"
              "  1. Desenchufa el reloj del PC y espera a que salga el paso 2.", flush=True)
        self.wait_until_unplugged()
        print("  2. AHORA: mantén pulsado VOLUMEN + y, sin soltarlo, conéctalo al PC con el cable.\n"
              "  3. Suéltalo cuando empiecen a salir mensajes nuevos aquí debajo.\n"
              "  Si en 10 segundos no sale nada, desenchúfalo, espera 5 segundos y repite 2 y 3 sin cerrar esto.\n"
              "  Para dejarlo: Ctrl+C.\n", flush=True)
        output = self.stream([*self.command, *arguments, "--noreconnect"])
        check(output)
        print(f"\n--- Bien: {title}", flush=True)

    def wait_until_unplugged(self):
        """Si mtkclient arranca con el reloj aún conectado del paso anterior, se queda colgado sin decir nada.

        Tiene que faltar un rato seguido: un reloj que se está reiniciando también desaparece un momento.
        """
        gone_since = time.monotonic()
        while time.monotonic() - gone_since < self.rest or self.is_connected():
            if self.is_connected():
                gone_since = time.monotonic()
            time.sleep(0.2)

    def stream(self, command):
        """Enseña lo que dice mtkclient a la vez que lo guarda."""
        output = bytearray()
        environment = {**os.environ, "PYTHONUNBUFFERED": "1", "PYTHONIOENCODING": "utf-8"}
        with open(self.logs / "mtkclient.txt", "ab") as log, subprocess.Popen(
                command, cwd=self.logs, env=environment, stdout=subprocess.PIPE, stderr=subprocess.STDOUT) as program:
            try:
                while block := program.stdout.read1(4096):
                    output += block
                    log.write(block)
                    sys.stdout.write(block.decode("utf-8", "replace"))
                    sys.stdout.flush()
            except KeyboardInterrupt:
                program.kill()
                raise
        return output.decode("utf-8", "replace")

    @staticmethod
    def connected(output):
        if not all(name in output for name in ("nvram", "proinfo", "userdata")):
            raise Problem("no ha salido la lista de particiones del reloj")

    @staticmethod
    def boot_is_whole(path):
        size = path.stat().st_size
        if size < 1024 * 1024 or size % (128 * 1024) != 0:
            raise Problem(f"la zona de arranque ocupa {size} bytes, y debería ocupar varios megas justos")

    def missing(self, table):
        def whole(name):
            path = self.parts / f"{name}.bin"
            return path.exists() and path.stat().st_size == table[name][1]
        return [name for name in table if not whole(name)]

    def require_parts(self, table):
        if missing := self.missing(table):
            raise Problem("faltan por leer " + ", ".join(missing))

    def verify(self, table):
        """Las dos lecturas tienen que ser iguales: así se sabe que el cable no ha cambiado nada por el camino."""
        print("\n=== Comprobar la copia ===", flush=True)
        if absent := ESSENTIAL - set(table):
            raise Problem("el reloj no tiene particiones que debería tener: " + ", ".join(sorted(absent)))
        if b"EMMC_BOOT" not in self.boots[0].read_bytes()[:4096]:
            raise Problem("boot1.bin no parece el arranque del reloj")

        sums, different = {}, []
        for name, (start, length) in table.items():
            path = self.parts / f"{name}.bin"
            sums[path] = fingerprint(path)
            same = sums[path] == fingerprint(self.full, start, length)
            print(f"  {'igual   ' if same else 'DISTINTA'}  {name}", flush=True)
            if not same:
                different.append(path)
        if different:
            for path in different:
                path.unlink()
            raise Problem("las dos lecturas no coinciden en " + ", ".join(path.stem for path in different) +
                          ". Vuelve a lanzar la copia: solo leerá esas. Si pasa otra vez, borra completa.bin y repite")

        for path in (self.full, *self.boots):
            sums[path] = fingerprint(path)
        self.sums.write_text(
            "".join(f"{value}  {path.relative_to(self.folder).as_posix()}\n" for path, value in sums.items()),
            encoding="utf-8", newline="\n")
        print(f"\nCOPIA COMPROBADA: {len(table)} particiones, leídas dos veces e iguales.\nEstá en {self.folder}")


def duplicate(folder, target):
    """Copia a otro disco lo que hace falta para volver atrás, y lo relee allí."""
    sums = Path(folder) / "SHA256SUMS.txt"
    if not sums.exists():
        raise Problem("primero hay que terminar y comprobar la copia")
    target = Path(target).resolve() / "copia-reloj"
    if target.exists():
        raise Problem(f"{target} ya existe, y no se toca. Elige otra carpeta")
    lines = [line.split("  ", 1) for line in sums.read_text(encoding="utf-8").splitlines()]
    needed = sum((Path(folder) / name).stat().st_size for _, name in lines)
    target.mkdir(parents=True)
    if shutil.disk_usage(target).free < needed:
        target.rmdir()
        raise Problem(f"allí hacen falta {needed / 1000**3:.0f} GB libres")
    for value, name in lines:
        print(f"  {name}", flush=True)
        (target / name).parent.mkdir(exist_ok=True)
        shutil.copyfile(Path(folder) / name, target / name)
        if fingerprint(target / name) != value:
            raise Problem(f"{name} no se ha copiado bien")
    shutil.copyfile(sums, target / sums.name)
    print(f"\nDuplicada y comprobada en {target}")


def prepare():
    if not (3, 10) <= sys.version_info[:2] <= (3, 13):
        raise Problem("hace falta Python entre 3.10 y 3.13. Esto se probó con 3.12")
    if not (TOOL / ".git").exists():
        subprocess.run(["git", "init", "--quiet", str(TOOL)], check=True)
    git = ["git", "-C", str(TOOL)]
    subprocess.run([*git, "fetch", "--quiet", "--depth", "1", TOOL_URL, TOOL_COMMIT], check=True)
    subprocess.run([*git, "checkout", "--quiet", "--detach", TOOL_COMMIT], check=True)
    if not tool_python().exists():
        subprocess.run([sys.executable, "-m", "venv", str(TOOL / ".venv")], check=True)
    subprocess.run([str(tool_python()), "-m", "pip", "install", "--quiet", "--disable-pip-version-check", "--no-deps",
                    "--only-binary", ":all:", "--require-hashes", "-r", str(Path(__file__).with_name("librerias.txt"))],
                   check=True)
    subprocess.run([str(tool_python()), str(TOOL / "mtk.py"), "rl", "--help"], check=True, stdout=subprocess.DEVNULL)
    print("mtkclient está listo.")
    require_driver()
    print("El controlador USB está instalado. Ya se puede hacer la copia.")


def tool_python():
    return TOOL / ".venv" / "Scripts" / "python.exe"


def require_driver():
    if not USB_DRIVER.exists():
        raise Problem("falta el controlador USB. Instálalo con esta orden y reinicia el PC:\n\n"
                      "    winget install --id daynix.UsbDk --exact")


def check_cable():
    print("Conecta el reloj al PC con el cable, sin tocar ningún botón, y espera a que arranque.\n"
          "Buscando durante 2 minutos...", flush=True)
    end = time.monotonic() + 120
    while time.monotonic() < end:
        if clock_is_connected():
            print("El PC ve el reloj: el cable sirve.")
            return
        time.sleep(0.5)
    raise Problem("el PC no ve el reloj. Prueba otro cable (muchos solo cargan) u otro puerto")


def keep_awake():
    """Que Windows no se duerma a mitad: se le pide mientras dure este programa."""
    continuous, system_required = 0x80000000, 0x00000001
    ctypes.windll.kernel32.SetThreadExecutionState(ctypes.c_uint(continuous | system_required))


def main(arguments):
    folder = PROJECT / "copias" / "original"
    match arguments:
        case ["preparar"]:
            prepare()
        case ["cable"]:
            check_cable()
        case ["guardar", target]:
            duplicate(folder, target)
        case []:
            if not tool_python().exists():
                raise Problem("primero hay que lanzar: copia.py preparar")
            require_driver()
            folder.mkdir(parents=True, exist_ok=True)
            used = sum(path.stat().st_size for path in folder.rglob("*") if path.is_file())
            if shutil.disk_usage(folder).free + used < FREE_SPACE:
                raise Problem("hacen falta 10 GB libres en este disco")
            keep_awake()
            Backup(folder, [str(tool_python()), str(TOOL / "mtk.py")]).run()
        case _:
            print(__doc__)


if __name__ == "__main__":
    try:
        main(sys.argv[1:])
    except Problem as problem:
        sys.exit(f"\nPARADO: {problem}.\nEn el reloj no se ha cambiado nada.")
    except subprocess.CalledProcessError as error:
        sys.exit(f"\nPARADO: ha fallado {error.cmd[0]}. El motivo está justo encima.")
    except KeyboardInterrupt:
        sys.exit("\nLo has parado tú. Al volver a lanzarlo sigue por donde iba.")
