# Perihelio en el reloj

[English](sistema.en.md)

Un sistema propio completo: el núcleo original de Xiaomi, un Linux mínimo (Alpine, 81 MB abierto) y Perihelio. No queda nada de
Android en marcha.

> **En pruebas.** Ya arranca en un reloj de verdad, y allí se conecta al wifi, se pone en hora y suena la radio.

## Dónde va

| Zona | Qué lleva |
|---|---|
| `boot` y `recovery`, 16 MB cada una | Lo mismo en las dos: el núcleo original, [`inicio.c`](../dispositivo/inicio.c), BusyBox y [`arranque.sh`](../dispositivo/sistema/arranque.sh) |
| `cache`, 128 MB | El sistema comprimido con su huella, Perihelio en su paquete, las alarmas, los ajustes, el wifi y la última hora. Android la usaba para descargas temporales |

`boot` es lo que arranca el reloj al enchufarlo sin más, también cuando vuelve la luz: por eso sale siempre Perihelio. `recovery` es lo
que arranca con volumen + y volumen − pulsados, y queda de reserva. El sistema de Xiaomi sigue entero en `super`, sin usarse, y
`reponer` vuelve a él.

> **`boot` está probado en un reloj imitado, no en uno de verdad.** Lleva el mismo núcleo y el mismo programa que `recovery`, que sí.

## Cómo arranca

1. El núcleo lanza `inicio.c`, que crea los archivos de `/dev`, enciende la pantalla y apunta lo que pasa.
2. `arranque.sh` abre `cache`, comprueba la huella del sistema y lo descomprime en la memoria. Como nunca se escribe encima, un
   corte de luz no puede dejarlo a medias.
3. Otro [`arranque.sh`](../dispositivo/arranque.sh) abre Perihelio, con la versión que toque: [Actualizaciones](actualizaciones.md). Si se cierra, se vuelve a abrir. Si falla tres veces seguidas, descansa un minuto y enseña el motivo.

## Qué falta

- **Cortes de luz.** Al volver la corriente arranca solo y conserva las alarmas, pero la que tocaba mientras estaba apagado se la
  salta. Hasta que encuentra el wifi va retrasado lo que haya durado el corte. Mientras siga así, **no lo uses como único despertador.**

Lo que sí lleva es una protección contra el **calor**: si pasa de 85 °C en tres lecturas seguidas, se apaga. El núcleo de Xiaomi también sabe hacerlo, pero los límites se
los da un programa de Android que aquí no está.

## El wifi

Unos segundos después de abrirse Perihelio, [`wifi.sh`](../dispositivo/sistema/raiz/wifi.sh) lo enciende, y tarda cerca de un minuto:

1. Carga los controladores de Xiaomi, que lee de sus zonas sin poder escribir en ellas.
2. Abre `wpa_supplicant`, que lleva la conexión. La red y la contraseña se eligen en Ajustes → Wifi.
3. Al conectar, [`red.sh`](../dispositivo/sistema/raiz/etc/perihelio/red.sh) pide una dirección y pone el reloj en hora.

- Solo ve redes de **2,4 GHz**, con WPA2 o sin contraseña. Las que solo admiten WPA3 no valen.
- No se guarda la contraseña tal como se escribe, sino la clave que sale de ella. **Esa clave también sirve para entrar en la red**, y
  va en `cache` y en las copias de `copias/prueba`: no las compartas.
- En el registro no se apuntan ni los nombres de las redes ni las direcciones.
- Si dos arranques seguidos se cortan mientras se enciende, al siguiente se deja apagado, por si es lo que reinicia el reloj.

## Qué hace falta

- Haber hecho la [copia](copia.md) y los pasos 1 a 3 de [la primera prueba](prueba.md): el reloj tiene que estar desbloqueado.
- Para montarlo: el SDK de Android con el NDK y `platform-tools`, .NET 10, Pillow y Python.

## Los pasos

| Paso | Orden | Qué escribe | Conexiones |
|---|---|---|---|
| Bajar las piezas de Alpine | `python tools\sistema\bajar.py` | Nada: es en el PC | 0 |
| Montar las imágenes | `python tools\sistema\sistema.py` | Nada: es en el PC | 0 |
| Grabarlo | `python tools\prueba\grabar.py sistema` | `cache`, después `recovery` y lo último `boot` | 3 |
| Encenderlo | Enchufar el cargador, sin pulsar nada | Sus datos, en `cache` | 0 |
| Sacar lo apuntado | `python tools\prueba\grabar.py registro` | Nada | 1 |
| Quitarlo | `python tools\prueba\grabar.py reponer` | `boot` y `recovery` originales y lo que había en `cache` | 3 |

- Cada lectura de `cache` tarda unos cuatro minutos, así que grabarlo lleva alrededor de un cuarto de hora.
- Antes de escribir se guarda lo que haya en `cache`, para poder devolverlo igual.
- Volver a grabarlo conserva las alarmas, los ajustes y el wifi, si la versión que había ya los guardaba. Se guardan cada minuto.
- Lo que se saca lleva el número de serie. Se queda en `copias/prueba`, que no se sube.

## Cómo está probado

`tests/sistema/prueba_arranque.py` arranca las tres imágenes con [QEMU](https://www.qemu.org), sin ventana ni sonido. Comprueba que
sale la hora, que cambia sin que nadie lo toque, que el dedo baja el panel, que aguanta que le quiten la corriente de golpe, que avisa si el sistema está mal grabado y
que se conecta a una red de cable, pide dirección, se pone en hora, abre una emisora y conserva los ajustes, y que sin el chip del wifi el reloj sigue. También revisa que `cache` esté bien formateada.

Usa el núcleo de Alpine, no el del reloj. **No dice nada del wifi, el altavoz, el brillo ni la fluidez**: eso solo lo dice el reloj.

`tests/sistema/prueba_actualizar.py` lo actualiza por red desde el PC: descarta una versión que no funciona y se queda con una buena,
también después de quitarle la corriente.

Las piezas de Alpine están apuntadas con su versión y su huella en [`piezas.txt`](../tools/sistema/piezas.txt).
