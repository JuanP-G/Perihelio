"""Hace de pantalla táctil y de botones: escribe los mismos avisos que mandaría el núcleo."""
import struct
import sys
import time

path, action, *numbers = sys.argv[1:]
numbers = [int(number) for number in numbers]


def send(device, *events):
    for kind, code, value in (*events, (0, 0, 0)):
        device.write(struct.pack("qqHHi", 0, 0, kind, code, value))
    time.sleep(0.02)


with open(path, "wb", buffering=0) as device:
    if action == "boton":
        send(device, (1, numbers[0], 1))
        send(device, (1, numbers[0], 0))
    else:
        x, y, to_x, to_y = numbers
        send(device, (3, 0, x), (3, 1, y), (1, 0x14A, 1))
        for step in range(1, 11):
            send(device, (3, 0, x + (to_x - x) * step // 10), (3, 1, y + (to_y - y) * step // 10))
        send(device, (1, 0x14A, 0))
