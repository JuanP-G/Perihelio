#!/bin/sh
# Lo llama wpa_cli cuando cambia la conexión: pide una dirección a la red y pone el reloj en hora.
interfaz=$1

cerrar() { [ -s "/run/$1.pid" ] && kill "$(cat "/run/$1.pid")" 2>/dev/null; rm -f "/run/$1.pid"; }

case $2 in
    CONNECTED)
        cerrar udhcpc
        cerrar ntpd
        # Se queda en marcha para renovarla.
        if udhcpc -i "$interfaz" -p /run/udhcpc.pid -x hostname:perihelio -t 4 -T 3 -A 5 -b > /dev/null 2>&1; then
            echo "Red: direcciones $(ip -4 addr show dev "$interfaz" | grep -c 'inet '), servidores de nombres $(grep -c nameserver /etc/resolv.conf)"
        fi
        ntpd -n -p 0.es.pool.ntp.org -p 1.es.pool.ntp.org -p 2.es.pool.ntp.org > /dev/null 2>&1 &
        echo $! > /run/ntpd.pid
        ;;
    DISCONNECTED)
        echo "Red: desconectada"
        cerrar udhcpc
        cerrar ntpd
        ;;
esac
