"""Prueba el asistente de la copia con un reloj de mentira:  python tests/copia/prueba_copia.py"""
import contextlib
import io
import os
import struct
import sys
import tempfile
import unittest
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools" / "copia"))
from copia import ESSENTIAL, SECTOR, Backup, Problem, duplicate, read_table

NAMES = [*sorted(ESSENTIAL), "userdata"]


def make_image(path):
    sectors = 64 + 8 * len(NAMES) + 1
    image = bytearray(os.urandom(sectors * SECTOR))
    entries = bytearray(128 * 128)
    for index, name in enumerate(NAMES):
        first = 64 + 8 * index
        struct.pack_into("<16s16sQQQ72s", entries, index * 128, b"\1" * 16, b"\2" * 16, first, first + 7, 0,
                         name.encode("utf-16-le"))
    header = bytearray(struct.pack("<8sIIIIQQQQ16sQIII", b"EFI PART", 0x10000, 92, 0, 0, 1, sectors - 1, 34, sectors - 34,
                                   b"\3" * 16, 2, 128, 128, zlib.crc32(entries)))
    struct.pack_into("<I", header, 16, zlib.crc32(header))
    image[SECTOR:SECTOR + 92] = header
    image[2 * SECTOR:2 * SECTOR + len(entries)] = entries
    image[-SECTOR:-SECTOR + 8] = b"EFI PART"
    path.write_bytes(image)


class BackupTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        # Con espacios y tildes, como puede ser la carpeta de cualquiera.
        self.root = Path(temporary.name) / "Mi reló"
        self.root.mkdir()
        self.image = self.root / "reloj.img"
        make_image(self.image)
        os.environ["RELOJ"] = str(self.image)
        self.folder = self.root / "copia"

    def run_backup(self, failure="", is_connected=lambda: False):
        os.environ["FALLO"] = failure
        with contextlib.redirect_stdout(io.StringIO()) as output:
            Backup(self.folder, [sys.executable, str(Path(__file__).with_name("reloj.py"))], is_connected, rest=0).run()
        return output.getvalue()

    def orders(self):
        orders = self.image.with_name("ordenes.txt")
        lines = orders.read_text(encoding="utf-8").splitlines()
        orders.unlink()
        return lines

    def test_reads_everything_twice_and_verifies_it(self):
        self.assertIn("COPIA COMPROBADA: 11 particiones", self.run_backup())
        self.assertEqual(["printgpt", "r", "r", "rf", "rl"], self.orders())
        self.assertEqual(self.image.read_bytes(), (self.folder / "completa.bin").read_bytes())
        self.assertEqual(14, len((self.folder / "SHA256SUMS.txt").read_text().splitlines()))

    def test_each_step_waits_until_the_clock_is_unplugged(self):
        orders = self.image.with_name("ordenes.txt")
        still_connected = {step: 2 for step in range(5)}

        def is_connected():
            step = len(orders.read_text(encoding="utf-8").splitlines()) if orders.exists() else 0
            still_connected[step] -= 1
            return still_connected[step] >= 0

        self.run_backup(is_connected=is_connected)
        self.assertEqual(5, len(self.orders()))
        self.assertTrue(all(left < 0 for left in still_connected.values()), still_connected)

    def test_stops_if_the_clock_does_not_answer(self):
        with self.assertRaisesRegex(Problem, "lista de particiones"):
            self.run_backup("conexion")
        self.assertEqual(["printgpt"], self.orders())

    def test_goes_on_where_it_was_cut(self):
        with self.assertRaisesRegex(Problem, "tabla|final"):
            self.run_backup("corte")
        self.assertFalse((self.folder / "completa.bin").exists())
        self.orders()
        self.run_backup()
        self.assertEqual(["printgpt", "rf", "rl"], self.orders())

    def test_reads_only_the_partitions_that_are_missing(self):
        self.run_backup()
        (self.folder / "particiones" / "userdata.bin").write_bytes(b"a medias")
        self.orders()
        with self.assertRaisesRegex(Problem, "faltan por leer userdata"):
            self.run_backup("corte")
        self.assertFalse((self.folder / "SHA256SUMS.txt").exists())
        self.assertEqual(["rl --skip " + ",".join(sorted(ESSENTIAL))], self.orders())

    def test_two_different_readings_are_not_a_backup(self):
        with self.assertRaisesRegex(Problem, "no coinciden en nvram"):
            self.run_backup("ruido")
        self.assertFalse((self.folder / "SHA256SUMS.txt").exists())
        self.orders()
        self.assertIn("COPIA COMPROBADA", self.run_backup())
        self.assertEqual(1, len(self.orders()))

    def test_a_damaged_table_is_noticed(self):
        data = bytearray(self.image.read_bytes())
        data[2 * SECTOR + 40] ^= 1
        self.image.write_bytes(data)
        with self.assertRaisesRegex(Problem, "dañada"):
            read_table(self.image)

    def test_the_second_copy_is_read_again(self):
        with self.assertRaisesRegex(Problem, "primero"):
            duplicate(self.folder, self.root / "otro")
        self.run_backup()
        with contextlib.redirect_stdout(io.StringIO()):
            duplicate(self.folder, self.root / "otro")
        self.assertEqual(self.image.read_bytes(), (self.root / "otro" / "copia-reloj" / "completa.bin").read_bytes())
        with self.assertRaisesRegex(Problem, "ya existe"):
            duplicate(self.folder, self.root / "otro")

        (self.folder / "boot1.bin").write_bytes(b"otra cosa")
        with contextlib.redirect_stdout(io.StringIO()), self.assertRaisesRegex(Problem, "boot1.bin no se ha copiado bien"):
            duplicate(self.folder, self.root / "tercero")


if __name__ == "__main__":
    unittest.main()
