#!/busybox sh
# Prepara el sistema del reloj y abre Perihelio. Lo lanza inicio.c, que apunta todo lo que se escriba aquí.
# Las líneas que empiezan por @ salen también en la pantalla.
#
# El sistema va comprimido en la partición cache, con su huella, y se abre en la memoria. Así un corte de luz no puede
# dejarlo a medias. En cache solo se escriben los datos (alarmas, ajustes, el wifi, la última hora y el azar) y las versiones
# nuevas de Perihelio que llegan por wifi, sin tocar la que funciona.
export PATH=/bin
/busybox mkdir -p /bin /datos /sistema
/busybox --install -s /bin

fallar() {
    echo "@$1"
    exit 1
}

# La partición con ese nombre. Puede tardar en aparecer.
particion() {
    for _ in $(seq 40); do
        for caja in /sys/class/block/*/uevent; do
            if grep -q "^PARTNAME=$1\$" "$caja" 2>/dev/null; then
                nombre=$(sed -n 's/^DEVNAME=//p' "$caja")
                [ -b "/dev/$nombre" ] && echo "/dev/$nombre" && return 0
            fi
        done
        sleep 0.25
    done
    return 1
}

# Deja lo del usuario en un archivo que ya tiene el sitio reservado, para que se pueda leer por cable y conservarlo al grabar
# otra versión. Solo si ha cambiado: la memoria se gasta con cada escritura.
guardar() {
    tar -c -f /guardado -C /datos perihelio || return
    [ "$(wc -c < /guardado)" -le "$(wc -c < /datos/guardado.tar)" ] || return
    cmp -s /guardado /guardado-antes && return
    dd if=/guardado of=/datos/guardado.tar bs=4k conv=notrunc && sync && mv /guardado /guardado-antes
}

if [ ! -e /preparado ]; then
    echo "@Preparando el sistema"
    cache=$(particion cache) || fallar "No aparece la partición cache."
    # Un intento anterior pudo quedarse a medias.
    umount /sistema 2>/dev/null
    umount /datos 2>/dev/null
    mount -t ext4 -o noatime,nosuid,nodev "$cache" /datos || fallar "No se puede abrir la partición cache."
    [ -e /datos/sistema.sha256 ] || fallar "El sistema no está grabado en cache."

    (cd /datos && sha256sum -c sistema.sha256) || fallar "El sistema está mal grabado. Hay que grabarlo otra vez."
    mount -t tmpfs -o size=400m,mode=755 tmpfs /sistema || fallar "No se puede usar la memoria."
    gunzip -c /datos/sistema.tar.gz | tar -x -f - -C /sistema || fallar "No se puede abrir el sistema."

    cd /sistema && mkdir -p dev proc sys tmp run datos var/cache apuntes.d && chmod 1777 tmp && cd /
    mkdir -p /dev/shm /dev/pts
    mount -t tmpfs -o mode=1777 tmpfs /dev/shm
    mount -t devpts devpts /dev/pts
    for carpeta in dev proc sys datos; do mount --bind "/$carpeta" "/sistema/$carpeta"; done
    ln -sf /proc/self/fd /dev/fd
    # Recién grabada una versión, lo que había antes viene en ese archivo.
    if [ ! -e /datos/perihelio ] && [ -n "$(head -c 9 /datos/guardado.tar | tr -d '\0')" ]; then
        tar -x -f /datos/guardado.tar -C /datos && echo "Se conservan las alarmas y los ajustes"
    fi
    mkdir -p /datos/perihelio
    # Recién grabada, la primera versión viene suelta. El estado, al final: si se corta antes, se empieza otra vez.
    if [ ! -s /datos/programa/estado ]; then
        paquete=$(ls /datos/perihelio-*.zip) && version=${paquete#/datos/perihelio-} && version=${version%.zip} || fallar "Falta el programa."
        mkdir -p /datos/programa/versiones && ln -f "$paquete" "/datos/programa/versiones/$version.zip" &&
            echo "actual=$version" > /datos/programa/estado.nuevo && sync &&
            mv /datos/programa/estado.nuevo /datos/programa/estado && sync || fallar "No se puede preparar el programa."
    fi
    rm -f /datos/perihelio-*.zip
    dd if=/dev/zero of=/datos/wifi.txt bs=4k count=$(($(wc -c < /datos/wifi.txt) / 4096)) conv=notrunc 2> /dev/null
    ip link set lo up

    /init azar /datos/semilla || echo "No se ha podido usar el azar guardado"

    # Sin corriente se pierde la hora. La última apuntada se queda corta, pero acerca más que el año 2020.
    guardada=$(cat /datos/hora 2>/dev/null)
    [ "$(date +%s)" -lt "${guardada:-0}" ] && date -s "@$guardada"
    (
        while :; do
            for _ in 1 2 3 4 5; do
                sleep 60
                guardar
            done
            date +%s > /datos/hora.nueva && mv /datos/hora.nueva /datos/hora
            # El reloj del procesador la conserva mientras no se desenchufe.
            hwclock -w -u
        done
    ) > /dev/null 2>&1 &

    sh /sistema/altavoz.sh

    touch /preparado
    # Aparte, para que el reloj se vea cuanto antes y siga aunque falle.
    (sleep 8; exec sh /sistema/wifi.sh) < /dev/null > /apuntes 2>&1 &
fi

echo "@Abriendo Perihelio"
echo "@@"
exec chroot /sistema /usr/bin/env -i \
    PATH=/usr/sbin:/usr/bin:/sbin:/bin HOME=/datos/perihelio LANG=C.UTF-8 DOTNET_gcServer=0 DOTNET_TieredPGO=0 \
    sh /opt/perihelio/arranque.sh /datos/programa /opt/perihelio/versiones
