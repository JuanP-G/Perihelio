#!/bin/sh
# Arranca el reloj y vuelve a la versión anterior si la nueva no funciona. Es lo único que no se actualiza por
# wifi, así que es corto a propósito y no necesita nada más que sh.
#
#   arranque.sh [carpeta]     (por defecto, /opt/perihelio)
#
#   estado                    qué versión se usa y cuál está a prueba
#   versiones/0.3.0/Perihelio     el programa de cada versión
#
# Una versión a prueba tiene tres intentos. En cada uno, el reloj tiene que confirmar que funciona (borra
# «prueba» de estado) en PERIHELIO_ESPERA segundos. Si no, se descarta y se usa la de siempre.

raiz=${1:-/opt/perihelio}
espera=${PERIHELIO_ESPERA:-180}
programa=

leer() {
    sed -n "s/^$1=//p" "$raiz/estado"
}

# Se escribe aparte y se cambia de golpe: si se va la luz o no queda sitio, sigue el que había, entero.
escribir() {
    printf 'actual=%s\nprueba=%s\nintentos=%s\ndescartada=%s\n' "$1" "$2" "$3" "$4" > "$raiz/estado.nuevo" &&
        sync &&
        mv -f "$raiz/estado.nuevo" "$raiz/estado" &&
        sync
}

parar() {
    [ -n "$programa" ] && kill "$programa" 2>/dev/null
    exit 0
}
trap parar TERM INT

while :; do
    version=$(leer actual)
    probando=
    prueba=$(leer prueba)
    if [ -n "$prueba" ]; then
        intentos=$(leer intentos)
        if [ "${intentos:-0}" -ge 3 ]; then
            echo "La $prueba no funciona: sigue la $version."
            escribir "$version" "" 0 "$prueba"
        elif escribir "$version" "$prueba" $((${intentos:-0} + 1)) "$(leer descartada)"; then
            version=$prueba
            probando=1
        else
            # Sin poder contar los intentos, se probaría sin fin.
            echo "No se puede escribir en $raiz: sigue la $version."
        fi
    fi

    echo "Arranca la $version."
    "$raiz/versiones/$version/Perihelio" &
    programa=$!

    segundos=0
    while [ -n "$probando" ] && [ -n "$(leer prueba)" ] && kill -0 "$programa" 2>/dev/null; do
        if [ "$segundos" -ge "$espera" ]; then
            kill -9 "$programa" 2>/dev/null
            break
        fi
        sleep 1
        segundos=$((segundos + 1))
    done

    wait "$programa"
    # Para no ocupar el procesador si se cierra una y otra vez.
    sleep 1
done
