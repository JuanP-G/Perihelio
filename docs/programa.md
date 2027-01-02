# El programa del reloj

[English](programa.en.md)

Es `src/Perihelio.Device`: la misma interfaz que el simulador, pero dibujada directamente en la pantalla del aparato, sin
escritorio. Sirve con el núcleo original de Xiaomi, que es el que lleva [el sistema del reloj](sistema.md), y con el núcleo moderno
del que habla [Cómo se instalará](instalacion.md).

> Todavía no se ha encendido en el reloj. Lo del núcleo original se midió con [la primera prueba](aparato.md#visto-funcionar); lo
> del moderno sale de la descripción que trae.

## De dónde saca cada cosa

| Qué | De dónde | Si falta |
|---|---|---|
| Pantalla | `/dev/fb0`, de 32 bits. Está montada en vertical y el programa gira la imagen. Si caben dos, dibuja en la que no se ve | No arranca |
| Dedo y botones | todo lo que haya en `/dev/input` | Se vuelve a buscar cada 3 segundos |
| Brillo | `/sys/class/backlight`, con 16 niveles, o `/sys/class/leds/lcd-backlight`, con 255, en el original | No cambia |
| Luz de la habitación | `/sys/bus/iio`, o el archivo `als` del controlador en el original. Viene apagado y el programa lo enciende | El brillo solo se ajusta a mano |
| Sonido | ALSA, salida `default` | La radio lo dice; la alarma se ve y lo sigue intentando |
| Wifi | `wpa_supplicant`, por `/run/wpa_supplicant/red` | Sale como apagado |
| Si está en hora | lo que diga el núcleo, sea cual sea el programa que lo pone en hora | Avisa de que la hora está sin comprobar |

El núcleo moderno solo describe los botones de volumen. En el original, el de silencio es el 248.

## Qué tiene que tener el Linux

- Con Alpine en ARM de 32 bits, además, [`llamadas.c`](../dispositivo/sistema/llamadas.c), que explica por qué.
- `ffmpeg`, ALSA (`libasound2`), `libfontconfig1`, OpenSSL, `ca-certificates` y `tzdata`. En Debian y Ubuntu se llaman así
  o casi igual. .NET no hace falta: va dentro.
- Un programa que ponga la hora por internet, como `systemd-timesyncd`, porque el reloj la pierde sin corriente.
- `wpa_supplicant` en marcha, con `update_config=1` y la tarjeta enlazada como `red` en `/run/wpa_supplicant`, y algo que pida
  la dirección al conectar. Sin eso no se puede elegir la red desde la pantalla.
- La salida `default` de ALSA y el altavoz encendido y sin silenciar.
- Permiso para usar todo lo de la tabla. Lo más fácil es arrancarlo como administrador.

Si el sistema va en hora universal, que es como viene un Linux sin configurar, el programa usa la de la península. Para otra
zona, como Canarias, cambia `/etc/localtime`.

## Prepararlo

Para el reloj, `tools/sistema/sistema.py` lo hace todo: [Perihelio en el reloj](sistema.md). A mano, para otro Linux (para
empaquetar una actualización del reloj, con `-r linux-musl-arm`):

```powershell
dotnet publish src/Perihelio.Device -c Release -r linux-arm64 -o publicado
```

Lo que deja en `publicado` va en el reloj en `/opt/perihelio/versiones/0.3.0` (con su número), junto a
[`arranque.sh`](../dispositivo/arranque.sh) y a un archivo `estado` que diga cuál se usa:

```text
/opt/perihelio/arranque.sh
/opt/perihelio/estado                      actual=0.3.0
/opt/perihelio/versiones/0.3.0/Perihelio   con permiso de ejecución
```

El sistema tiene que ejecutar `arranque.sh` al encenderse. A partir de ahí se [actualiza solo](actualizaciones.md). El sistema del
reloj todavía no lo usa, así que de momento no se actualiza. Las alarmas,
la ciudad y los ajustes se guardan en `/var/lib/perihelio`.

## Probarlo sin el reloj

`tests/linux/probar.sh` arranca el programa ya preparado en un Linux cualquiera, con los archivos del aparato imitados en una
carpeta (`PERIHELIO_RAIZ`). Pasa el dedo, pulsa un botón, apaga la luz y espera a que suene una alarma. Guarda una captura de
cada paso y lo que ha sonado. GitHub lo hace con cada cambio, en un procesador del mismo tipo que el del reloj.
