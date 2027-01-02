"""Actualiza el sistema de verdad en un ARM imitado, desde un servidor de este PC:  python tests/sistema/prueba_actualizar.py

Compila dos versiones de Perihelio que solo se fían de una clave de usar y tirar. La primera se baja una que no funciona, que se
descarta, y después una buena, que se queda también al quitarle la corriente. Necesita lo mismo que prueba_arranque.py y la
biblioteca cryptography. Tarda unos siete minutos, o cinco si ya están compiladas. Las fotos quedan en copias/sistema/pruebas.
"""
import base64
import gzip
import hashlib
import http.server
import io
import json
import sys
import tarfile
import threading
import time
import zipfile
from concurrent.futures import ThreadPoolExecutor

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature
from prueba_arranque import IMAGES, ext4, wait_for_clock
from reloj_qemu import Emulated, sistema

FOLDER = sistema.OUTPUT / "pruebas" / "actualizar"
PORT = 18473  # Va dentro del programa: desde el reloj imitado, 10.0.2.2 es este PC.
FIRST, BAD, GOOD = "9.0.0", "9.0.1", "9.0.2"
WIRED = b"ctrl_interface=/run/wpa_supplicant\nupdate_config=1\nnetwork={\nkey_mgmt=NONE\n}\n"


def test_key():
    path = FOLDER / "clave.pem"
    if not path.exists():
        path.write_bytes(ec.generate_private_key(ec.SECP256R1()).private_bytes(
            serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8, serialization.NoEncryption()))
    key = serialization.load_pem_private_key(path.read_bytes(), None)
    public = key.public_key().public_bytes(serialization.Encoding.DER, serialization.PublicFormat.SubjectPublicKeyInfo)
    keys = FOLDER / "claves.txt"
    if not keys.exists():
        keys.write_bytes(base64.b64encode(public) + b"\n")
    return key, keys


def compile_version(version, keys):
    return sistema.pack_program(sistema.publish(
        FOLDER / version, "--artifacts-path", str(FOLDER / f"obra-{version}"), f"-p:Version={version}",
        f"-p:UpdateKeys={keys}", f"-p:UpdateRepository=http://10.0.2.2:{PORT}"))


def sign(version, package, key):
    """Lo mismo que hace tools/Perihelio.Publish."""
    text = json.dumps({"version": version, "platform": sistema.RUNTIME, "news": [f"Lo nuevo de la {version}"],
                       "size": len(package), "sha256": hashlib.sha256(package).hexdigest()}).encode()
    numbers = decode_dss_signature(key.sign(b"perihelio-actualizacion-v1\n" + text, ec.ECDSA(hashes.SHA256())))
    return base64.b64encode(b"".join(number.to_bytes(32, "big") for number in numbers)) + b"\n" + text


class Server(http.server.ThreadingHTTPServer):
    def __init__(self):
        self.files = {}
        super().__init__(("127.0.0.1", PORT), Answer)
        threading.Thread(target=self.serve_forever, daemon=True).start()

    def offer(self, version, package, key):
        self.files = {"/version.txt": sign(version, package, key), f"/perihelio-{version}-{sistema.RUNTIME}.zip": package}


class Answer(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        data = self.server.files.get(self.path)
        self.send_response(200 if data else 404)
        self.send_header("Content-Length", str(len(data or b"")))
        self.end_headers()
        self.wfile.write(data or b"")

    def log_message(self, *_):
        pass


def first_boot(program):
    """Las imágenes de siempre con esa versión dentro, y con una red que no pide contraseña."""
    bundle = io.BytesIO()
    with tarfile.open(fileobj=bundle, mode="w", format=tarfile.GNU_FORMAT) as tar:
        folder = tarfile.TarInfo("perihelio")
        folder.type, folder.mode = tarfile.DIRTYPE, 0o755
        tar.addfile(folder)
        entry = tarfile.TarInfo("perihelio/wifi.conf")
        entry.size = len(WIRED)
        tar.addfile(entry, io.BytesIO(WIRED))
    system = gzip.compress(sistema.build_system(), 1, mtime=0)
    files = {**sistema.cache_files(system, FIRST, program), "guardado.tar": bundle.getvalue().ljust(sistema.KEPT_SIZE, b"\0")}
    cache = sistema.build_cache(files, program, FOLDER / "cache.bin").read_bytes()
    return cache.ljust(sistema.CACHE_MB * 2**20, b"\xa5")


def open_updates(clock, name):
    """De la hora a Ajustes y de ahí a Actualizaciones."""
    clock.touch(*((400, y) for y in range(8, 400, 28)))
    time.sleep(4)
    clock.touch((680, 340))
    time.sleep(4)
    for _ in range(3):
        clock.touch(*((400, y) for y in range(440, 120, -40)))
        time.sleep(3)
    clock.screenshot(f"{name}-ajustes.png")
    clock.touch((300, ROW))
    time.sleep(4)
    clock.screenshot(f"{name}-pagina.png")


ROW = 300  # Dónde queda «Actualizaciones» con Ajustes bajado del todo.
BUTTON = (695, 52)


def expect(clock, text, seconds, times=1):
    until = time.time() + seconds
    while clock.notes().count(text) < times:
        assert time.time() < until, f"falta «{text}» en:\n{clock.notes()}"
        time.sleep(1)


def main():
    FOLDER.mkdir(parents=True, exist_ok=True)
    key, keys = test_key()
    with ThreadPoolExecutor(2) as pool:
        first, good = pool.map(lambda version: compile_version(version, keys), (FIRST, GOOD))
    broken = io.BytesIO()
    with zipfile.ZipFile(broken, "w") as archive:
        archive.writestr("Perihelio", "#!/bin/sh\necho No funciono\nexit 1\n")

    server = Server()
    clock = Emulated(FOLDER, IMAGES["recovery"].read_bytes(), first_boot(first), network=True, options="perihelio.red=eth0")
    try:
        clock.start_up()
        expect(clock, f"Arranca la {FIRST}.", 120)
        expect(clock, "Red: direcciones 1", 200)
        for number, (version, package) in enumerate(((BAD, broken.getvalue()), (GOOD, good)), start=1):
            server.offer(version, package, key)
            wait_for_clock(clock, f"{number}-hora.png", 170)
            time.sleep(3)
            open_updates(clock, number)
            clock.touch(BUTTON)
            expect(clock, f"Actualización: Available {version}", 40)
            time.sleep(2)
            clock.screenshot(f"{number}-novedades.png")
            clock.touch(BUTTON)
            expect(clock, f"Actualización: Installed {version}", 120)
            expect(clock, f"Arranca la {version}.", 60)
            if version == BAD:
                expect(clock, f"La {BAD} no funciona: sigue la {FIRST}.", 150)
                print("la que no funciona se descarta", flush=True)
        # Un minuto en marcha y se queda.
        wait_for_clock(clock, "3-nueva.png", 170)
        time.sleep(75)
    finally:
        clock.stop()
    print("la buena se instala", flush=True)
    before = clock.notes().count(f"Arranca la {GOOD}.")
    clock.start_up()
    try:
        expect(clock, f"Arranca la {GOOD}.", 150, before + 1)
        wait_for_clock(clock, "4-otra-vez.png", 170)
    finally:
        clock.stop()
        server.shutdown()
    assert "REVISION DE CACHE: 0" in clock.console() or "REVISION DE CACHE: 4" in clock.console(), clock.console()[-2000:]
    assert clock.notes().count(f"Arranca la {FIRST}.") == 2, clock.notes()
    print("sigue puesta sin corriente\nbien")


if __name__ == "__main__":
    sys.exit(main())
