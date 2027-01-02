#!/bin/sh
# Lleva el sonido hasta el altavoz.
#
# El procesador de sonido tiene dentro una red de interruptores que al encender está abierta. Los nombres y los valores son
# los que pone Xiaomi (vendor/etc/mixer_paths.xml), comprobados en el reloj: suena por la salida de línea y no por la de
# auriculares. El camino es: amplificador de voz, salida de línea y amplificador de fuera, que es el que mueve el altavoz.
export PATH=/usr/sbin:/usr/bin:/sbin:/bin
poner() { chroot /sistema amixer -q -c 0 cset "name=$1" "$2" || echo "No se puede poner $1"; }

# 10 de 15, que son 2 dB: el volumen que Xiaomi da al altavoz (PlaybackVolAna_AudioParam.xml).
poner "Voice Amp Playback Volume" 10

poner "INT ADDA O03_O04 Switch" 1
poner "I2S O03_O04 Switch" 1
for cruce in "O03 I05" "O04 I06" "O03 I07" "O04 I08"; do poner "$cruce Switch" 1; done
poner "LINEOUT Mux" VOICE_AMP
poner "LINEOUT Ext Amp Switch" 1
poner "Ext Spk Amp Switch" 1
