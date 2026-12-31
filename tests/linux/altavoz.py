"""Hace de altavoz: guarda lo que le llega, a la misma velocidad a la que sonaría."""
import sys
import time

with open(sys.argv[1], "ab", buffering=0) as sound:
    while block := sys.stdin.buffer.read(8820):
        sound.write(block)
        time.sleep(0.1)
