"""Prueba el asistente que escribe, con un reloj de mentira:  python tests/prueba/prueba_grabar.py"""
import contextlib
import hashlib
import io
import os
import struct
import sys
import tempfile
import time
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools" / "prueba"))
import montar
from grabar import SIZES, Flasher, Problem, Unsure, ext4

SIZES["cache"] = 0x100000  # La de verdad mide 128 MB.


def make_image(dtbo=b"dtbo" * 50):
    """Una recuperación con la misma forma que la del reloj: núcleo, contenido, firma y pie. Sin dtbo, es el arranque."""
    parts = [b"nucleo" * 300, os.urandom(6000), b"", dtbo, b"dtb" * 90]
    data = bytearray(2048)
    data[:8] = b"ANDROID!"
    for at, value in ((8, len(parts[0])), (16, len(parts[1])), (36, 2048), (40, 2), (1632, len(parts[3])), (1648, len(parts[4]))):
        struct.pack_into("<I", data, at, value)
    total = hashlib.sha1()
    for part in parts:
        data += part + bytes(-len(part) % 2048)
        total.update(part + struct.pack("<I", len(part)))
    data[576:596] = total.digest()
    data += bytes(-len(data) % 4096)
    end = len(data)
    data += b"AVB0" + b"firma" * 100
    size = len(data) - end
    data = data.ljust(SIZES["recovery"], b"\0")
    data[-64:] = struct.pack(">4sIIQQQ", b"AVBf", 1, 0, end, end, size).ljust(64, b"\0")
    return bytes(data)


def make_cache(notes, kept=bytes(4096)):
    """Lo justo de un ext4 con tres archivos: la tabla en el bloque 2, la carpeta en el 8 y los archivos detrás."""
    data = bytearray(64 * ext4.BLOCK)
    data[1080:1082], data[1024 + ext4.LABEL:1024 + ext4.LABEL + 9] = b"\x53\xef", b"perihelio"
    struct.pack_into("<I", data, 1028, 64)
    struct.pack_into("<H", data, 1024 + 88, 256)
    struct.pack_into("<I", data, ext4.BLOCK + 8, 2)
    for number, block, size in ((2, 8, ext4.BLOCK), (12, 9, len(notes)), (13, 10, 11), (14, 11, len(kept))):
        at = 2 * ext4.BLOCK + (number - 1) * 256
        struct.pack_into("<I", data, at + 4, size)
        struct.pack_into("<HHHHIIHHI", data, at + 40, 0xF30A, 1, 4, 0, 0, 0, 1, 0, block)
    struct.pack_into("<IHBB8sIHBB4sIHBB12s", data, 8 * ext4.BLOCK, 12, 16, 8, 1, b"wifi.txt", 13, 12, 4, 1, b"hora",
                     14, ext4.BLOCK - 28, 12, 1, b"guardado.tar")
    data[11 * ext4.BLOCK:11 * ext4.BLOCK + len(kept)] = kept
    data[9 * ext4.BLOCK:9 * ext4.BLOCK + len(notes)] = notes
    return bytes(data)


LOCKED = struct.pack("<7I", 0x4D4D4D4D, 4, 0x3C, 1, 1, 0, 0x45454545) + b"h" * 32
RECOVERY, BOOT = make_image(), make_image(dtbo=b"")


class FlasherTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name) / "Mi reló"
        self.clock, self.originals, self.work = root / "reloj", root / "copia", root / "trabajo"
        self.clock.mkdir(parents=True)
        (self.originals / "particiones").mkdir(parents=True)
        seccfg = bytearray(LOCKED.ljust(SIZES["seccfg"], b"\0"))
        seccfg[131072:131080] = b"propios!"
        self.start = {"boot": BOOT, "recovery": RECOVERY, "seccfg": bytes(seccfg), "para": bytes(2560) + b"\1".ljust(SIZES["para"] - 2560, b"\0"),
                      "cache": os.urandom(SIZES["cache"])}
        sums = []
        for name, data in self.start.items():
            self.put(name, data)
            (self.originals / "particiones" / f"{name}.bin").write_bytes(data)
            sums.append(f"{hashlib.sha256(data).hexdigest()}  particiones/{name}.bin\n")
        (self.originals / "SHA256SUMS.txt").write_text("".join(sums), encoding="utf-8")
        self.image = root / "prueba.bin"
        self.image.write_bytes(montar.build_image(RECOVERY, b"programa"))
        self.system = root / "sistema"
        self.system.mkdir()
        (self.system / "recovery-perihelio.bin").write_bytes(montar.build_image(RECOVERY, b"sistema", {"otro": b"programa"}))
        self.boot = montar.build_boot(BOOT, montar.make_ramdisk(os.urandom(20000)))
        (self.system / "boot-perihelio.bin").write_bytes(self.boot)
        (self.system / "cache-perihelio.bin").write_bytes(make_cache(b"== Wifi\n".ljust(4096, b"\0")))
        os.environ["RELOJ"] = str(self.clock)

    def put(self, name, data):
        (self.clock / f"{name}.bin").write_bytes(data)

    def get(self, name):
        return (self.clock / f"{name}.bin").read_bytes()

    def act(self, action, failure="", answer="si"):
        os.environ["FALLO"] = failure
        command = [sys.executable, str(Path(__file__).with_name("reloj_grabable.py"))]
        with contextlib.redirect_stdout(io.StringIO()) as output:
            flasher = Flasher(self.originals, self.image, self.work, command, lambda: False, rest=0, ask=lambda _: answer,
                              system=self.system)
            getattr(flasher, action)()
        return output.getvalue()

    def writes(self):
        orders = (self.clock / "ordenes.txt").read_text(encoding="utf-8").splitlines()
        return [order for order in orders if not order.startswith("r ")]

    def assert_untouched(self):
        self.assertEqual([], self.writes())
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})

    def test_the_whole_way_there_and_back(self):
        self.assertIn("ENSAYO COMPROBADO", self.act("rehearse"))
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})
        self.assertIn("DESBLOQUEADO", self.act("unlock"))
        self.assertIn("PRUEBA GRABADA", self.act("install"))
        self.assertEqual(self.image.read_bytes(), self.get("recovery"))

        noted = bytearray(self.get("recovery"))
        noted[montar.NOTES_START:montar.NOTES_START + 5] = "día\n".encode()
        self.put("recovery", noted)
        self.act("collect")
        self.assertEqual("día\n", (self.work / "programa.txt").read_bytes().decode())
        self.assertIn("prueba", self.act("status"))

        self.assertIn("DESHECHO", self.act("undo"))
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})
        self.assertEqual(["w recovery", "w recovery", "da seccfg unlock", "w recovery", "w recovery", "w seccfg"], self.writes())
        self.assertIn("nada que deshacer", self.act("undo"))

    def assert_system_is_in(self):
        for name in ("boot", "recovery", "cache"):
            image, now = (self.system / f"{name}-perihelio.bin").read_bytes(), self.get(name)
            if name == "cache":
                self.assertLess(abs(time.time() - int(ext4.read_file(now, "hora"))), 60)
                now = ext4.replace_file(now, "hora", ext4.read_file(image, "hora"))
            self.assertEqual(image, now[:len(image)])

    def test_the_system_goes_in_and_out(self):
        self.act("unlock")
        # Android escribe en cache cuando quiere: lo que hay que devolver es lo último que tenía.
        self.put("cache", latest := os.urandom(SIZES["cache"]))
        self.assertIn("PERIHELIO GRABADO", self.act("install_system"))
        self.assert_system_is_in()
        self.assertEqual("w cache,recovery,boot", self.writes()[-1])
        self.assertIn("se perderán", self.act("install_system"))

        self.assertIn("Arranque: Perihelio", self.act("status"))

        # Ha arrancado Xiaomi, que repone la recuperación: lo que pasó con el wifi sigue en cache.
        self.put("recovery", RECOVERY)
        self.assertIn("REGISTRO SACADO", self.act("collect"))
        self.assertEqual("== Wifi\n", (self.work / "wifi.txt").read_bytes().decode())

        # El reloj ha usado el sitio de detrás de nuestra imagen para bajarse otra versión.
        self.put("cache", self.get("cache")[:-4096] + b"version nueva".ljust(4096, b"\0"))
        self.assertIn("REPUESTA", self.act("restore"))
        self.assertEqual(latest, self.get("cache"))
        self.assertEqual((BOOT, RECOVERY), (self.get("boot"), self.get("recovery")))
        self.assertIn("nada que reponer", self.act("restore"))

    def test_only_the_memory_changes_in_the_start(self):
        before, after = montar.BootImage(BOOT), montar.BootImage(self.boot)
        for name in ("kernel", "second", "dtbo", "dtb"):
            self.assertEqual(before.part(name), after.part(name))
        self.assertEqual((BOOT[:16], BOOT[20:576], BOOT[596:2048]), (self.boot[:16], self.boot[20:576], self.boot[596:2048]))
        places = [struct.unpack_from(">QQQ", image, len(image) - 52) for image in (BOOT, self.boot)]
        signatures = [image[at:at + size] for image, (_, at, size) in zip((BOOT, self.boot), places)]
        self.assertEqual(signatures[0], signatures[1])
        self.assertGreaterEqual(places[1][1], places[1][0])
        self.assertEqual((BOOT[-64:-52], BOOT[-28:]), (self.boot[-64:-52], self.boot[-28:]))

    def test_it_refuses_a_start_it_could_not_put_back(self):
        self.act("unlock")
        self.put("boot", other := BOOT[:9000] + bytes(len(BOOT) - 9000))
        with self.assertRaisesRegex(Problem, "no se podría volver atrás"):
            self.act("install_system")
        self.assertEqual(other, self.get("boot"))
        self.put("boot", BOOT)
        foreign = bytearray(self.boot)
        foreign[2100] ^= 1
        (self.system / "boot-perihelio.bin").write_bytes(foreign)
        with self.assertRaises((Problem, montar.Problem)):
            self.act("install_system")
        self.assertEqual(BOOT, self.get("boot"))

    def test_a_half_written_start_can_be_finished_or_put_back(self):
        self.act("unlock")
        for action in ("install_system", "restore"):
            self.put("boot", self.boot[:len(BOOT) // 2] + BOOT[len(BOOT) // 2:])
            self.assertIn("Arranque: a medias", self.act("status"))
            self.act(action)
            self.assertEqual(self.boot if action == "install_system" else BOOT, self.get("boot"))

    def test_a_new_version_keeps_what_the_user_had(self):
        self.act("unlock")
        self.act("install_system")
        kept = b"alarmas y wifi".ljust(4096, b"\0")
        self.put("cache", ext4.replace_file(self.get("cache"), "guardado.tar", kept))
        self.assertIn("Se conservan", self.act("install_system"))
        self.assertEqual(kept, ext4.read_file(self.get("cache"), "guardado.tar"))

    def test_the_system_survives_a_cable_that_drops(self):
        self.act("unlock")
        for failure in ("se corta", "se corta escribiendo", "se corta leyendo"):
            self.act("install_system", failure)
            self.assert_system_is_in()
        (self.clock / "a medias").unlink()
        self.act("undo", "se corta escribiendo")
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})

    def test_a_restore_that_was_cut_can_be_finished(self):
        self.act("unlock")
        self.act("install_system")
        with self.assertRaises(Unsure):
            self.act("restore", "a medias")
        self.assertIn("REPUESTA", self.act("restore"))
        self.assertEqual(self.start["cache"], self.get("cache"))

    def test_a_half_done_restore_does_not_replace_what_was_saved(self):
        self.act("unlock")
        self.act("install_system")
        with self.assertRaises(Unsure):
            self.act("restore", "a medias")
        self.act("install_system")
        self.act("undo")
        self.assertEqual(self.start["cache"], self.get("cache"))

    def test_the_system_needs_an_unlocked_clock_and_a_yes(self):
        with self.assertRaisesRegex(Problem, "bloqueado"):
            self.act("install_system")
        self.act("unlock")
        with self.assertRaisesRegex(Problem, "no has dicho que sí"):
            self.act("install_system", answer="")
        self.assertEqual(["da seccfg unlock"], self.writes())

    def test_it_does_not_write_without_a_yes(self):
        for action in ("rehearse", "unlock"):
            with self.assertRaisesRegex(Problem, "no has dicho que sí"):
                self.act(action, answer="")
        self.assert_untouched()

    def test_it_notices_a_write_that_fails_in_silence(self):
        self.act("unlock")
        for failure in ("no escribe", "a medias", "no lee después"):
            (self.clock / "escrito").unlink()
            self.put("recovery", RECOVERY)
            with self.subTest(failure), self.assertRaises(Unsure):
                self.act("install", failure)

    def test_the_rehearsal_is_not_fooled_by_a_clock_that_ignores_it(self):
        for failure in ("no escribe", "a medias"):
            with self.subTest(failure), self.assertRaises(Unsure):
                self.act("rehearse", failure)
            self.put("recovery", RECOVERY)

    def test_an_interrupted_rehearsal_can_go_on(self):
        with self.assertRaises(Unsure):
            self.act("rehearse", "no lee después")
        self.assertNotEqual(RECOVERY, self.get("recovery"))
        self.assertIn("ENSAYO COMPROBADO", self.act("rehearse"))
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})

    def test_it_tries_again_when_the_cable_cuts_out_while_connecting(self):
        output = self.act("rehearse", "se corta")
        self.assertIn("ENSAYO COMPROBADO", output)
        self.assertEqual(5, output.count("se repite"))
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})

    def test_it_writes_again_when_the_cable_cuts_out_halfway(self):
        self.act("unlock")
        output = self.act("install", "se corta escribiendo")
        self.assertIn("PRUEBA GRABADA", output)
        self.assertEqual(1, output.count("Se ha cortado mientras escribía"))
        self.assertEqual(self.image.read_bytes(), self.get("recovery"))

    def test_it_goes_on_from_a_half_written_recovery(self):
        self.act("unlock")
        self.put("recovery", self.image.read_bytes()[:4096] + RECOVERY[4096:])
        self.assertIn("a medias", self.act("status"))
        self.assertIn("PRUEBA GRABADA", self.act("install"))

    def test_it_gives_up_if_it_never_connects(self):
        with self.assertRaisesRegex(Problem, "antes de empezar"):
            self.act("unlock", "nunca conecta")
        self.assertEqual(5, len((self.clock / "ordenes.txt").read_text(encoding="utf-8").splitlines()))

    def test_a_damaged_recovery_can_be_put_back_without_locking(self):
        self.act("unlock")
        lock = self.get("seccfg")
        self.put("recovery", RECOVERY[:9000] + bytes(len(RECOVERY) - 9000))
        with self.assertRaisesRegex(Problem, "reponer"):
            self.act("install")
        self.assertIn("REPUESTA", self.act("restore"))
        self.assertEqual((RECOVERY, lock), (self.get("recovery"), self.get("seccfg")))

    def test_a_broken_lock_can_be_undone(self):
        with self.assertRaises(Unsure):
            self.act("unlock", "bloqueo roto")
        self.assertIn("NO SE ENTIENDE", self.act("status"))
        with self.assertRaises(Problem):
            self.act("install")
        self.act("undo")
        self.assertEqual(self.start, {name: self.get(name) for name in self.start})

    def test_an_unlock_that_does_nothing_is_not_a_success(self):
        with self.assertRaisesRegex(Problem, "sigue bloqueado"):
            self.act("unlock", "no escribe")

    def test_it_does_not_install_while_locked(self):
        with self.assertRaisesRegex(Problem, "está bloqueado"):
            self.act("install")
        self.assert_untouched()

    def test_it_waits_for_android_to_finish(self):
        self.start["para"] = b"boot-recovery".ljust(SIZES["para"], b"\0")
        self.put("para", self.start["para"])
        with self.assertRaisesRegex(Problem, "órdenes pendientes"):
            self.act("unlock")
        self.assert_untouched()
        self.start["para"] = bytes(SIZES["para"])
        self.put("para", self.start["para"])
        self.act("unlock")
        self.put("para", b"boot-recovery".ljust(SIZES["para"], b"\0"))
        with self.assertRaisesRegex(Problem, "orden pendiente"):
            self.act("install")

    def test_it_refuses_another_clock(self):
        for action, name in (("rehearse", "recovery"), ("unlock", "seccfg")):
            other = bytearray(self.start[name])
            other[40] ^= 1
            self.put(name, other)
            with self.subTest(name), self.assertRaises(Problem):
                self.act(action)
            self.put(name, self.start[name])
        self.assert_untouched()

    def test_it_refuses_a_damaged_backup_or_a_foreign_image(self):
        self.act("unlock")
        done = self.writes()
        image = bytearray(self.image.read_bytes())
        image[2100] ^= 1
        self.image.write_bytes(image)
        with self.assertRaisesRegex(Problem, "no está hecha con la recuperación"):
            self.act("install")
        path = self.originals / "particiones" / "recovery.bin"
        path.write_bytes(bytes(SIZES["recovery"]))
        with self.assertRaisesRegex(Problem, "ha cambiado"):
            self.act("undo")
        self.assertEqual(done, self.writes())


if __name__ == "__main__":
    unittest.main(verbosity=2)
