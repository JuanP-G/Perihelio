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
- El tiempo de la ciudad que se elija en una lista de 52, tocando los grados. Lo da
  [open-meteo.com](https://open-meteo.com), gratis para uso personal y sin cuenta. Solo recibe las coordenadas
  del centro de esa ciudad.
- Fondo según el tiempo, de día y de noche: sol, nubes, niebla, llovizna, lluvia, nieve y tormenta.
  Con la habitación a oscuras, rojo sobre negro y quieto.
- Brillo según la luz de la habitación, o a mano: mover la barra quita el automático.
  A mano se recuerdan dos niveles, el de día y el de noche. De noche nunca pasa del 20 %, o de lo que se elija
  en Ajustes, y la barra llena es ese máximo. El color rojo entra cuando
  la habitación está a oscuras y, si el sensor de luz no responde, de 23:00 a 7:00.
- Radio: más de 900 emisoras españolas por estilos y por comunidad autónoma, con buscador, favoritas y
  «Apagar más tarde» para dormirse con ella puesta (de 15 minutos a 2 horas). La lista está en
  `src/Perihelio.Core/Radio/emisoras.txt`, una por línea. Sale del directorio público
  [radio-browser.info](https://www.radio-browser.info) y de cada una se comprobó que emite sonido. El reloj se conecta
  directamente con la emisora, sin pasar por el directorio. Las direcciones cambian sin avisar, así que alguna dejará
  de ir. Algunas ponen un anuncio al conectar.
- Alarmas de una vez o por días, que se pueden posponer 9 minutos. También con los botones: volumen
  pospone, silencio para. El sonido se genera en el propio reloj, así que no necesita internet, y va subiendo.
  Tiene su propio volumen, que no baja del 20 %, y corta la radio.
- Los botones, si no suena ninguna alarma: el volumen es el volumen, y silencio para la radio.
- Ajustes: pantalla, volumen de la alarma, ciudad, actualizaciones y qué sale a internet.
- Actualizaciones por wifi: mira en este repositorio si hay una versión nueva, comprueba la firma, la instala de
  madrugada y vuelve a la anterior si no arranca. Cómo funciona y cómo se publica una:
  [Actualizaciones](docs/actualizaciones.md).
- Al arrancar se dibuja el logo, y en un par de segundos deja paso a la hora. Si está sonando una alarma, no sale. Lo
  que se vea antes, mientras el aparato carga, es todavía de Xiaomi: esa parte del arranque no se toca.
- Aviso cuando la hora puede estar mal, porque el reloj no tiene batería.

## Qué falta antes de fiarse de él como despertador

- Aguantar un corte de luz, que en un reloj sin batería es lo normal. Hoy, si se va la corriente:
  - una alarma cuya hora pasa mientras está apagado no suena al volver;
  - una pospuesta se olvida;
  - una de una sola vez se pierde si el corte llega cuando ya estaba sonando.
- Decidir qué hace una alarma cuando la hora está sin comprobar. Hoy suena igual.

## Qué falta en lo demás

- **El programa del reloj.** Hoy solo existe el simulador. Falta el que arranca en el aparato y, con él, la primera
  versión que se pueda publicar.
- **Wifi.** Los ajustes solo enseñan a qué red está conectado. Para cambiarla falta que el teclado del buscador tenga minúsculas y símbolos.
- **El sensor de luz.** Este modelo lo lleva (un EM30719), pero hasta leerlo en el reloj no se sabe si funciona.
- **El sonido en el reloj.** Hay que escribir su `ISpeaker` y ver si tiene `ffmpeg` o hace falta incluirlo.

## Cómo está organizado

| Carpeta | Qué hay |
|---|---|
| `src/Perihelio.Core` | Alarmas, tiempo, radio, sonido, ajustes, luz, actualizaciones y la lista de lo que se le pide al aparato (`IClockHardware`, `ISpeaker`). Sin pantalla. |
| `src/Perihelio.UI` | La interfaz: una vista por página en `Views`, los gestos en `Touch` y las medidas comunes en `Theme.axaml`. No sabe si está en un PC o en el reloj. |
| `src/Perihelio.Desktop` | El simulador para el PC. |
| `tools/Perihelio.Publish` | Prepara y firma las versiones. |
| `dispositivo` | El guion que arranca el reloj y vuelve atrás si una versión falla. |
| `actualizacion` | El archivo firmado que miran los relojes. Aparece al preparar la primera versión. |
| `tests/Perihelio.Tests` | Pruebas. También guardan capturas de cada pantalla en `bin/Debug/net10.0/capturas`. |

La interfaz del reloj está solo en español, para que ocupe lo menos posible. La documentación también está en inglés.

Para llevarlo al reloj hay que escribir lo que se le pide al aparato (`IClockHardware` e `ISpeaker`) y otro programa
de arranque; la interfaz no cambia.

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
2. [Cómo se instalará](docs/instalacion.md): por cable la primera vez, por wifi después.

Este proyecto no tiene relación con Xiaomi.
