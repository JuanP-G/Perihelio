# La primera prueba en el reloj

[English](prueba.en.md)

Un sistema propio muy pequeño para ver qué piezas del reloj responden antes de llevar Perihelio. Es el núcleo original de Xiaomi
y un solo programa encima, [`dispositivo/prueba.c`](../dispositivo/prueba.c), de 345 KB.

> **Funciona en un X04G de verdad**, el 1 de enero de 2027: pantalla, táctil, botones, sensor de luz y registro. Aquella versión
> giraba los toques de más y no conocía el botón de silencio. La versión 2 lo corrige y todavía solo se ha ejecutado en un reloj
> imitado en el PC. [Lo que se midió](aparato.md#visto-funcionar).

## Qué hace

- Enseña la pantalla, tres colores, la temperatura, el sensor de luz y el motivo del último arranque.
- Marca dónde se toca y qué botón se pulsa. Volumen + cambia la forma de dibujar y volumen −, el brillo.
- Apunta todo eso cada 10 segundos.

Va en la **zona de recuperación**, la que enseña «Sin comandos». El sistema de Xiaomi no se toca: al enchufar el reloj sin
pulsar nada, arranca como siempre. Lo que apunta se guarda en un hueco de esa misma zona.

**Si Xiaomi arranca, pone otra vez su recuperación** y borra la prueba y lo apuntado. Viene bien para volver atrás, pero hay que
sacar el registro antes.

Por eso mismo, **esta prueba no sirve para cazar los apagones**: si el reloj se reinicia solo, arranca Xiaomi y se pierde lo
apuntado. Solo queda si se apaga del todo. Para eso hará falta otra versión.

## Qué hace falta

- La [copia](copia.md) hecha, comprobada y en dos discos.
- El reloj conectado al PC como en la copia, con volumen +, y su cargador para encenderlo.
- Para montar la imagen: el NDK de Android, Pillow (`pip install pillow`) y haber lanzado antes `dotnet build`.

## Los pasos

Las órdenes van desde la carpeta del proyecto. El asistente dice cuándo conectar y pide escribir `SI` antes de cada cambio.

| Paso | Orden | Qué escribe | Conexiones |
|---|---|---|---|
| Montar la imagen | `python tools\prueba\montar.py` | Nada: es en el PC | 0 |
| Mirar cómo está | `python tools\prueba\grabar.py estado` | Nada | 1 |
| 1. Ensayo | `python tools\prueba\grabar.py ensayo` | Una marca en un hueco vacío de la recuperación, y la quita | 5 |
| 2. Desbloquear | `python tools\prueba\grabar.py desbloquear` | `seccfg` | 3 |
| 3. Arrancar Xiaomi | Con su cargador, hasta ver la hora | Lo que haga Android | 0 |
| 4. Poner la prueba | `python tools\prueba\grabar.py prueba` | La recuperación | 3 |
| 5. Encenderla | Volumen + y volumen − pulsados al enchufar el cargador | Solo sus apuntes | 0 |
| 6. Sacar lo apuntado | `python tools\prueba\grabar.py registro` | Nada | 1 |
| Reponer la recuperación | `python tools\prueba\grabar.py reponer` | La recuperación original, sin volver a bloquear | 3 |
| Volver atrás | `python tools\prueba\grabar.py deshacer` | La recuperación y `seccfg` originales | Hasta 5 |

- **El ensayo va primero** porque demuestra que se sabe escribir en el reloj. Al acabar, queda igual que estaba.
- **El paso 3 no se salta.** Al desbloquear, Android puede pedir que se borren sus datos, y eso lo hace su recuperación, que tiene
  que seguir puesta. Después hay que configurar el reloj otra vez.
- Con el reloj desbloqueado, lo normal es que salga un aviso unos segundos en cada arranque.
- Tras el paso 5, el reloj va **directo al PC con volumen +**. Si da la hora, lo apuntado se ha perdido.
- Lo que se saca del núcleo lleva el número de serie. Se queda en `copias/prueba`, que no se sube.

## Si Android pide borrar sus datos

Tras el desbloqueo puede salir una pantalla con «Can't load Android system. Your data may be corrupt» y dos opciones, «Try again» y
«Factory data reset». Los textos son los que lleva la recuperación de este reloj; no se ha visto en la pantalla.

1. **Esta vez sí hay que borrar.** Es la única, y solo en el paso 3.
2. La propia pantalla dice qué botón mueve la selección y cuál acepta. Elige «Factory data reset».
3. Confirma cuando pregunte «Wipe all user data?».
4. No lo desenchufes: el último borrado tardó cinco minutos y medio. Acaba cuando pide configurar el reloj.

Si se queda en el logo más de diez minutos sin preguntar nada, desenchúfalo, conéctalo al PC con volumen + y lanza `deshacer`.

## Lo que impide el asistente

- Para esto solo escribe en `recovery` y `seccfg`; para [Perihelio](sistema.md), también en `boot` y `cache`. No hay forma de pedirle otra zona.
- Antes mira cómo está el reloj, y para si no coincide con la copia o si Android tiene algo pendiente.
- Después vuelve a leer lo escrito en otra conexión, porque mtkclient termina sin error aunque falle.
- Si el USB se corta al conectar o mientras escribe, lo dice y repite ese paso entero. Pasa de vez en cuando.
- No acepta una imagen si cambia algo más que el programa: el núcleo y las firmas son los de ese reloj.

Una escritura cortada a mitad deja mal esa zona, pero no impide conectar con volumen + y lanzar `reponer` o `deshacer`.

## Cómo está probado

`tests/prueba/prueba_sistema.py` ejecuta el programa ARM sacado de la imagen en un reloj imitado: pantalla, táctil, botones y
particiones. Necesita la copia, así que solo funciona en el PC de quien la tiene. `tests/prueba/prueba_grabar.py` prueba el
asistente con un reloj de mentira que falla al escribir, a medias y al releer.
