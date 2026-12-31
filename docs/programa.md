# El programa del reloj

[English](programa.en.md)

Es `src/Perihelio.Device`: la misma interfaz que el simulador, pero dibujada directamente en la pantalla del aparato, sin
escritorio. Está hecho para Linux y para el núcleo adaptado a este reloj del que habla
[Cómo se instalará](instalacion.md).

> Todavía no se ha encendido en el reloj. Lo que dice esta página del aparato sale de la descripción que trae ese núcleo.

## De dónde saca cada cosa

| Qué | De dónde | Si falta |
|---|---|---|
| Pantalla | `/dev/fb0`, de 32 bits. Está montada en vertical y el programa gira la imagen | No arranca |
| Dedo y botones | todo lo que haya en `/dev/input` | Se vuelve a buscar cada 3 segundos |
| Brillo | `/sys/class/backlight`. Solo tiene 16 niveles | No cambia |
| Luz de la habitación | `/sys/bus/iio`. Viene apagado y el programa lo enciende | El brillo solo se ajusta a mano |
| Sonido | ALSA, salida `default` | La radio lo dice; la alarma se ve y lo sigue intentando |
| Nombre del wifi | la orden `iw dev` | No se enseña |
| Si está en hora | lo que diga el núcleo, sea cual sea el programa que lo pone en hora | Avisa de que la hora está sin comprobar |

Ese núcleo solo describe los botones de volumen. Falta averiguar dónde está el de silencio.

## Qué tiene que tener el Linux

- `ffmpeg`, `iw`, ALSA (`libasound2`), `libfontconfig1`, OpenSSL, `ca-certificates` y `tzdata`. En Debian y Ubuntu se llaman así
  o casi igual. .NET no hace falta: va dentro.
- Un programa que ponga la hora por internet, como `systemd-timesyncd`, porque el reloj la pierde sin corriente.
- El wifi ya configurado. Desde la pantalla todavía no se puede.
- La salida `default` de ALSA con mezcla, que es lo normal, y el altavoz encendido y sin silenciar.
- Permiso para usar todo lo de la tabla. Lo más fácil es arrancarlo como administrador.

Si el sistema va en hora universal, que es como viene un Linux sin configurar, el programa usa la de la península. Para otra
zona, como Canarias, cambia `/etc/localtime`.

## Prepararlo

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

El sistema tiene que ejecutar `arranque.sh` al encenderse. A partir de ahí se [actualiza solo](actualizaciones.md). Las alarmas,
la ciudad y los ajustes se guardan en `/var/lib/perihelio`.

## Probarlo sin el reloj

`tests/linux/probar.sh` arranca el programa ya preparado en un Linux cualquiera, con los archivos del aparato imitados en una
carpeta (`PERIHELIO_RAIZ`). Pasa el dedo, pulsa un botón, apaga la luz y espera a que suene una alarma. Guarda una captura de
cada paso y lo que ha sonado. GitHub lo hace con cada cambio, en un procesador del mismo tipo que el del reloj.
