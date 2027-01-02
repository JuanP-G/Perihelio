"""Arranca las imágenes que irán al reloj en un ARM imitado:  python tests/sistema/prueba_arranque.py

Necesita QEMU, las piezas de Alpine (bajar.py) y las imágenes ya montadas (sistema.py). Las cinco pruebas van a la vez y
tardan unos tres minutos. Las fotos quedan en copias/sistema/pruebas.
"""
import io
import sys
import tarfile
import time
import unittest
from concurrent.futures import ThreadPoolExecutor

from PIL import Image, ImageChops
from reloj_qemu import PROJECT, Emulated, sistema

ext4 = sistema.ext4
IMAGES = {name: sistema.OUTPUT / f"{name}-perihelio.bin" for name in ("boot", "recovery", "cache")}
SUPER = PROJECT / "copias" / "original" / "particiones" / "super.bin"
SCREEN = (800, 480)
WANTED = []  # Solo esas pruebas, si se escriben sus nombres detrás de la orden.


def difference(first, second):
    """Cuánta pantalla ha cambiado entre dos fotos, de 0 a 1."""
    changed = ImageChops.difference(Image.open(first).convert("L"), Image.open(second).convert("L"))
    return sum(changed.histogram()[24:]) / (SCREEN[0] * SCREEN[1])


def wait_for_clock(clock, name, seconds=110):
    """Espera a que se vea la hora: mucha tinta a los dos lados, donde van la primera cifra y la última. De día es
    blanca y de noche roja, así que se mira el rojo, que el cielo casi no lleva."""
    until = time.time() + seconds
    while time.time() < until:
        picture = clock.screenshot(name)
        sides = [Image.open(picture).convert("RGB").getchannel("R").crop((left, 150, left + 120, 340)) for left in (105, 580)]
        if all(0.05 < sum(side.histogram()[200:]) / (120 * 190) < 0.6 for side in sides):
            return picture
        time.sleep(2)
    raise AssertionError(f"no ha salido la hora:\n{clock.notes()}")


def images():
    data = {name: path.read_bytes() for name, path in IMAGES.items()}
    # Detrás de la imagen queda lo que hubiera en la partición, y tiene que dar igual.
    data["cache"] = data["cache"].ljust(sistema.CACHE_MB * 2**20, b"\xa5")
    return data


def normal_use():
    """Se enciende, se usa, se le quita la corriente de golpe y se enciende otra vez."""
    clock = Emulated(sistema.OUTPUT / "pruebas" / "normal", **images())
    try:
        clock.start_up()
        assert clock.wait_for("Abriendo Perihelio", 120), clock.notes()
        time.sleep(1)
        home = wait_for_clock(clock, "1-hora.png")
        assert "can't execute" not in clock.notes() and "not found" not in clock.notes(), clock.notes()
        assert "REVISION DE CACHE: 0" in clock.console(), clock.console()[-3000:]
        # Sin tocarlo, la hora tiene que cambiar sola.
        for _ in range(40):
            time.sleep(2)
            if difference(home, clock.screenshot("1-minuto.png")) > 0.001:
                break
        else:
            raise AssertionError("si nadie lo toca, la hora no cambia")
        home = clock.screenshot("1-hora.png")
        clock.touch(*((400, y) for y in range(8, 400, 28)))
        time.sleep(4)
        panel = clock.screenshot("2-panel.png")
        assert difference(home, panel) > 0.2, "deslizar desde arriba no abre el panel"
        seed = ext4.read_file(clock.read("cache"), "semilla")
    finally:
        clock.stop()
    assert seed != ext4.read_file(images()["cache"], "semilla"), "el azar guardado no cambia en cada arranque"
    clock.start_up()
    try:
        wait_for_clock(clock, "3-otra-vez.png", 170)
        notes = clock.notes()
        assert notes.count("sistema propio") == 2 and "Se ha cerrado" not in notes, notes
    finally:
        clock.stop()


def broken_system():
    """Con el sistema mal grabado lo dice en la pantalla, y no intenta abrirlo."""
    data = images()
    cache = bytearray(data["cache"])
    start, size = ext4.find_file(cache, "sistema.tar.gz")
    cache[start + size // 2] ^= 1
    clock = Emulated(sistema.OUTPUT / "pruebas" / "estropeado", data["recovery"], bytes(cache))
    try:
        clock.start_up()
        assert clock.wait_for("El sistema está mal grabado", 90) and clock.wait_for("en un minuto", 60), clock.notes()
        for _ in range(20):
            warning = Image.open(clock.screenshot("1-aviso.png")).convert("L")
            if sum(warning.histogram()[120:]) > 10000:
                break
            time.sleep(0.5)
        else:
            raise AssertionError("el aviso no se ve en la pantalla")
        assert "Abriendo Perihelio" not in clock.notes()
    finally:
        clock.stop()


def wifi_notes(clock):
    return ext4.read_file(clock.read("cache"), "wifi.txt").rstrip(b"\0").decode(errors="replace")


def no_wifi():
    """Si el chip no responde, el wifi se queda apagado y el reloj sigue. Aquí no hay chip."""
    if not SUPER.exists():
        return
    clock = Emulated(sistema.OUTPUT / "pruebas" / "sin-wifi", **images(), others={"super": SUPER}, pages=2)
    try:
        clock.start_up()
        assert clock.wait_for("Fin del wifi", 300), clock.notes()
        time.sleep(3)
    finally:
        clock.stop()
    # Con dos páginas de pantalla, que es como dibuja en el reloj.
    assert "virtual 480x1600" in clock.notes() and "Se ha cerrado" not in clock.notes(), clock.notes()
    saved = wifi_notes(clock)
    for expected in ("== Wifi", "Can't open device node(/dev/wmtdetect)", "Ha tardado más de 75 segundos", "nucleo: ",
                     "No ha aparecido /dev/wmtWifi", "No se ha podido encender", "== Fin del wifi"):
        assert expected in saved, f"falta «{expected}» en:\n{saved}"
    assert "can't execute" not in saved and "not found" not in saved, saved


def network():
    """Con una tarjeta de cable en lugar del chip: dirección, internet, hora, radio, y lo del usuario al cambiar de versión y de arranque."""
    settings = b'{"Volume":0.33,"Favorites":["LOS40"]}'
    # Aquí no hay altavoz: el sonido se da por puesto.
    silent = b"pcm.!default { type plug slave.pcm muda }\npcm.muda { type null }\n"
    # Con cable no hay red que elegir ni contraseña: lo demás del camino es el mismo.
    wired = b'ctrl_interface=/run/wpa_supplicant\nupdate_config=1\nnetwork={\nkey_mgmt=NONE\n}\n'
    bundle = io.BytesIO()
    with tarfile.open(fileobj=bundle, mode="w", format=tarfile.GNU_FORMAT) as tar:
        folder = tarfile.TarInfo("perihelio")
        folder.type, folder.mode = tarfile.DIRTYPE, 0o755
        tar.addfile(folder)
        for name, data in (("ajustes.json", settings), ("wifi.conf", wired), (".asoundrc", silent)):
            entry = tarfile.TarInfo(f"perihelio/{name}")
            entry.size = len(data)
            tar.addfile(entry, io.BytesIO(data))
    data = images()
    data["cache"] = ext4.replace_file(data["cache"], "guardado.tar", bundle.getvalue().ljust(sistema.KEPT_SIZE, b"\0"))
    clock = Emulated(sistema.OUTPUT / "pruebas" / "red", **data, network=True, options="perihelio.red=eth0")
    try:
        clock.start_up()
        for expected, seconds in (("Se conservan las alarmas y los ajustes", 90), ("Wifi: Connected", 120),
                                  ("Red: direcciones 1, servidores de nombres 1", 60), ("En hora por internet", 180)):
            assert clock.wait_for(expected, seconds), f"falta «{expected}» en:\n{clock.notes()}"
        wait_for_clock(clock, "0-hora.png", 120)
        time.sleep(3)
        # De la hora a la radio, y la primera favorita. Es la emisora de verdad: si no emite, esto falla.
        clock.touch(*((x, 250) for x in range(700, 250, -50)))
        time.sleep(4)
        clock.screenshot("1-radio.png")
        clock.touch((520, 135))
        for expected in ("Radio: Connecting", "Radio: Playing"):
            assert clock.wait_for(expected, 60), f"falta «{expected}» en:\n{clock.notes()}"
        clock.screenshot("2-suena.png")
        # Lo guarda cada minuto.
        time.sleep(65)
    finally:
        clock.stop()
    notes = clock.notes()
    assert "can't execute" not in notes and "not found" not in notes and "Se ha cerrado" not in notes, notes
    with tarfile.open(fileobj=io.BytesIO(ext4.read_file(clock.read("cache"), "guardado.tar"))) as tar:
        assert b"0.33" in tar.extractfile("perihelio/ajustes.json").read()
        assert b"key_mgmt=NONE" in tar.extractfile("perihelio/wifi.conf").read()


def too_hot():
    """Si se calienta demasiado se apaga solo. Aquí no hay termómetro y marca -1, así que se baja el límite."""
    clock = Emulated(sistema.OUTPUT / "pruebas" / "calor", **images(), options="perihelio.calor=-5")
    try:
        clock.start_up()
        clock.process.wait(150)
    finally:
        clock.stop()
    assert "Demasiado calor" in clock.notes() and "Power down" in clock.console(), clock.notes()


class SystemTests(unittest.TestCase):
    def test_everything(self):
        every = (normal_use, broken_system, no_wifi, network, too_hot)
        scenes = [scene for scene in every if not WANTED or scene.__name__ in WANTED]
        with ThreadPoolExecutor(len(scenes)) as pool:
            for scene, work in [(scene, pool.submit(scene)) for scene in scenes]:
                with self.subTest(scene.__name__):
                    work.result()
                    print(scene.__name__, "bien", flush=True)


if __name__ == "__main__":
    WANTED, sys.argv[1:] = sys.argv[1:], []
    sys.exit(unittest.main())
