#!/bin/sh
# Enciende el wifi con los controladores de Xiaomi y lo mantiene en marcha. Lo lanza arranque.sh en cada arranque, aparte, con
# Perihelio ya abierto: si algo falla aquí, el reloj sigue. arranque.sh trabaja fuera de la carpeta del sistema, así que aquí
# /sistema es el sistema y /datos la partición cache.
#
# A qué red conectarse lo decide Perihelio, que habla con wpa_supplicant. Aquí nada escucha en la red.
#
# Lo que escribe queda en el registro y también en /datos/wifi.txt: si arranca Xiaomi, el registro de la recuperación se
# pierde, pero ese archivo no. De Xiaomi solo lee: abre sus particiones sin permiso para escribir.
export PATH=/usr/sbin:/usr/bin:/sbin:/bin

dentro() { chroot /sistema "$@"; }

# Como head, pero sin cortar: a quien se le cierra la salida se le puede acabar el trabajo.
primeras() {
    van=0
    while IFS= read -r linea; do
        [ $van -lt "$1" ] && echo "$linea"
        van=$((van + 1))
    done
}

# Un paso con su nombre, que no puede durar más de unos segundos.
paso() {
    nombre=$1 segundos=$2
    shift 2
    echo "-- $nombre"
    rm -f /wifi-tarde
    setsid sh "$0" limitado "$segundos" "$@" 2>&1 < /dev/null | primeras 400
    [ -e /wifi-tarde ] && echo "Ha tardado más de $segundos segundos y se ha cerrado"
}

# Al pasarse de tiempo cierra el grupo entero. Si quedara abierto algo de lo que ha lanzado, se esperaría siempre.
limitado() {
    segundos=$1
    shift
    (sleep "$segundos"; touch /wifi-tarde; kill -9 -$$) > /dev/null 2>&1 &
    vigilante=$!
    "$@"
    kill $vigilante
}

esperar() {
    for _ in $(seq "$2"); do
        [ -e "$1" ] && return 0
        sleep 1
    done
    echo "No ha aparecido $1"
    return 1
}

# Las particiones de Android van todas dentro de super. super.txt dice dónde empieza cada una.
abrir_android() {
    for caja in /sys/class/block/*/uevent; do
        grep -q '^PARTNAME=super$' "$caja" && super=/dev/$(sed -n 's/^DEVNAME=//p' "$caja")
    done
    [ -n "$super" ] || { echo "No aparece la partición super"; return 1; }
    mkdir -p /android /vendor
    while read -r nombre principio; do
        case $nombre in system) carpeta=/android ;; vendor) carpeta=/vendor ;; *) continue ;; esac
        hueco=$(losetup -f) && losetup -r -o "$principio" "$hueco" "$super" \
            && mount -t ext4 -o ro,noload,nosuid,nodev "$hueco" "$carpeta" || { echo "No se puede abrir $nombre"; return 1; }
    done < /sistema/etc/super.txt
    mount --bind /vendor /android/vendor
    for carpeta in dev proc sys; do mount --bind "/$carpeta" "/android/$carpeta"; done
    mount -t tmpfs tmpfs /android/data
    mount -t tmpfs tmpfs /android/apex
    mkdir -p /android/apex/com.android.runtime
    mount --bind /android/system/apex/com.android.runtime.release /android/apex/com.android.runtime
    cp /sistema/usr/lib/perihelio/propiedades.so /android/data/
}

de_android() { LD_PRELOAD=/data/propiedades.so chroot /android "$@"; }

cargar() {
    insmod "/vendor/lib/modules/$1.ko" && echo "$1 cargado"
}

encender_wifi() {
    esperar /dev/wmtWifi 15 || return 1
    echo 1 > /dev/wmtWifi
    esperar /sys/class/net/wlan0 10 && echo "Encendido"
}

# Los archivos que piden los controladores y el núcleo no encuentra solo. En Android contesta ueventd. Si nadie dice que uno
# no está, quien lo pide espera un minuto.
archivos() {
    while sleep 0.2; do
        for pedido in /sys/class/firmware/*/loading; do
            [ -e "$pedido" ] || continue
            carpeta=${pedido%/loading}
            nombre=${carpeta##*/}
            if [ -f "/vendor/firmware/$nombre" ]; then
                echo "Piden $nombre: se les da"
                echo 1 > "$pedido" && cat "/vendor/firmware/$nombre" > "$carpeta/data" && echo 0 > "$pedido"
            else
                echo "Piden $nombre: no está"
                echo -1 > "$pedido"
            fi
        done
    done
}

encender_chip() {
    paso "abrir Android" 20 sh "$0" abrir_android
    mountpoint -q /vendor || return 1
    # Sin salto de línea al final: este núcleo lo tomaría como parte del nombre de la carpeta y no encontraría nada.
    printf %s /vendor/firmware > /sys/module/firmware_class/parameters/path
    # Lo que cuenta el núcleo mientras se enciende, por si falla.
    setsid /init nucleo 2>&1 &
    oyente=$!
    setsid sh "$0" archivos 2>&1 &
    archivero=$!
    paso "modulo wmt_drv" 20 sh "$0" cargar wmt_drv
    # Cerrarlo mientras espera un archivo reinicia el reloj. Por eso tiene tiempo de sobra y «archivos» le contesta enseguida.
    paso "wmt_loader" 75 sh "$0" de_android /vendor/bin/wmt_loader
    # Se queda trabajando: el chip le pide cosas cada vez que se enciende.
    sh "$0" de_android /vendor/bin/wmt_launcher -p /vendor/firmware/ 2>&1 | primeras 60 &
    sleep 5
    paso "modulo wmt_chrdev_wifi" 20 sh "$0" cargar wmt_chrdev_wifi
    paso "modulo wlan_drv_gen2" 30 sh "$0" cargar wlan_drv_gen2
    paso "encender el wifi" 45 sh "$0" encender_wifi
    kill -9 -$oyente -$archivero
    [ -e /sys/class/net/wlan0 ] || return 1

    # Sin los datos de fábrica, que están en una partición que no se abre, puede que la dirección cambie en cada arranque.
    nueva=$(sha256sum < /sys/class/net/wlan0/address)
    [ -e /datos/direccion ] && { [ "$nueva" = "$(cat /datos/direccion)" ] && echo "Misma dirección" || echo "Otra dirección"; }
    echo "$nueva" > /datos/direccion
}

# Lo que tiene que estar siempre en marcha, aunque se caiga.
siempre() {
    while :; do
        "$@"
        echo "Se ha cerrado $1 $2 ($?)"
        sleep 5
    done
}

# Avisa a red.sh cada vez que se conecta o se pierde la conexión.
vigilar() {
    # Si ya estaba conectado cuando empieza a mirar, nadie se lo dice.
    (
        sleep 5
        if dentro wpa_cli -p /run/wpa_supplicant -i "$1" status | grep -q wpa_state=COMPLETED && [ ! -s /sistema/run/ntpd.pid ]; then
            dentro /etc/perihelio/red.sh "$1" CONNECTED
        fi
    ) &
    dentro wpa_cli -p /run/wpa_supplicant -i "$1" -a /etc/perihelio/red.sh
}

conectar() {
    interfaz=$1 controlador=$2
    (
        # La clave del wifi solo la puede leer el sistema.
        umask 077
        mkdir -p /sistema/run/wpa_supplicant
        [ -s /datos/perihelio/wifi.conf ] || dentro cp /etc/perihelio/wifi.conf /datos/perihelio/wifi.conf
    )
    dentro ip link set "$interfaz" up
    siempre dentro wpa_supplicant -i "$interfaz" -D "$controlador" -c /datos/perihelio/wifi.conf 2>&1 | sin_nombres &
    esperar "/sistema/run/wpa_supplicant/$interfaz" 20 || return 1
    # Para que Perihelio no tenga que saber cómo se llama la tarjeta.
    ln -sf "$interfaz" /sistema/run/wpa_supplicant/red
    siempre vigilar "$interfaz" 2>&1 | sin_nombres
}

# Ni los nombres de las redes ni las direcciones de los aparatos se apuntan.
sin_nombres() {
    primeras 300 | while IFS= read -r linea; do
        echo "$linea" | sed -E "s/([0-9a-fA-F]{2}:){5}[0-9a-fA-F]{2}/(aparato)/g; s/(SSID|ssid)[= ]?'[^']*'/\1 (red)/g; s/ssid=\"[^\"]*\"/ssid (red)/g"
    done
}

# Para poder cerrar un paso entero tiene que ir en su propio grupo, así que cada uno vuelve a entrar por aquí.
if [ $# -gt 0 ]; then
    "$@"
    exit
fi

{
    echo "== Wifi"
    # Solo lo usan las pruebas, que no tienen este chip.
    imitada=$(sed -n 's/.*perihelio\.red=\([^ ]*\).*/\1/p' /proc/cmdline)
    if [ -n "$imitada" ]; then
        conectar "$imitada" wired
    elif [ "$(cat /datos/wifi-intentos 2>/dev/null)" = xx ]; then
        # Dos arranques seguidos sin llegar al final: puede que sea esto lo que reinicia el reloj. Se descansa uno.
        echo "Las dos últimas veces no se terminó de encender. Esta se deja apagado."
        rm /datos/wifi-intentos
    else
        printf x >> /datos/wifi-intentos
        sync
        encender_chip && bien=1
        rm /datos/wifi-intentos
        sync
        if [ "$bien" ]; then conectar wlan0 nl80211; else echo "No se ha podido encender"; fi
    fi
    echo "== Fin del wifi"
} 2>&1 | /init apuntar /datos/wifi.txt
