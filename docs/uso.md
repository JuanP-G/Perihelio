# Cómo se usa

[English](uso.en.md)

Todo lo que hace el reloj y cómo se maneja. Cómo está hecho por dentro lo cuenta el [manual técnico](manual/perihelio-manual.pdf).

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

## Qué hace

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
  [Actualizaciones](actualizaciones.md).
- Al arrancar se dibuja el logo, y en un par de segundos deja paso a la hora. Si está sonando una alarma, no sale. Lo
  que se vea antes, mientras el aparato carga, es todavía de Xiaomi: esa parte del arranque no se toca.
- Aviso cuando la hora puede estar mal, porque el reloj no tiene batería.

## Antes de fiarse de él como despertador

El reloj no tiene batería. **No lo uses como único despertador.** Si se va la corriente:

- una alarma cuya hora pasa mientras está apagado solo suena al volver si fue hace menos de 10 minutos;
- una pospuesta se olvida si han pasado más de 10 minutos de su hora;
- una de una sola vez se pierde si el corte llega cuando ya estaba sonando.

Mientras la hora está sin comprobar, las alarmas suenan igual, y el reloj lo avisa en la pantalla.
