"""Mete archivos en la carpeta principal de un ext4 recién hecho por mke2fs, y los lee.

El mke2fs de Windows no sabe meterlos él (falla al leer la carpeta). Aquí basta con lo más sencillo: un solo grupo de
bloques, sin sumas de comprobación y sin nada dentro todavía.
"""
import struct

BLOCK = 4096
SUPER = 1024
LABEL = 120
MOST_BLOCKS_PER_EXTENT = 32768


class Bits:
    """Un mapa de qué está ocupado."""

    def __init__(self, image, block):
        self.image, self.start = image, block * BLOCK

    def is_used(self, number):
        return self.image[self.start + number // 8] >> number % 8 & 1

    def use(self, number):
        assert not self.is_used(number)
        self.image[self.start + number // 8] |= 1 << number % 8


def label(image):
    """El nombre que se le puso al formatearlo, o nada si no es un ext4."""
    if image[SUPER + 56:SUPER + 58] != b"\x53\xef":
        return ""
    return image[SUPER + LABEL:SUPER + LABEL + 16].split(b"\0")[0].decode(errors="replace")


def read_file(image, name):
    """Lo que hay en un archivo de los que mete add_files, o None si ya no está. No mira el diario."""
    place = find_file(image, name)
    return place and bytes(image[place[0]:place[0] + place[1]])


def replace_file(image, name, data):
    """Cambia un archivo por otro que mide lo mismo."""
    start, size = find_file(image, name)
    if size != len(data):
        raise ValueError(f"{name} tendría que medir {size} bytes")
    return image[:start] + data + image[start + size:]


def find_file(image, name):
    """Dónde empieza y cuánto mide, o None."""
    inode_size, = struct.unpack_from("<H", image, SUPER + 88)
    table = struct.unpack_from("<I", image, BLOCK + 8)[0] * BLOCK

    def place(number):
        inode = table + (number - 1) * inode_size
        size, = struct.unpack_from("<I", image, inode + 4)
        magic, count, _, depth = struct.unpack_from("<HHHH", image, inode + 40)
        # add_files los deja siempre seguidos.
        if magic != 0xF30A or depth or count != 1:
            return None
        return struct.unpack_from("<I", image, inode + 60)[0] * BLOCK, size

    start, size = place(2) or (0, 0)
    folder, at = image[start:start + size], 0
    while at + 8 <= len(folder):
        number, length, name_length, _ = struct.unpack_from("<IHBB", folder, at)
        if number and folder[at + 8:at + 8 + name_length] == name.encode():
            return place(number)
        if length < 8:
            break
        at += length
    return None


def without_free_end(image):
    """Lo mismo sin lo que queda libre al final, que no hace falta escribir."""
    blocks, = struct.unpack_from("<I", image, SUPER + 4)
    used = Bits(image, struct.unpack_from("<I", image, BLOCK)[0])
    end = next(block for block in range(blocks, 0, -1) if used.is_used(block - 1))
    if any(image[end * BLOCK:]):
        raise ValueError("hay algo escrito en lo que debería estar libre")
    return image[:end * BLOCK]


def add_files(image, files, when):
    """Cambia la imagen, que tiene que ser un bytearray."""
    blocks, free_blocks, free_inodes, first_block, block_size = (
        struct.unpack_from("<I", image, SUPER + at)[0] for at in (4, 12, 16, 20, 24))
    first_inode, inode_size = struct.unpack_from("<IH", image, SUPER + 84)
    checksums = struct.unpack_from("<I", image, SUPER + 100)[0] & 0x410  # gdt_csum y metadata_csum
    if block_size != 2 or first_block != 0 or checksums or len(image) != blocks * BLOCK or blocks > 32768:
        raise ValueError("no es un ext4 sencillo, de un solo grupo")
    block_map, inode_map, inode_table = struct.unpack_from("<III", image, BLOCK)
    used_blocks, used_inodes = Bits(image, block_map), Bits(image, inode_map)

    def inode_at(number):
        return inode_table * BLOCK + (number - 1) * inode_size

    def first_extent(inode):
        magic, count, _, depth = struct.unpack_from("<HHHH", image, inode + 40)
        assert (magic, count, depth) == (0xF30A, 1, 0)
        return struct.unpack_from("<I", image, inode + 40 + 12 + 8)[0]

    # La carpeta principal (el inodo 2) ya tiene «.», «..» y «lost+found»; el último se queda con el sitio que sobra.
    folder = first_extent(inode_at(2)) * BLOCK
    at = folder
    while at + struct.unpack_from("<H", image, at + 4)[0] < folder + BLOCK:
        at += struct.unpack_from("<H", image, at + 4)[0]
    place = at + 8 + (image[at + 6] + 3 & ~3)
    struct.pack_into("<H", image, at + 4, place - at)

    number, block = first_inode, 0
    names = list(files)
    for name, data in files.items():
        while used_inodes.is_used(number - 1):
            number += 1
        used_inodes.use(number - 1)
        needed, extents = -(-len(data) // BLOCK), []
        for index in range(needed):
            while used_blocks.is_used(block):
                block += 1
            used_blocks.use(block)
            image[block * BLOCK:(block + 1) * BLOCK] = data[index * BLOCK:(index + 1) * BLOCK].ljust(BLOCK, b"\0")
            if extents and extents[-1][2] + extents[-1][1] == block and extents[-1][1] < MOST_BLOCKS_PER_EXTENT:
                extents[-1][1] += 1
            else:
                extents.append([index, 1, block])
        assert len(extents) <= 4

        inode = inode_at(number)
        image[inode:inode + inode_size] = bytes(inode_size)
        struct.pack_into("<HHIIIIIHHII", image, inode, 0o100600, 0, len(data), when, when, when, 0, 0, 1, needed * BLOCK // 512, 0x80000)
        struct.pack_into("<HHHHI", image, inode + 40, 0xF30A, len(extents), 4, 0, 0)
        for index, (first, count, start) in enumerate(extents):
            struct.pack_into("<IHHI", image, inode + 52 + 12 * index, first, count, 0, start)
        struct.pack_into("<H", image, inode + 128, 32)

        text = name.encode()
        length = folder + BLOCK - place if name == names[-1] else 8 + (len(text) + 3 & ~3)
        struct.pack_into("<IHBB", image, place, number, length, len(text), 1)
        image[place + 8:place + 8 + len(text)] = text
        place += length
        free_blocks -= needed
        free_inodes -= 1

    struct.pack_into("<II", image, SUPER + 12, free_blocks, free_inodes)
    struct.pack_into("<HH", image, BLOCK + 12, free_blocks, free_inodes)
