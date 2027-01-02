#!/bin/sh
# Abre en la memoria la versión que toca de Perihelio, la arranca y vuelve a la anterior si la nueva no funciona. No se
# actualiza por wifi, así que es corto a propósito y no necesita nada más que sh y unzip. Termina cuando se cierra el
# programa: quien lo lanza lo vuelve a lanzar.
#
#   arranque.sh <carpeta> <memoria>
#
#   <carpeta>/estado                  qué versión se usa y cuál está a prueba
#   <carpeta>/versiones/0.3.0.zip     el paquete de cada versión
#   <memoria>/0.3.0/Perihelio         la que se ha abierto
#
# Una versión a prueba tiene tres intentos. En cada uno, el reloj tiene que confirmar que funciona (borra
# «prueba» de estado) en PERIHELIO_ESPERA segundos. Si no, se descarta y se usa la de siempre.

raiz=$1
memoria=$2
espera=${PERIHELIO_ESPERA:-180}
programa=
export PERIHELIO_VERSIONES="$raiz"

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

# En la memoria solo cabe una con holgura. Si ya está abierta entera, vale la misma.
abrir() {
    [ -e "$memoria/$1/.entera" ] && return
    rm -rf "${memoria:?}"/*
    mkdir -p "$memoria/$1" &&
        unzip -q -o "$raiz/versiones/$1.zip" -d "$memoria/$1" &&
        chmod +x "$memoria/$1/Perihelio" &&
        : > "$memoria/$1/.entera"
}

parar() {
    [ -n "$programa" ] && kill "$programa" 2>/dev/null
    exit 0
}
trap parar TERM INT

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
if ! abrir "$version"; then
    echo "No se puede abrir la $version."
    exit 1
fi
"$memoria/$version/Perihelio" &
programa=$!

segundos=0
while [ -n "$probando" ] && [ -n "$(leer prueba)" ] && kill -0 "$programa" 2>/dev/null; do
    if [ "$segundos" -ge "$espera" ]; then
        echo "La $version no contesta."
        kill -9 "$programa" 2>/dev/null
        break
    fi
    sleep 1
    segundos=$((segundos + 1))
done

wait "$programa"
