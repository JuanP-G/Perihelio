<img src="docs/logo.svg" alt="" width="96">

# Perihelio

[English](README.en.md)

**Perihelio** es un sistema propio para un Xiaomi Mi Smart Clock (modelo X04G): una interfaz hecha desde cero que primero
funciona en el PC y después irá al reloj.

El perihelio es el punto en el que la Tierra pasa más cerca del Sol, a primeros de enero. Este reloj mide eso mismo: el
tiempo que pasa y el que hace. Es también lo que dibuja el logo al encenderse: la Tierra da una vuelta y se queda ahí.

## Probarlo en el PC

Hace falta el SDK de .NET 10 y, para la radio, el programa `ffmpeg` instalado.

```powershell
dotnet run --project src/Perihelio.Desktop
```

Se abre el reloj en una ventana con unos mandos al lado para simular la luz de la habitación (o un sensor que
no funciona), los tres botones, el paso del tiempo, una hora sin comprobar, una actualización completa y cada tipo de
cielo. **Suena de verdad** por los altavoces del PC: la radio y también la alarma. El ratón hace de dedo.
Las alarmas, la ciudad y los ajustes se guardan en `%LOCALAPPDATA%\Perihelio`.

Para ver una actualización: elige qué va a pasar en «Actualizaciones», pulsa «Abrir su pantalla» y luego «Buscar» e
«Instalar». Con «Ir a las 3 de la madrugada» lo hace todo sola y se reinicia. Usa el mismo código que usará el reloj,
con un GitHub de mentira y en una carpeta temporal.

## Gestos

| Dónde | Gesto | Qué hace |
|---|---|---|
| La hora | hacia abajo | Baja el panel: brillo, volumen, radio, noche, alarmas y ajustes |
| Otra página | hacia abajo desde el borde de arriba | Lo mismo |
| El panel | hacia arriba | Lo cierra |
| La hora | hacia la izquierda | Radio |
| La hora | hacia la derecha | Alarmas |
| Radio y las demás páginas | hacia la derecha | Vuelve (en Alarmas, hacia la izquierda) |

Al minuto sin tocar nada vuelve a la hora.

## Qué hace ya

- Hora, fecha y próxima alarma. Los tamaños, los colores y el movimiento de «Parcialmente soleado» están medidos
  en una foto y un vídeo del reloj original; los demás cielos siguen el mismo estilo.
- El tiempo de la ciudad que se elija en una lista de 52. Tocando los grados salen las próximas 16 horas y 7 días. Lo da
  [open-meteo.com](https://open-meteo.com), gratis para uso personal y sin cuenta. Solo recibe las coordenadas
  del centro de esa ciudad.
- Fondo según el tiempo, de día y de noche: sol, nubes, niebla, llovizna, lluvia, nieve y tormenta.
  De noche, rojo sobre negro y quieto.
- Brillo según la luz de la habitación, o a mano. Con el automático puesto, mover la barra lo deja un poco más alto o más bajo
  y sigue ajustándose solo. Un cambio de luz cuenta si dura 4 segundos: una mano o unos faros no lo mueven.
  A mano se recuerdan dos niveles, el de día y el de noche. De noche nunca pasa del 20 %, o de lo que se elija
  en Ajustes, y la barra llena es ese máximo. La noche va
  por horas: de 23:00 a 7:00 si no se cambian. Desde la segunda acaba en cuanto haya luz, y a oscuras sigue hasta cinco horas más.
- Radio: más de 900 emisoras españolas por estilos y por comunidad autónoma, con buscador, favoritas y
  «Apagar más tarde» para dormirse con ella puesta (de 15 minutos a 2 horas). La lista está en
  `src/Perihelio.Core/Radio/emisoras.txt`, una por línea. Sale del directorio público
  [radio-browser.info](https://www.radio-browser.info) y de cada una se comprobó que emite sonido. El reloj se conecta
  directamente con la emisora, sin pasar por el directorio. Las direcciones cambian sin avisar, así que alguna dejará
  de ir. Algunas ponen un anuncio al conectar.
- Alarmas de una vez o por días, que se pueden posponer 9 minutos. También con los botones: volumen
  pospone, silencio para. Cada una suena con uno de los siete tonos o con una emisora; si la radio no va, suena el tono.
  Los tonos se generan en el propio reloj, así que no necesitan internet, y van subiendo. Se pueden probar con la radio puesta, que se calla un momento. Tiene su propio volumen, que no
  baja del 20 %, y corta la radio.
- Los botones, si no suena ninguna alarma: el volumen es el volumen, y silencio para la radio.
- Ajustes: pantalla, wifi, volumen de la alarma, ciudad, actualizaciones y qué sale a internet.
- Actualizaciones por wifi: mira en este repositorio si hay una versión nueva, comprueba la firma, la instala de
  madrugada y vuelve a la anterior si no arranca. Cómo funciona y cómo se publica una:
  [Actualizaciones](docs/actualizaciones.md).
- Al arrancar se dibuja el logo, y en un par de segundos deja paso a la hora. Si está sonando una alarma, no sale. Lo
  que se vea antes, mientras el aparato carga, es todavía de Xiaomi: esa parte del arranque no se toca.
- Aviso cuando la hora puede estar mal, porque el reloj no tiene batería.

## Qué falta antes de fiarse de él como despertador

- Aguantar un corte de luz, que en un reloj sin batería es lo normal. Hoy, si se va la corriente:
  - una alarma cuya hora pasa mientras está apagado solo suena al volver si fue hace menos de 10 minutos;
  - una pospuesta se olvida si han pasado más de 10 minutos de su hora;
  - una de una sola vez se pierde si el corte llega cuando ya estaba sonando.
- Decidir qué hace una alarma cuando la hora está sin comprobar. Hoy suena igual.

## Qué falta en lo demás

- **Arrancar siempre Perihelio**, también al volver la luz. Ya está en el [sistema](docs/sistema.md) y funciona en un reloj imitado;
  falta estrenarlo en el de verdad.
- **Un calendario** del mes y, más adelante, con las citas de Google Calendar.

## Cómo está organizado

| Carpeta | Qué hay |
|---|---|
| `src/Perihelio.Core` | Alarmas, tiempo, radio, sonido, ajustes, luz, actualizaciones y la lista de lo que se le pide al aparato (`IClockHardware`, `ISpeaker`). Sin pantalla. |
| `src/Perihelio.UI` | La interfaz: una vista por página en `Views`, los gestos en `Touch` y las medidas comunes en `Theme.axaml`. No sabe si está en un PC o en el reloj. |
| `src/Perihelio.Desktop` | El simulador para el PC. |
| `src/Perihelio.Device` | El [programa del reloj](docs/programa.md), para Linux. |
| `tools/Perihelio.Publish` | Prepara y firma las versiones. |
| `tools/copia` | El asistente de la [copia de seguridad](docs/copia.md) del reloj, para Windows. |
| `tools/prueba` | Monta la [primera prueba](docs/prueba.md), y graba en el reloj tanto la prueba como el sistema. |
| `tools/sistema` | Monta el [sistema del reloj](docs/sistema.md): núcleo original, Linux mínimo y Perihelio. |
| `dispositivo` | Lo que arranca en el reloj antes que Perihelio, el programa de la primera prueba y el guion que vuelve atrás si una versión falla. |
| `actualizacion` | El archivo firmado que miran los relojes. Aparece al preparar la primera versión. |
| `tests/Perihelio.Tests` | Pruebas. También guardan capturas de cada pantalla en `bin/Debug/net10.0/capturas`. |
| `tests/sistema` | Arranca el sistema completo en un ARM imitado con QEMU. |
| `tests/linux` | Arranca el programa del reloj en un Linux cualquiera, con el aparato imitado. |

La interfaz del reloj está solo en español, para que ocupe lo menos posible. La documentación también está en inglés.

```powershell
dotnet test
```

En Windows, las pruebas del arranque usan el `sh` que trae Git.

## Hacer tu propia versión

Puedes hacer un fork y cambiar lo que quieras: la licencia es [MIT](LICENSE). Antes de instalarlo en un reloj,
**cambia de dónde se actualiza**. Si no, tu reloj se bajará la versión de este repositorio y borrará tus cambios.
Son dos cosas:

1. En `Directory.Build.props`, pon tu repositorio en `UpdateRepository`.
2. En `src/Perihelio.Core/Updates/claves.txt`, borra las claves que haya y crea la tuya, como explica
   [Actualizaciones](docs/actualizaciones.md).

## El aparato

| | |
|---|---|
| Procesador | MediaTek MT8167, 4 núcleos Cortex-A35 a 1,5 GHz |
| Memoria | 1 GB de RAM, 4 GB de almacenamiento |
| Pantalla | 4", 800×480, táctil |
| Sonido | un altavoz, dos micrófonos |
| Conexión | wifi de 2,4 GHz, Bluetooth 5.0, micro-USB (corriente y datos) |
| Sensores y botones | luz y proximidad; volumen +, volumen − y silencio |
| Batería | no tiene: sin corriente pierde la hora |

Por eso el fondo se mueve con los mínimos fotogramas (de 10 a 20 por segundo, y ninguno si está despejado, a
oscuras, bajo el panel o en otra página). Las pruebas dejan en `capturas/coste.txt` lo que cuesta cada cielo en el PC. Eso
**no** demuestra que vaya fluido en el reloj: hay que medirlo allí y, si hace falta, bajar los fotogramas en
`SkyView.FramesPerSecond`.

Las animaciones de la interfaz (páginas, pestañas, botones e iconos) duran décimas de segundo y ninguna se repite,
así que en reposo no cuestan nada. Están en `Transitions.axaml` y `Touch/Motion.cs`; lo que tarda cada fotograma en
el PC queda en `capturas/coste-movimientos.txt`. Si en el reloj van a tirones, hay que quitar o acortar algunas.

## Siguientes pasos

1. [Copia de seguridad del reloj](docs/copia.md), que solo lee.
2. [Cómo es por dentro](docs/aparato.md): piezas, arranque y lo que queda por saber.
3. [La primera prueba](docs/prueba.md), que ya funcionó en el reloj.
4. [Perihelio en el reloj](docs/sistema.md), que ya funciona en pruebas.
5. [Cómo se instalará](docs/instalacion.md): por cable la primera vez, por wifi después.

Este proyecto no tiene relación con Xiaomi.
