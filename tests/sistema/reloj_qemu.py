"""Arranca las imágenes de verdad en un ordenador ARM imitado por QEMU, sin ventana ni sonido.

El núcleo es el de Alpine y las piezas son otras: dice si el sistema se abre y si Perihelio funciona encima, pero no si los
controladores del reloj responden. Eso solo lo dice el reloj.
"""
import gzip
import json
import shutil
import socket
import struct
import subprocess
import sys
import time
import uuid
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(PROJECT / "tools" / "sistema"), str(PROJECT / "tools" / "prueba")]
import bajar  # noqa: E402
import sistema  # noqa: E402

base = sistema.base
QEMU = PROJECT / "herramientas" / "qemu" / ("qemu-system-arm.exe" if sys.platform == "win32" else "qemu-system-arm")
SECTOR = 512
MODULES = ["loop", "virtio_mmio", "virtio_blk", "ext4", "virtio-gpu", "virtio_input", "evdev", "virtio_net", "af_packet"]


def free_port():
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        return probe.getsockname()[1]


def read_test_kernel():
    """El núcleo de Alpine y los módulos que hacen falta, en el orden en que hay que cargarlos."""
    package = bajar.open_apk(dict(bajar.packages("pruebas"))["linux-virt"])
    entries = {entry.name: entry for entry in package}

    def read(name):
        entry = entries[name]
        return package.extractfile(entry).read()

    folder = next(name for name in entries if name.endswith("modules.dep")).rsplit("/", 1)[0]
    needs = dict(line.split(":") for line in read(f"{folder}/modules.dep").decode().splitlines())
    order = []

    def want(path):
        for need in needs[path].split():
            want(need)
        if path not in order:
            order.append(path)

    for module in MODULES:
        found = [path for path in needs if path.rsplit("/", 1)[1] in (f"{module}.ko.gz", f"{module.replace('_', '-')}.ko.gz")]
        if found:
            want(found[0])
    modules = {f"{number:02}-{path.rsplit('/', 1)[1][:-3]}": gzip.decompress(read(f"{folder}/{path}"))
               for number, path in enumerate(order)}
    return read("boot/vmlinuz-virt"), modules


def write_disk(path, partitions):
    """Un disco GPT con esas particiones, que es como el núcleo sabe cómo se llaman. Devuelve dónde empieza cada una."""
    first, entries, places, at = 2048, b"", {}, 2048
    for name, data in partitions.items():
        sectors = (data.stat().st_size if isinstance(data, Path) else len(data)) // SECTOR
        entries += struct.pack("<16s16sQQQ72s", uuid.UUID("0fc63daf-8483-4772-8e79-3d69d8477de4").bytes_le,
                               uuid.uuid5(uuid.NAMESPACE_DNS, name).bytes_le, at, at + sectors - 1, 0, name.encode("utf-16-le"))
        places[name] = (at * SECTOR, sectors * SECTOR)
        at += sectors
    entries, last = entries.ljust(128 * 128, b"\0"), at + 32

    def header(here, other, table):
        fields = [b"EFI PART", 0x10000, 92, 0, 0, here, other, 34, last - 33, uuid.uuid5(uuid.NAMESPACE_DNS, "reloj").bytes_le,
                  table, 128, 128, zlib.crc32(entries)]
        fields[3] = zlib.crc32(struct.pack("<8sIIIIQQQQ16sQIII", *fields))
        return struct.pack("<8sIIIIQQQQ16sQIII", *fields).ljust(SECTOR, b"\0")

    protective = bytes(446) + struct.pack("<B3sB3sII", 0, b"\0\2\0", 0xEE, b"\xff" * 3, 1, last) + bytes(48) + b"\x55\xaa"
    with path.open("wb") as disk:
        disk.write((protective + header(1, last, 2) + entries).ljust(first * SECTOR, b"\0"))
        for data in partitions.values():
            if isinstance(data, Path):
                with data.open("rb") as source:
                    shutil.copyfileobj(source, disk, 2**24)
            else:
                disk.write(data)
        disk.write(entries + header(last, 1, last - 32))
    return places


class Emulated:
    def __init__(self, folder, recovery, cache, others=None, boot=None, network=False, options="", pages=1):
        folder.mkdir(parents=True, exist_ok=True)
        self.folder, self.disk = folder, folder / "disco.bin"
        kernel, modules = read_test_kernel()
        loader = ("#!/busybox sh\nexport PATH=/\nfor m in /modulos/*; do\n"
                  # Con dos páginas acepta el cambio de una a otra, pero solo enseña la primera: no sirve para hacer fotos.
                  f"case $m in *drm_kms_helper*) o=drm_fbdev_overalloc={pages * 100};; *) o=;; esac; busybox insmod $m $o; done\n"
                  # Como lo encuentra el reloj, antes de que nadie lo toque. Con 0 está perfecto.
                  "busybox sleep 1; busybox mount -t sysfs s /sys; numero=$(busybox cat /sys/class/block/vda2/dev); busybox umount /sys\n"
                  "busybox mknod /dev/disco b ${numero%:*} ${numero#*:}; /e2fsck -fn /dev/disco; echo \"REVISION DE CACHE: $?\"\nexec /init\n")
        # Lo de la prueba va detrás de la memoria de arranque de verdad, que no se toca: el núcleo junta las dos.
        ramdisk = base.BootImage(boot or recovery).part("ramdisk")
        reader = zlib.decompressobj(31)
        reader.decompress(ramdisk)
        ramdisk = ramdisk[:len(ramdisk) - len(reader.unused_data)]
        ramdisk += bytes(-len(ramdisk) % 4) + self.test_ramdisk(loader, modules)
        (folder / "nucleo").write_bytes(kernel)
        (folder / "memoria").write_bytes(ramdisk)
        self.places = write_disk(self.disk, {"recovery": recovery, "cache": cache, **(others or {})})
        self.network, self.options = network, options
        self.process = self.control = None

    @staticmethod
    def test_ramdisk(loader, modules):
        archive = bytearray()

        def add(number, name, mode, data=b""):
            fields = (number, mode, 0, 0, 1, 0, len(data), 0, 0, 0, 0, len(name) + 1, 0)
            archive.extend(b"070701" + b"".join(b"%08X" % field for field in fields) + name.encode() + b"\0")
            archive.extend(bytes(-len(archive) % 4) + data)
            archive.extend(bytes(-len(archive) % 4))

        add(101, "cargar.sh", 0o100755, loader.encode())
        add(102, "modulos", 0o040755)
        for number, (name, data) in enumerate(modules.items(), start=103):
            add(number, f"modulos/{name}", 0o100644, data)
        add(90, "lib", 0o040755)
        pieces = {**dict(bajar.packages("pruebas")), **dict(bajar.packages("reloj"))}
        for number, (package, file, name) in enumerate((
                ("e2fsprogs", "sbin/e2fsck", "e2fsck"), ("musl", "lib/ld-musl-armhf.so.1", None), ("libgcc", "libgcc_s.so.1", None), ("e2fsprogs-libs", "libext2fs.so.2", None),
                ("e2fsprogs-libs", "libe2p.so.2", None), ("libcom_err", "libcom_err.so.2", None), ("libblkid", "libblkid.so.1", None),
                ("libuuid", "libuuid.so.1", None), ("libeconf", "libeconf.so.0", None)), start=200):
            content = bajar.open_apk(pieces[package])
            entry = next(entry for entry in content if entry.name.endswith(file))
            add(number, name or f"lib/{file.rsplit('/', 1)[-1]}", 0o100755, content.extractfile(entry).read())
        add(0, "TRAILER!!!", 0)
        return gzip.compress(bytes(archive), 1, mtime=0)

    def start_up(self):
        port = free_port()
        network = ["-netdev", "user,id=red", "-device", "virtio-net-device,netdev=red"] if self.network else ["-nic", "none"]
        self.serial = (self.folder / "consola.txt").open("wb")
        self.process = subprocess.Popen(
            [str(QEMU), "-machine", "virt", "-global", "virtio-mmio.force-legacy=false", "-cpu", "max", "-smp", "4", "-m", "1024", "-display", "none", "-audio", "none",
             "-serial", "stdio", "-monitor", "none", "-qmp", f"tcp:127.0.0.1:{port},server=on,wait=off", "-no-reboot",
             "-kernel", "nucleo", "-initrd", "memoria", "-append", f"console=ttyAMA0 rdinit=/cargar.sh androidboot.bootreason=prueba {self.options}",
             "-drive", "if=none,id=disco,format=raw,file=disco.bin", "-device", "virtio-blk-device,drive=disco",
             "-device", "virtio-gpu-device,xres=480,yres=800", "-device", "virtio-multitouch-device",
             "-device", "virtio-keyboard-device", *network],
            cwd=self.folder, stdin=subprocess.DEVNULL, stdout=self.serial, stderr=subprocess.STDOUT)
        for _ in range(50):
            try:
                self.control = socket.create_connection(("127.0.0.1", port), timeout=20)
                break
            except OSError:
                time.sleep(0.2)
        self.answers = self.control.makefile("r", encoding="utf-8")
        self.answers.readline()
        self.order("qmp_capabilities")

    def order(self, name, **arguments):
        self.control.sendall(json.dumps({"execute": name, "arguments": arguments}).encode() + b"\n")
        while True:
            answer = json.loads(self.answers.readline())
            if "error" in answer:
                raise RuntimeError(answer["error"]["desc"])
            if "return" in answer:
                return answer["return"]

    def screenshot(self, name):
        """Como la ve quien mira el reloj, que la tiene tumbada."""
        from PIL import Image
        raw = self.folder / "pantalla.ppm"
        self.order("screendump", filename=str(raw.resolve()))
        target = self.folder / name
        Image.open(raw).transpose(Image.Transpose.ROTATE_270).save(target)
        return target

    def read(self, partition, start=0, size=None):
        with self.disk.open("rb") as disk:
            disk.seek(self.places[partition][0] + start)
            return disk.read(size or self.places[partition][1])

    def notes(self):
        return self.read("recovery", base.NOTES_START, base.NOTES_SIZE).split(b"\0")[0].decode(errors="replace")

    def touch(self, *points, pause=0.12):
        """Pone el dedo en el primer punto, lo lleva por los demás y lo levanta. En puntos de la pantalla tumbada."""
        def send(kind, **data):
            return {"type": "mtt", "data": {"type": kind, "slot": 0, "tracking-id": 1, "axis": "x", "value": 0, **data}}
        def press(down):
            return {"type": "btn", "data": {"button": "touch", "down": down}}
        for number, (x, y) in enumerate(points):
            moves = [send("data", axis=axis, value=int(value * 0x7FFF / size)) for axis, value, size in (("x", x, 800), ("y", y, 480))]
            down = [send("begin"), press(True)] if number == 0 else []
            self.order("input-send-event", events=[*down, *moves])
            time.sleep(pause)
        self.order("input-send-event", events=[send("end"), press(False)])

    def console(self):
        return (self.folder / "consola.txt").read_text(encoding="utf-8", errors="replace")

    def wait_for(self, text, seconds):
        until = time.time() + seconds
        while time.time() < until and self.process.poll() is None:
            if text in self.notes():
                return True
            if b"Kernel panic" in (self.folder / "consola.txt").read_bytes():
                raise RuntimeError("el núcleo se ha parado: mira consola.txt")
            time.sleep(0.5)
        return text in self.notes()

    def stop(self):
        """Como quitarle la corriente: sin avisar."""
        if self.process:
            self.process.kill()
            self.process.wait()
            self.serial.close()
