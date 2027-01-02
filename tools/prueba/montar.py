"""Monta la imagen de la prueba: la recuperación original del reloj con dispositivo/prueba.c en lugar de Android.

    python montar.py

Necesita la copia del reloj, el NDK de Android (ANDROID_NDK_HOME o el del SDK), Pillow y haber compilado antes la
interfaz, porque usa su misma letra. No toca el reloj. La guía está en docs/prueba.md.
"""
import gzip
import hashlib
import io
import os
import struct
import subprocess
import sys
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[2]
SOURCE = PROJECT / "dispositivo" / "prueba.c"
ORIGINAL = PROJECT / "copias" / "original" / "particiones" / "recovery.bin"
OUTPUT = PROJECT / "copias" / "prueba"
VERSION = "2"

# El hueco que deja la recuperación original entre su firma y el final. Ahí apunta el programa lo que ve.
MARK_START = 0xD23000
MARK = b"PERIHELIO-REGISTRO-1"
NOTES_START = MARK_START + 0x1000
NOTES_SIZE = 0x100000
KERNEL_START = NOTES_START + NOTES_SIZE
KERNEL_SIZE = 0x100000
CRASH_START = KERNEL_START + KERNEL_SIZE
CRASH_SIZE = 0x80000
LOG_END = CRASH_START + CRASH_SIZE
FOOTER = 64
SIGNATURE_ALIGNMENT = 4096

LETTERS = "".join(map(chr, range(32, 127))) + "áéíóúüñÁÉÍÓÚÜÑ¡¿°·×−"


class Problem(Exception):
    """Algo que hay que contarle a quien monta la prueba."""


class BootImage:
    """Una imagen de arranque de Android, versión 2, con sus piezas en su sitio."""

    def __init__(self, data):
        if data[:8] != b"ANDROID!" or struct.unpack_from("<I", data, 40)[0] != 2:
            raise Problem("la recuperación no es una imagen de arranque de Android de la versión 2")
        self.data = bytearray(data)
        self.page = struct.unpack_from("<I", data, 36)[0]
        sizes = {name: struct.unpack_from("<I", data, at)[0] for name, at in
                 (("kernel", 8), ("ramdisk", 16), ("second", 24), ("dtbo", 1632), ("dtb", 1648))}
        self.parts, start = {}, self.page
        for name, size in sizes.items():
            self.parts[name] = (start, size)
            start += -(-size // self.page) * self.page
        self.end = start
        if self.id() != self.data[576:596]:
            raise Problem("la recuperación original no coincide con su propia huella")

    def part(self, name):
        start, size = self.parts[name]
        return bytes(self.data[start:start + size])

    def id(self):
        total = hashlib.sha1()
        for name, (_, size) in self.parts.items():
            total.update(self.part(name) + struct.pack("<I", size))
        return total.digest()

    def replace_ramdisk(self, ramdisk):
        """Se rellena con ceros hasta ocupar lo mismo: así no se mueve nada, ni siquiera la firma original."""
        start, size = self.parts["ramdisk"]
        if len(ramdisk) > size:
            raise Problem(f"el programa no cabe: ocupa {len(ramdisk)} bytes y hay sitio para {size}")
        self.data[start:start + size] = ramdisk.ljust(size, b"\0")
        self.data[576:596] = self.id()


def build_boot(original, ramdisk):
    """El arranque de siempre con esa memoria. No cabe en el hueco de la suya, así que lo que va detrás se corre y se apunta dónde queda."""
    image = BootImage(original)
    if image.parts["second"][1] or image.parts["dtbo"][1]:
        raise Problem("el arranque original no es como se esperaba")
    footer = len(original) - FOOTER
    magic, major, minor, size, signature, signature_size = struct.unpack_from(">4sIIQQQ", original, footer)
    if magic != b"AVBf" or any(original[signature + signature_size:footer]):
        raise Problem("el final del arranque original no es como se esperaba")
    header = bytearray(original[:image.page])
    struct.pack_into("<I", header, 16, len(ramdisk))
    body = b"".join(part + bytes(-len(part) % image.page) for part in (image.part("kernel"), ramdisk, image.part("dtb")))
    data = header + body
    new_size = len(data)
    data += bytes(-len(data) % SIGNATURE_ALIGNMENT)
    new_signature = len(data)
    data += original[signature:signature + signature_size]
    if len(data) > MARK_START:
        raise Problem("el programa no cabe en el arranque")
    data = data.ljust(len(original), b"\0")
    data[MARK_START:MARK_START + len(MARK)] = MARK
    data[footer:] = original[footer:]
    struct.pack_into(">QQQ", data, footer + 12, new_size, new_signature, signature_size)
    total = hashlib.sha1()
    for name in image.parts:
        part = ramdisk if name == "ramdisk" else image.part(name)
        total.update(part + struct.pack("<I", len(part)))
    data[576:596] = total.digest()
    BootImage(data)
    return bytes(data)


def make_ramdisk(program, others={}):
    """Lo que hay en la memoria al arrancar: el programa, los dos archivos de /dev que el núcleo espera y otros programas."""
    archive = io.BytesIO()

    def add(number, name, mode, data=b"", device=(0, 0)):
        fields = (number, mode, 0, 0, 1, 0, len(data), 0, 0, *device, len(name) + 1, 0)
        archive.write(b"070701" + b"".join(b"%08X" % field for field in fields) + name.encode() + b"\0")
        archive.write(bytes(-archive.tell() % 4) + data)
        archive.write(bytes(-archive.tell() % 4))

    for number, folder in enumerate(("dev", "proc", "sys"), start=1):
        add(number, folder, 0o040755)
    add(4, "dev/console", 0o020600, device=(5, 1))
    add(5, "dev/null", 0o020666, device=(1, 3))
    add(6, "init", 0o100755, program)
    for number, (name, data) in enumerate(others.items(), start=7):
        add(number, name, 0o100755, data)
    add(0, "TRAILER!!!", 0)
    return gzip.compress(archive.getvalue(), 9, mtime=0)


def build_image(original, program, others={}):
    image = BootImage(original)
    signature_end = struct.unpack_from(">Q", image.data, len(image.data) - FOOTER + 20)[0] \
        + struct.unpack_from(">Q", image.data, len(image.data) - FOOTER + 28)[0]
    if image.data[-FOOTER:-FOOTER + 4] != b"AVBf" or signature_end > MARK_START or LOG_END > len(image.data) - FOOTER:
        raise Problem("el hueco para el registro no está donde se esperaba")
    if any(image.data[signature_end:-FOOTER]):
        raise Problem("el hueco para el registro no está vacío")
    image.replace_ramdisk(make_ramdisk(program, others))
    image.data[MARK_START:MARK_START + len(MARK)] = MARK
    return bytes(image.data)


def interface_font():
    """La Inter que trae Avalonia, sacada de su biblioteca."""
    libraries = sorted((Path.home() / ".nuget" / "packages" / "avalonia.fonts.inter").glob("*/lib/*/Avalonia.Fonts.Inter.dll"))
    if not libraries:
        raise Problem("falta la letra. Lanza antes: dotnet build")
    data, at = libraries[-1].read_bytes(), -1
    fonts = {}
    while (at := data.find(b"\0\1\0\0\0", at + 1)) >= 0:
        count = struct.unpack_from(">H", data, at + 4)[0]
        tables = [struct.unpack_from(">4sIII", data, at + 12 + 16 * i) for i in range(count)] \
            if count < 40 and at + 12 + 16 * count <= len(data) else []
        if b"glyf" in (table[0] for table in tables):
            font = data[at:at + max(start + length for _, _, start, length in tables)]
            from PIL import ImageFont
            fonts[ImageFont.truetype(io.BytesIO(font), 10).getname()[1]] = font
    for style in ("Medium", "Regular", "SemiBold"):
        if style in fonts:
            return fonts[style]
    raise Problem("no se encuentra la Inter dentro de " + str(libraries[-1]))


def write_font(path):
    from PIL import ImageFont
    source, text = interface_font(), ["// Lo hace tools/prueba/montar.py a partir de la letra Inter.",
                                      "struct Letter { unsigned code; int start, left, top, width, height, advance; };",
                                      "struct Font { int count; const struct Letter *letters; const unsigned char *pixels; };"]
    for name, size in (("Small", 20), ("Large", 34)):
        font, letters, pixels = ImageFont.truetype(io.BytesIO(source), size), [], bytearray()
        for letter in LETTERS:
            left, top, right, bottom = font.getbbox(letter, anchor="ls")
            mask, _ = font.getmask2(letter, anchor="ls")
            width, height = mask.size
            letters.append(f"{{{ord(letter)},{len(pixels)},{left},{top},{width},{height},{round(font.getlength(letter))}}}")
            pixels += bytes(mask)
        text += [f"static const struct Letter letters{name}[] = {{{','.join(letters)}}};",
                 f"static const unsigned char pixels{name}[] = {{{','.join(map(str, pixels))}}};",
                 f"static const struct Font font{name} = {{ {len(letters)}, letters{name}, pixels{name} }};"]
    path.write_text("\n".join(text) + "\n", encoding="utf-8")


def find_compiler(architecture):
    sdk = Path(os.environ.get("ANDROID_HOME") or Path.home() / "dev" / "android-sdk")
    places = [Path(os.environ["ANDROID_NDK_HOME"])] if "ANDROID_NDK_HOME" in os.environ else sorted((sdk / "ndk").glob("*"))
    for place in reversed(places):
        for compiler in (place / "toolchains" / "llvm" / "prebuilt").glob("*/bin/clang*"):
            if compiler.name in ("clang", "clang.exe"):
                return [str(compiler), f"--target={architecture}"]
    raise Problem("falta el NDK de Android")


def compile_program(folder, architecture="armv7a-linux-androideabi21", source=SOURCE, version=VERSION, shared=()):
    folder.mkdir(parents=True, exist_ok=True)
    write_font(folder / "letters.h")
    values = {"MARK_START": MARK_START, "NOTES_START": NOTES_START, "NOTES_SIZE": NOTES_SIZE, "KERNEL_START": KERNEL_START,
              "KERNEL_SIZE": KERNEL_SIZE, "CRASH_START": CRASH_START, "CRASH_SIZE": CRASH_SIZE}
    (folder / "layout.h").write_text("// Lo hace tools/prueba/montar.py.\n" + "".join(
        f"#define {name} {value}\n" for name, value in values.items()) +
        f'#define NOTES_MARK "{MARK.decode()}"\n#define TEST_VERSION "{version}"\n', encoding="utf-8")
    program = folder / "init"
    subprocess.run([*find_compiler(architecture), "-std=gnu11", "-D_GNU_SOURCE", "-D_FILE_OFFSET_BITS=64", "-O2", "-Wall", "-Wextra", "-Werror",
                    "-Wno-format-truncation", *(["-shared", "-fPIC", *shared] if shared else ["-static"]), "-s", f"-I{folder}", str(source), "-o", str(program)], check=True)
    return program.read_bytes()


def main():
    if not ORIGINAL.exists():
        raise Problem("falta la copia del reloj. Se hace con tools/copia/copia.py")
    program = compile_program(OUTPUT / "obra")
    image = build_image(ORIGINAL.read_bytes(), program)
    target = OUTPUT / "recovery-prueba.bin"
    target.write_bytes(image)
    print(f"Programa: {len(program) // 1024} KB\nImagen lista: {target}\nHuella: {hashlib.sha256(image).hexdigest()}")


if __name__ == "__main__":
    try:
        main()
    except Problem as problem:
        sys.exit(f"\nPARADO: {problem}.")
    except subprocess.CalledProcessError:
        sys.exit("\nPARADO: el programa no compila. El motivo está justo encima.")
