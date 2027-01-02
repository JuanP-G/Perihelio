"""Graba la prueba o el sistema en el reloj y lo devuelve a como estaba. ESTE SÍ ESCRIBE en el reloj.

    python grabar.py estado        mira cómo está, sin cambiar nada
    python grabar.py ensayo        1. escribe una marca junto a la recuperación original y la quita
    python grabar.py desbloquear   2. deja que arranque sistemas que no son de Xiaomi
    python grabar.py prueba        3. pone la prueba en la recuperación
    python grabar.py sistema       4. pone Perihelio para siempre: en el arranque, en la recuperación y en cache
    python grabar.py registro      saca lo que apuntaron la prueba o Perihelio
    python grabar.py reponer       pone el arranque y la recuperación originales, y lo que había en cache
    python grabar.py deshacer      lo mismo, y también el bloqueo original

Solo escribe en cuatro zonas, boot, recovery, cache y seccfg, y nunca sin mirar antes cómo están ni sin volver a leerlas después.
Las guías están en docs/prueba.md y docs/sistema.md.
"""
import hashlib
import struct
import sys
import time
from pathlib import Path

sys.path[:0] = [str(Path(__file__).resolve().parents[1] / name) for name in ("copia", "sistema")]
import ext4
import montar
from copia import Backup, Problem, clock_is_connected, keep_awake, require_driver, tool_python, TOOL

ORIGINALS = montar.PROJECT / "copias" / "original"
WORK = montar.PROJECT / "copias" / "prueba" / "reloj"
SYSTEM = montar.PROJECT / "copias" / "sistema"
SIZES = {"boot": 0x1000000, "recovery": 0x1000000, "seccfg": 0x40000, "para": 0x80000, "cache": 0x8000000}
WRITABLE = ("boot", "recovery", "cache", "seccfg")
# cache es mucho más grande que las demás: solo se lee cuando hace falta.
QUICK = ("boot", "recovery", "seccfg", "para")
CACHE_LABEL = "perihelio"
# Donde el reloj deja las alarmas, los ajustes y el wifi.
KEPT = "guardado.tar"
# En el ensayo ocupa el sitio de la marca de la prueba, en un hueco que no forma parte de lo que firma Xiaomi.
REHEARSAL_MARK = b"PERIHELIO-ENSAYO"
# Lo que Android le deja apuntado a la recuperación ocupa el principio de para.
ORDER_SIZE = 2048
BLOCK = 4096


# Lo dice mtkclient cuando ya ha conectado, justo antes de leer o escribir.
READY = "Handling da commands"
# Y esto cuando ha terminado de escribir.
WRITTEN = "Wrote "
ATTEMPTS = 5


class NotConnected(Problem):
    """La conexión se ha cortado sin haber escrito nada."""


class Unsure(Problem):
    """Se ha escrito, o puede que sí, y no se ha comprobado."""


def lock_state(seccfg):
    """1 es el de fábrica y 3 es desbloqueado. Falla si no es como el de este reloj."""
    magic, version, size, state, _, _, end = struct.unpack_from("<7I", seccfg)
    if (magic, version, size, end) != (0x4D4D4D4D, 4, 0x3C, 0x45454545) or state not in (1, 3):
        raise Problem("el bloqueo del reloj no es como se esperaba")
    return state


class Flasher:
    def __init__(self, originals, test_image, work, command, is_connected=clock_is_connected, rest=5, ask=input, system=SYSTEM):
        self.test_image, self.ask = Path(test_image), ask
        self.system_images = {name: Path(system) / f"{name}-perihelio.bin" for name in ("cache", "recovery", "boot")}
        self.work = Path(work)
        self.cable = Backup(self.work, command, is_connected, rest)
        self.originals = Path(originals)
        self.original = {name: self.read_original(self.originals, name) for name in ("boot", "recovery", "seccfg")}
        self.cache_before = self.work / "cache-antes.bin"
        # Está mientras se repone: si se corta, cache ya no parece nuestra, pero sigue a medias.
        self.cache_unfinished = self.work / "cache-a-medias"
        if lock_state(self.original["seccfg"]) != 1:
            raise Problem("la copia no es la de un reloj bloqueado de fábrica")
        rehearsal = bytearray(self.original["recovery"])
        rehearsal[montar.MARK_START:montar.MARK_START + len(REHEARSAL_MARK)] = REHEARSAL_MARK
        self.rehearsal = bytes(rehearsal)
        self.cable.logs.mkdir(parents=True, exist_ok=True)

    @staticmethod
    def read_original(folder, name):
        """De la copia solo vale lo que sigue teniendo la huella que se apuntó al hacerla."""
        path, sums = folder / "particiones" / f"{name}.bin", folder / "SHA256SUMS.txt"
        if not path.exists() or not sums.exists():
            raise Problem("falta la copia del reloj. Se hace con tools/copia/copia.py")
        data = path.read_bytes()
        if f"{hashlib.sha256(data).hexdigest()}  particiones/{name}.bin" not in sums.read_text(encoding="utf-8").splitlines():
            raise Problem(f"{name}.bin ha cambiado desde que se hizo la copia")
        if len(data) != SIZES[name]:
            raise Problem(f"{name}.bin no tiene el tamaño que debería")
        return data

    # --- El cable -----------------------------------------------------------------------------------------------------

    def connect(self, title, arguments, check=lambda _: None):
        """A veces el USB se corta. Si no ha llegado a empezar, o si solo estaba leyendo, se puede repetir sin miedo.

        Devuelve lo que ha dicho mtkclient.
        """
        said = []

        def check_it_started(output):
            if READY not in output:
                raise NotConnected("la conexión se ha cortado antes de empezar")
            said.append(output)
            check(output)
        for left in reversed(range(ATTEMPTS)):
            try:
                self.cable.step(title, arguments, check_it_started)
                return said[-1]
            except NotConnected:
                if not left:
                    raise
                print("\n--- Se ha cortado. En este paso no se ha escrito nada: se repite.", flush=True)

    def read(self, title, names=QUICK):
        folder = self.cable.logs
        for name in names:
            (folder / f"{name}.bin").unlink(missing_ok=True)

        def check(_):
            for name in names:
                path = folder / f"{name}.bin"
                if not path.exists() or path.stat().st_size != SIZES[name]:
                    raise NotConnected(f"no se ha leído {name}: la conexión se corta siempre")
        self.connect(f"{title} ({'unos cuatro minutos' if 'cache' in names else 'menos de un minuto'})",
                     ["r", ",".join(names), ",".join(str(folder / f"{name}.bin") for name in names)], check)
        return {name: (folder / f"{name}.bin").read_bytes() for name in names}

    def write(self, title, name, data):
        self.write_all(title, {name: data})

    def write_all(self, title, zones):
        """Escribe esas zonas en orden y vuelve a leerlas en otra conexión: mtkclient termina sin error aunque falle."""
        for name, data in zones.items():
            # A cache le puede sobrar sitio detrás; las demás se escriben enteras.
            if name not in WRITABLE or (len(data) > SIZES[name] or not data if name == "cache" else len(data) != SIZES[name]):
                raise Problem(f"en {name} no se escribe")
        paths = []
        for name, data in zones.items():
            paths.append(self.cable.logs / f"escribir-{name}.bin")
            paths[-1].write_bytes(data)
        for _ in range(ATTEMPTS):
            if self.change(title, ["w", ",".join(zones), ",".join(map(str, paths))]).count(WRITTEN) == len(zones):
                break
            print("\n--- Se ha cortado mientras escribía. No pasa nada: se vuelve a escribir todo.", flush=True)
        else:
            raise Unsure(f"no se consigue escribir {' y '.join(zones)}: se corta siempre")
        now = self.read_back("Comprobar lo escrito", tuple(zones))
        for name, data in zones.items():
            if now[name][:len(data)] != data:
                raise Unsure(f"lo que hay ahora en {name} no es lo que se ha escrito")

    def read_back(self, title, names=QUICK):
        """Después de escribir, no poder leer también es no saber cómo ha quedado."""
        try:
            return self.read(title, names)
        except (Problem, KeyboardInterrupt) as error:
            raise Unsure(f"se ha escrito, pero no se ha podido comprobar ({str(error) or 'lo has parado'})") from None

    def change(self, title, arguments):
        try:
            return self.connect(title, arguments)
        except KeyboardInterrupt:
            raise Unsure("lo has parado mientras se podía estar escribiendo") from None

    # --- Lo que se puede hacer ----------------------------------------------------------------------------------------

    def describe(self, now):
        """Qué recuperación hay (original, ensayo, prueba, a medias u otra), si está desbloqueado (None si no se entiende) y si hay orden pendiente."""
        recovery, boot = self.kind("recovery", now["recovery"]), self.kind("boot", now["boot"])
        try:
            unlocked = lock_state(now["seccfg"]) == 3
        except Problem:
            unlocked = None
        pending = any(now["para"][:ORDER_SIZE])
        shown = "nuestra (la prueba o Perihelio)" if recovery == "prueba" else recovery
        print(f"\nArranque: {'Perihelio' if boot == 'prueba' else boot}\nRecuperación: {shown}\nBloqueo: { {True: 'desbloqueado', False: 'bloqueado', None: 'NO SE ENTIENDE'}[unlocked] }\n"
              f"Orden pendiente de Android: {'sí' if pending else 'no'}", flush=True)
        return recovery, unlocked, pending

    def kind(self, name, data):
        """Qué hay en el arranque o en la recuperación."""
        if data == self.original[name]:
            return "original"
        if name == "recovery" and data == self.rehearsal:
            return "ensayo"
        if data[montar.MARK_START:].startswith(montar.MARK):
            return "prueba"
        return "a medias" if self.is_half_written(name, data) else "otra"

    def is_half_written(self, name, data):
        """Si se cortó al poner o quitar algo nuestro: cada bloque es de la original o de una de nuestras imágenes."""
        known = [self.original[name]]
        known += [path.read_bytes() for path in (self.test_image, self.system_images[name]) if path.exists()]
        return len(known) > 1 and all(data[at:at + BLOCK] in {image[at:at + BLOCK] for image in known}
                                      for at in range(0, len(data), BLOCK))

    def status(self):
        return self.describe(self.read("Mirar cómo está"))

    def rehearse(self):
        recovery, _, _ = self.status()
        if recovery not in ("original", "ensayo"):
            raise Problem("la recuperación del reloj no es la original, y el ensayo no debe cambiar nada")
        self.confirm("Se va a escribir una marca en un hueco vacío de la recuperación, y después a quitarla. El reloj queda igual.")
        # Sin la marca no se distinguiría una escritura buena de una que no ha hecho nada.
        if recovery == "original":
            self.write("Escribir la marca", "recovery", self.rehearsal)
        self.write("Quitar la marca", "recovery", self.original["recovery"])
        print("\nENSAYO COMPROBADO: se puede escribir en el reloj y queda igual que estaba.")

    def unlock(self):
        before = self.read("Mirar cómo está")
        recovery, unlocked, pending = self.describe(before)
        if unlocked:
            raise Problem("ya está desbloqueado")
        if recovery != "original" or pending:
            raise Problem("antes de desbloquear, la recuperación tiene que ser la original y no puede haber órdenes pendientes")
        if before["seccfg"] != self.original["seccfg"]:
            raise Problem("el bloqueo del reloj no es el de la copia, y no se podría volver atrás")
        self.confirm("Se va a desbloquear el arranque. Puede que Android pida borrar sus datos.")
        self.change("Desbloquear", ["da", "seccfg", "unlock"])
        after = self.read_back("Comprobar el desbloqueo")
        if after["seccfg"] == before["seccfg"]:
            raise Problem("sigue bloqueado: no se ha escrito nada")
        try:
            unlocked = lock_state(after["seccfg"]) == 3
        except Problem:
            unlocked = False
        # Solo pueden cambiar el estado, que va del byte 12 al 16, y la huella que lleva detrás, del 28 al 60.
        kept = (slice(0, 12), slice(16, 28), slice(60, None))
        if not unlocked or any(after["seccfg"][part] != before["seccfg"][part] for part in kept) or after["recovery"] != before["recovery"]:
            raise Unsure("el bloqueo no ha quedado como debía")
        print("\nDESBLOQUEADO. Ahora enchufa el reloj a su cargador, sin tocar botones, y espera a que salga la hora.\n"
              "Si sale «Can't load Android system», esta vez SÍ hay que borrar: elige «Factory data reset» y confírmalo.\n"
              "No lo desenchufes mientras: puede tardar más de cinco minutos. Los detalles están en docs/prueba.md.")

    def install(self):
        if not self.test_image.exists():
            raise Problem("falta la imagen. Se hace con tools/prueba/montar.py")
        image = self.test_image.read_bytes()
        self.require_test_image(image)
        recovery, unlocked, pending = self.status()
        if not unlocked:
            raise Problem("el reloj está bloqueado y no arrancaría la prueba")
        if pending:
            raise Problem("Android tiene una orden pendiente. Enchufa el reloj a su cargador y espera a que salga la hora")
        if recovery not in ("original", "prueba", "a medias"):
            raise Problem("en la recuperación hay algo que no es ni la original ni la prueba. Lanza antes: grabar.py reponer")
        if recovery == "prueba":
            print("Ya hay una prueba. Si no has sacado su registro, se perderá.")
        self.confirm("Se va a poner la prueba en la zona de recuperación. El sistema de Xiaomi no se toca.")
        self.write("Escribir la prueba", "recovery", image)
        print("\nPRUEBA GRABADA. Desenchufa el reloj del PC, mantén pulsados volumen + y volumen − y enchúfalo a su cargador.\n"
              "Si sale la hora, Android habrá puesto otra vez su recuperación, y hay que repetir este paso.")

    def install_system(self):
        for path in self.system_images.values():
            if not path.exists():
                raise Problem("falta el sistema. Se hace con tools/sistema/sistema.py")
        images = {name: path.read_bytes() for name, path in self.system_images.items()}
        self.require_test_image(images["recovery"])
        self.require_boot_image(images["boot"])
        if ext4.label(images["cache"]) != CACHE_LABEL or len(images["cache"]) > SIZES["cache"]:
            raise Problem("la imagen de cache no es la del sistema")
        before = self.read("Mirar cómo está", tuple(SIZES))
        recovery, unlocked, pending = self.describe(before)
        if not unlocked:
            raise Problem("el reloj está bloqueado y no arrancaría Perihelio")
        if pending:
            raise Problem("Android tiene una orden pendiente. Enchufa el reloj a su cargador y espera a que salga la hora")
        if recovery not in ("original", "prueba", "a medias"):
            raise Problem("en la recuperación hay algo que no es ni la original ni nuestro. Lanza antes: grabar.py reponer")
        if self.kind("boot", before["boot"]) not in ("original", "prueba", "a medias"):
            raise Problem("el arranque del reloj no es ni el de la copia ni el nuestro, y no se podría volver atrás")
        if ext4.label(before["cache"]) == CACHE_LABEL:
            kept = ext4.read_file(before["cache"], KEPT)
            if kept and any(kept) and len(kept) == len(ext4.read_file(images["cache"], KEPT)):
                images["cache"] = ext4.replace_file(images["cache"], KEPT, kept)
                print("Ya está puesto. Se conservan las alarmas, los ajustes y el wifi; el registro que no hayas sacado se pierde.")
            else:
                print("Ya está puesto. Las alarmas y los ajustes que tenga se perderán, y también su registro si no lo has sacado.")
        elif not self.cache_unfinished.exists():
            # Es de Android y cambia solo, así que no vale la de la copia: se guarda la de ahora.
            self.cache_before.write_bytes(before["cache"])
        self.confirm("Se va a poner Perihelio en el arranque, en la recuperación y en cache. Desde ahora el reloj arranca siempre Perihelio,\n"
                     "también después de un corte de luz. El sistema de Xiaomi se queda guardado, y se vuelve a él con: grabar.py reponer")
        # Sin corriente el reloj pierde la hora, y sin wifi no la puede preguntar: se le deja la de ahora.
        images["cache"] = ext4.replace_file(images["cache"], "hora", b"%d\n" % time.time())
        # El arranque, lo último: si se corta antes, el reloj sigue arrancando lo de antes.
        self.write_all("Escribir Perihelio (unos dos minutos)", images)
        print("\nPERIHELIO GRABADO. Desenchufa el reloj del PC y enchúfalo a su cargador SIN PULSAR NADA.\n"
              "Desde ahora arranca siempre Perihelio. Si no saliera, prueba con volumen + y volumen − pulsados al enchufarlo.")

    def cache_to_restore(self, now):
        """Lo que hay que escribir para que cache quede como antes, o nada si ya no es nuestra."""
        if ext4.label(now) != CACHE_LABEL and not self.cache_unfinished.exists():
            return {}
        before = self.cache_before.read_bytes() if self.cache_before.exists() else b""
        if len(before) != SIZES["cache"] or ext4.label(before) == CACHE_LABEL:
            before = self.read_original(self.originals, "cache")
        # Entera: detrás de nuestra imagen, el reloj deja las versiones que se baja.
        return {"cache": before}

    def write_back(self, zones):
        self.cache_unfinished.touch()
        self.write_all("Escribir lo que había", zones)
        self.cache_unfinished.unlink()

    def require_test_image(self, image):
        """Que la imagen sea la original salvo en el programa: el núcleo y las firmas tienen que seguir siendo los de este reloj."""
        original = self.original["recovery"]
        start, size = montar.BootImage(original).parts["ramdisk"]
        mark_end = montar.MARK_START + len(montar.MARK)
        pieces = ((0, 576), (596, start), (start + size, montar.MARK_START), (mark_end, len(original)))
        if len(image) != len(original) or image[montar.MARK_START:mark_end] != montar.MARK \
                or any(image[first:last] != original[first:last] for first, last in pieces):
            raise Problem("la imagen de la prueba no está hecha con la recuperación de este reloj")
        montar.BootImage(image)

    def require_boot_image(self, image):
        """Que sea el arranque original con otra memoria: rehecha desde la copia de este reloj tiene que salir idéntica."""
        if montar.build_boot(self.original["boot"], montar.BootImage(image).part("ramdisk")) != image:
            raise Problem("la imagen del arranque no está hecha con el de este reloj")

    def collect(self):
        """Las dos zonas en la misma conexión, para no tener que volver a enchufar el reloj."""
        zones = self.read("Sacar el registro", ("recovery", "cache"))
        # Cómo fue el wifi. Android no lo borra al arrancar, al contrario que lo de la recuperación.
        wifi = ext4.read_file(zones["cache"], "wifi.txt") if ext4.label(zones["cache"]) == CACHE_LABEL else None
        if wifi is not None:
            self.save("wifi", wifi)
        data = zones["recovery"]
        if not data[montar.MARK_START:].startswith(montar.MARK):
            if wifi is None:
                raise Problem("en el reloj ya no queda nada nuestro")
            print("\nREGISTRO SACADO. Lo de la recuperación lo ha borrado Xiaomi al arrancar, y es normal.")
            return
        for name, start, size in (("programa", montar.NOTES_START, montar.NOTES_SIZE),
                                  ("nucleo", montar.KERNEL_START, montar.KERNEL_SIZE),
                                  ("fallo-anterior", montar.CRASH_START, montar.CRASH_SIZE)):
            self.save(name, data[start:start + size])
        if not (self.work / "programa.txt").stat().st_size:
            print("El programa no llegó a apuntar nada.")
        print("\nREGISTRO SACADO.")

    def save(self, name, data):
        path = self.work / f"{name}.txt"
        path.write_bytes(data.rstrip(b"\0"))
        print(f"  {path.stat().st_size:>8} bytes  {path}")

    def restore(self):
        before = self.read("Mirar cómo está", tuple(SIZES))
        zones = self.zones_to_restore(before)
        if not zones:
            print("\nYa es la original: no hay nada que reponer.")
            return
        self.confirm(f"Se va a dejar como antes: {' y '.join(zones)}. El bloqueo se queda como está.")
        self.write_back(zones)
        print("\nREPUESTA: el arranque y la recuperación son los originales.")

    def zones_to_restore(self, now):
        """El arranque, lo primero: con él ya arranca Xiaomi, aunque se corte después."""
        self.describe(now)
        return {**{name: self.original[name] for name in ("boot", "recovery") if now[name] != self.original[name]},
                **self.cache_to_restore(now["cache"])}

    def undo(self):
        before = self.read("Mirar cómo está", tuple(SIZES))
        zones = self.zones_to_restore(before)
        if not zones and before["seccfg"] == self.original["seccfg"]:
            print("\nYa está como de fábrica: no hay nada que deshacer.")
            return
        self.confirm("Se van a poner el arranque, la recuperación y el bloqueo originales. Si Android se borró al desbloquear, puede pedirlo otra vez.")
        # El bloqueo, lo último: bloqueado y con la prueba puesta, la recuperación no arrancaría.
        if zones:
            self.write_back(zones)
        if before["seccfg"] != self.original["seccfg"]:
            self.write("Escribir el bloqueo original", "seccfg", self.original["seccfg"])
        print("\nDESHECHO: el arranque, la recuperación y el bloqueo son los originales.")

    def confirm(self, what):
        if self.ask(f"\n{what}\nEscribe SI para seguir: ").strip().upper() not in ("SI", "SÍ"):
            raise Problem("no has dicho que sí, así que no se ha escrito nada")


ACTIONS = {"estado": Flasher.status, "ensayo": Flasher.rehearse, "desbloquear": Flasher.unlock, "prueba": Flasher.install,
           "sistema": Flasher.install_system, "registro": Flasher.collect, "reponer": Flasher.restore, "deshacer": Flasher.undo}


def main(arguments):
    if len(arguments) != 1 or arguments[0] not in ACTIONS:
        print(__doc__)
        return
    if not tool_python().exists():
        raise Problem("primero hay que lanzar: tools/copia/copia.py preparar")
    require_driver()
    keep_awake()
    flasher = Flasher(ORIGINALS, montar.OUTPUT / "recovery-prueba.bin", WORK, [str(tool_python()), str(TOOL / "mtk.py")])
    ACTIONS[arguments[0]](flasher)


if __name__ == "__main__":
    try:
        main(sys.argv[1:])
    except Unsure as problem:
        sys.exit(f"\nATENCIÓN: {problem}.\nNo lo enchufes a su cargador todavía. Lanza esto para ver cómo ha quedado: grabar.py estado\n"
                 "Para arreglarlo: grabar.py reponer (lo original) o grabar.py deshacer (también el bloqueo)")
    except (Problem, montar.Problem) as problem:
        sys.exit(f"\nPARADO: {problem}.")
    except KeyboardInterrupt:
        sys.exit("\nLo has parado tú. No se estaba escribiendo nada.")
