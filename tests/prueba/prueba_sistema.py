"""Prueba la imagen que se grabará en el reloj, con el programa ARM de verdad en un reloj imitado.

    python tools/prueba/montar.py
    herramientas/mtkclient/.venv/Scripts/python tests/prueba/prueba_sistema.py

Usa el Python de mtkclient porque trae Unicorn, que es quien ejecuta ARM. Deja en copias/prueba lo que se ve.
"""
import gzip
import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools" / "prueba"))
import montar
from reloj_arm import Clock

ABS, KEY, SYN = 3, 1, 0
# Consultas de la biblioteca de C al empezar, que siguen adelante sin respuesta.
HARMLESS = {"327", "sched_getaffinity", "ugetrlimit"}
COMMAND_LINE = "console=tty0 androidboot.serialno=SECRETO androidboot.bootreason=power_key bootopt=64S3,32N2,32N2"


def touch(x, y):
    """Un dedo en ese punto de la pantalla tumbada, contado como lo hace el táctil del reloj: hasta 800 x 480."""
    return [(ABS, 0x39, 0), (ABS, 0x35, x * 800 // 799), (ABS, 0x36, y * 480 // 479), (KEY, 0x14A, 1), (SYN, 2, 0), (SYN, 0, 0)]


LIFT = [(KEY, 0x14A, 0), (SYN, 2, 0), (SYN, 0, 0)]


def press(code):
    return [(KEY, code, 1), (SYN, 0, 0), (KEY, code, 0), (SYN, 0, 0)]


def unpack(ramdisk):
    """Lee el contenido como lo hace el núcleo: nombre -> (tipo y permisos, aparato, datos)."""
    archive, files, at = gzip.decompress(ramdisk), {}, 0
    while True:
        assert archive[at:at + 6] == b"070701" and at % 4 == 0
        fields = [int(archive[at + 6 + 8 * i:at + 14 + 8 * i], 16) for i in range(13)]
        name = archive[at + 110:at + 110 + fields[11] - 1].decode()
        start = (at + 110 + fields[11] + 3) & ~3
        if name == "TRAILER!!!":
            return files
        files[name] = (fields[1], (fields[9], fields[10]), archive[start:start + fields[6]])
        at = (start + fields[6] + 3) & ~3


class SystemTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.original = montar.ORIGINAL.read_bytes()
        cls.image = (montar.OUTPUT / "recovery-prueba.bin").read_bytes()
        start, size = montar.BootImage(cls.image).parts["ramdisk"]
        cls.ramdisk = cls.image[start:start + size]
        cls.files = unpack(cls.ramdisk)

    def start(self, **options):
        return Clock(**{"recovery": self.image, "command_line": COMMAND_LINE, **options}).run(self.files["init"][2])

    def notes(self, clock):
        disk = clock.disks["recovery"]
        return bytes(disk[montar.NOTES_START:montar.KERNEL_START]).rstrip(b"\0").decode()

    def color(self, clock, x, y):
        picture = clock.visible()
        return tuple(picture[(y * 800 + x) * 3:(y * 800 + x) * 3 + 3])

    def save(self, clock, name):
        (montar.OUTPUT / f"{name}.ppm").write_bytes(b"P6 800 480 255\n" + clock.visible())

    # --- La imagen ----------------------------------------------------------------------------------------------------

    def test_only_the_program_changes_in_the_original_image(self):
        start, size = montar.BootImage(self.original).parts["ramdisk"]
        allowed = [(576, 596), (start, start + size), (montar.MARK_START, montar.MARK_START + len(montar.MARK))]
        self.assertEqual(len(self.original), len(self.image))
        at = 0
        for first, last in allowed:
            self.assertEqual(self.original[at:first], self.image[at:first])
            at = last
        self.assertEqual(self.original[at:], self.image[at:])

    def test_the_kernel_finds_what_it_needs_at_start(self):
        self.assertEqual((0o100755, (0, 0)), self.files["init"][:2])
        self.assertEqual((0o020600, (5, 1), b""), self.files["dev/console"])
        self.assertEqual((0o020666, (1, 3), b""), self.files["dev/null"])
        self.assertTrue({"dev", "proc", "sys"} <= set(self.files))
        flags = struct.unpack_from("<I", self.files["init"][2], 36)[0]
        self.assertEqual(5, flags >> 24, "tiene que ser para ARM EABI 5")

    def test_it_refuses_an_image_with_something_in_the_gap(self):
        busy = bytearray(self.original)
        busy[montar.NOTES_START] = 1
        with self.assertRaisesRegex(montar.Problem, "no está vacío"):
            montar.build_image(bytes(busy), b"programa")

    # --- El programa --------------------------------------------------------------------------------------------------

    def test_shows_the_screen_and_follows_finger_and_buttons(self):
        points = [(70, 70), (730, 70), (400, 240), (70, 410), (730, 410)]
        events = [(5 + i, 66, touch(*point)) for i, point in enumerate(points)]
        events += [(5.3 + i, 66, LIFT) for i in range(len(points))]
        events += [(11, 64, press(115)), (12, 65, press(114)), (13, 65, press(248)), (14, 64, press(116))]
        clock = self.start(events=events, until=16)
        self.save(clock, "todo")
        for x, y in points:
            self.assertEqual((0x3F, 0xB9, 0x70), self.color(clock, x - 20, y + 20), (x, y))
        self.assertEqual((0xE0, 0x20, 0x20), self.color(clock, 445, 140))
        self.assertEqual((0x20, 0x50, 0xE0), self.color(clock, 600, 140))
        notes = self.notes(clock)
        self.assertEqual(5, notes.count("Toque en"))
        self.assertRegex(notes, "Toque en (399|400|401), (239|240|241)\n")
        for code in (114, 115, 116, 248):
            self.assertIn(f"Botón {code} ", notes)
        self.assertEqual([b"127", b"255"], clock.written_files["/sys/class/leds/lcd-backlight/brightness"])
        # Con volumen + deja de avisar al núcleo, pero lo que se ve sigue cambiando.
        self.assertLess(clock.frames[-1], 11.1)

    def test_it_does_not_touch_what_it_should_not(self):
        para = bytes(2560) + b"\1" + bytes(4096)
        clock = self.start(para=para, until=40)
        self.assertEqual(para, clock.disks["para"])
        self.assertNotIn("/dev/watchdog", clock.opened)
        self.assertTrue(clock.writes)
        for start, length in clock.writes:
            self.assertTrue(montar.NOTES_START <= start and start + length <= montar.LOG_END)
        # Ni el número de serie ni nada de la línea de arranque que no sea el motivo.
        self.assertIn("power_key", self.notes(clock))
        self.assertNotIn("SECRETO", self.notes(clock))
        self.assertNotIn("orden pendiente", self.notes(clock))
        kernel = clock.disks["recovery"][montar.KERNEL_START:montar.CRASH_START]
        self.assertIn(b"Linux version", kernel)
        self.assertEqual(set(), clock.unknown - HARMLESS)

    def test_it_leaves_an_unmarked_recovery_alone(self):
        clock = self.start(recovery=self.original, until=8)
        self.assertEqual([], clock.writes)
        self.assertEqual(self.original, clock.disks["recovery"])
        self.assertGreater(len(clock.frames), 5)

    def test_it_waits_for_a_late_screen(self):
        clock = self.start(screen_at=35.0, until=40)
        self.assertGreaterEqual(clock.frames[0], 35)

    def test_it_waits_for_late_storage(self):
        clock = self.start(disks_at=5.0, para=b"boot-recovery".ljust(4096, b"\0"), until=9)
        notes = self.notes(clock)
        self.assertRegex(notes, r"^ +1\.0 === Perihelio")
        self.assertIn("Pantalla: 480x800", notes)
        self.assertIn("orden pendiente", notes)

    def test_it_says_when_android_left_an_order(self):
        clock = self.start(para=b"boot-recovery".ljust(4096, b"\0"), until=6)
        self.assertIn("orden pendiente", self.notes(clock))

    def test_notes_continue_after_a_restart(self):
        first = self.start(until=12)
        second = self.start(recovery=bytes(first.disks["recovery"]), until=12)
        self.assertEqual(2, self.notes(second).count("=== Perihelio"))
        self.assertTrue(self.notes(second).startswith(self.notes(first)))

    def test_the_first_program_restarts_the_other_if_it_fails(self):
        clock = self.start(forks_return=50, until=10)
        self.assertGreaterEqual(clock.forks, 3)
        self.assertIn("se vuelve a lanzar", self.notes(clock))


if __name__ == "__main__":
    unittest.main(verbosity=2)
