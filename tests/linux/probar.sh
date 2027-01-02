#!/bin/bash
# Arranca el programa del reloj en un Linux sin pantalla, como lo hará en el aparato: con dispositivo/arranque.sh y con
# los archivos del aparato imitados en una carpeta. Toca la pantalla, pulsa un botón y espera a que suene una alarma.
#
#   probar.sh <carpeta publicada> <carpeta para las capturas>
set -euo pipefail

aqui=$(cd "$(dirname "$0")" && pwd)
publicado=$1
mkdir -p "$2"
salida=$(cd "$2" && pwd)
raiz=$(mktemp -d)
pantalla=$raiz/dev/fb0
brillo=$raiz/sys/class/backlight/backlight-lcd/brightness
sensor=$raiz/sys/bus/iio/devices/device0
datos=$raiz/var/lib/perihelio

fallar() { echo "FALLA: $1"; cat "$salida/programa.txt"; exit 1; }
esperar() { # segundos, qué se espera, orden
    for _ in $(seq $(($1 * 4))); do if "${@:3}"; then return; fi; sleep 0.25; done
    fallar "$2"
}
capturar() {
    ffmpeg -v error -y -f rawvideo -pixel_format bgr0 -video_size 480x800 -i "$pantalla" -vf transpose=1 -frames:v 1 "$salida/$1.png"
}

mkdir -p "$raiz"/sys/class/graphics/fb0 "$raiz"/dev/input "$sensor" "$(dirname "$brillo")" "$datos"
echo 480,800 > "$raiz/sys/class/graphics/fb0/virtual_size"
echo 1920 > "$raiz/sys/class/graphics/fb0/stride"
echo 32 > "$raiz/sys/class/graphics/fb0/bits_per_pixel"
head -c $((480 * 800 * 4)) /dev/zero > "$pantalla"
mkfifo "$raiz/dev/input/event0"
echo 16 > "$(dirname "$brillo")/max_brightness"
echo 9 > "$brillo"
echo 1000 > "$sensor/in_illuminance_raw"
echo 0.404858299 > "$sensor/in_illuminance_scale"
echo 0 > "$sensor/in_illuminance_en"
printf Madrid > "$datos/ciudad.txt"
alarma=$(TZ=Europe/Madrid date -d '+100 seconds' +%H:%M:00)
echo "[{\"Id\":\"00000000-0000-0000-0000-000000000001\",\"Time\":\"$alarma\",\"Days\":0,\"Enabled\":true}]" > "$datos/alarmas.json"

# El altavoz es un archivo, que se escribe al ritmo al que sonaría.
cat > ~/.asoundrc <<FIN
pcm.!default {
    type plug
    slave.pcm {
        type file
        slave.pcm { type null }
        file "| python3 $aqui/altavoz.py $salida/sonido.raw"
        format raw
    }
}
FIN

reloj=$raiz/opt/perihelio
mkdir -p "$reloj/versiones"
(cd "$publicado" && python3 -m zipfile -c "$reloj/versiones/0.0.1.zip" *)
printf 'actual=0.0.1\nprueba=\nintentos=0\ndescartada=\n' > "$reloj/estado"

PERIHELIO_RAIZ=$raiz sh "$aqui/../../dispositivo/arranque.sh" "$reloj" "$raiz/memoria" > "$salida/programa.txt" 2>&1 &
arranque=$!
trap 'kill $arranque 2>/dev/null || true' EXIT

dibujado() { [ "$(tr -d '\0' < "$pantalla" | head -c 100000 | wc -c)" -ge 100000 ]; }
esperar 30 "no dibuja nada" dibujado
sleep 5
capturar 1-hora
[ "$(cat "$sensor/in_illuminance_en")" = 1 ] || fallar "no enciende el sensor de luz"

python3 "$aqui/dedo.py" "$raiz/dev/input/event0" deslizar 650 240 150 240
sleep 2
capturar 2-radio

sleep 4
python3 "$aqui/dedo.py" "$raiz/dev/input/event0" boton 115
sleep 0.7
capturar 3-volumen

programa=$(pgrep -f "$raiz/memoria/0.0.1/Perihelio")
echo "Memoria: $(($(awk '/VmRSS/ {print $2}' "/proc/$programa/status") / 1024)) MB"
antes=$(awk '{print $14 + $15}' "/proc/$programa/stat"); sleep 10
echo "Procesador en reposo: $((($(awk '{print $14 + $15}' "/proc/$programa/stat") - antes) / 10)) %"

echo 2 > "$sensor/in_illuminance_raw"
aoscuras() { [ "$(cat "$brillo")" -le 4 ]; }
esperar 30 "no baja el brillo a oscuras" aoscuras
capturar 4-oscuras

suena() { [ -s "$salida/sonido.raw" ] && [ "$(cat "$brillo")" = 16 ]; }
esperar 130 "no suena la alarma" suena
sleep 3
capturar 5-alarma

kill $arranque
cerrado() { ! kill -0 "$programa" 2>/dev/null; }
esperar 10 "no se cierra al apagar" cerrado
[ -s "$datos/ajustes.json" ] || fallar "no guarda los ajustes"
ffmpeg -v error -y -f s16le -ar 44100 -ac 1 -i "$salida/sonido.raw" "$salida/sonido.wav"
rm "$salida/sonido.raw"
grep -iE "exception|error" "$salida/programa.txt" && fallar "hay errores"
echo "Todo bien."
