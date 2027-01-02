<p align="center"><img src="docs/logo.svg" alt="" width="96"></p>

<h1 align="center">Perihelio</h1>

<p align="center">Un sistema propio y ligero para el Xiaomi Mi Smart Clock: hora, tiempo, alarmas y radio.</p>

<p align="center">
  <a href="https://github.com/JuanP-G/Perihelio/actions/workflows/pruebas.yml"><img src="https://github.com/JuanP-G/Perihelio/actions/workflows/pruebas.yml/badge.svg?branch=main" alt="Pruebas"></a>
  <a href="https://github.com/JuanP-G/Perihelio/releases/latest"><img src="https://img.shields.io/github/v/release/JuanP-G/Perihelio?label=versi%C3%B3n" alt="Última versión"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/JuanP-G/Perihelio?label=licencia" alt="Licencia MIT"></a>
</p>

<p align="center"><a href="README.en.md">English</a> · <a href="docs/manual/perihelio-manual.pdf"><b>Manual técnico (PDF)</b></a> · <a href="docs/uso.md">Cómo se usa</a> · <a href="CONTRIBUTING.md">Colaborar</a></p>

![La pantalla principal: las 10:09, 12 grados y una alarma a las 7:30](docs/manual/img/hora.png)

Perihelio sustituye el Android del reloj (modelo **X04G**) por un Linux mínimo y una interfaz hecha desde cero. Sin cuentas, sin
asistente y sin usar los micrófonos.

El perihelio es el punto en el que la Tierra pasa más cerca del Sol, a primeros de enero. Este reloj mide eso mismo: el
tiempo que pasa y el que hace.

| | |
|---|---|
| ![El panel con el brillo, el volumen y los accesos](docs/manual/img/panel.png) | ![La radio, con la lista de emisoras](docs/manual/img/radio.png) |
| ![El tiempo por horas](docs/manual/img/tiempo.png) | ![La hora en rojo sobre negro](docs/manual/img/a-oscuras.png) |

## Qué hace

- **Hora y tiempo**, con un cielo que cambia según el que haga en tu ciudad.
- **Radio**: más de 900 emisoras españolas, con favoritas, buscador y apagado para dormirse.
- **Alarmas** de una vez o por días, con siete tonos o con una emisora.
- **Brillo automático** y una noche en rojo que termina cuando te levantas.
- **Se actualiza solo por wifi**, con versiones firmadas, y vuelve atrás si una falla.
- **Aguanta los cortes de luz**: el sistema trabaja en la memoria y no se queda a medias.

El detalle está en [Cómo se usa](docs/uso.md).

## Estado

Funciona en un reloj de verdad: pantalla, táctil, wifi, radio, alarmas y actualizaciones. El arranque automático al volver la luz está
probado en un reloj imitado y le falta estrenarse en el de verdad.

> **No lo uses como único despertador.** El reloj no tiene batería: sin corriente no suena.

Lo siguiente es un calendario del mes y, más adelante, las citas de Google Calendar. La lista entera está en el manual.

## Probarlo en el PC

No hace falta tener el reloj. Con el SDK de .NET 10 y, para la radio, `ffmpeg`:

```powershell
dotnet run --project src/Perihelio.Desktop
```

Se abre el reloj en una ventana, con mandos para simular la luz, los botones, el tiempo y una actualización. Suena por los altavoces.

## Ponerlo en un reloj

Se graba por cable la primera vez y no hay que abrirlo. **Puede dejar el reloj sin arrancar**, así que los pasos van en orden y el
primero es la copia:

1. [Copia de seguridad del reloj](docs/copia.md), que solo lee.
2. [La primera prueba](docs/prueba.md), con el ensayo y el desbloqueo.
3. [Perihelio en el reloj](docs/sistema.md).

No hay imágenes listas para descargar: llevan el núcleo de Xiaomi, y cada una se monta con la copia de su reloj.

## Documentación

| Documento | Para qué |
|---|---|
| [**Manual técnico**](docs/manual/perihelio-manual.pdf) | Todo el sistema explicado: arranque, datos, programa, seguridad, pruebas y decisiones |
| [Cómo se usa](docs/uso.md) | Gestos y funciones |
| [Cómo es el reloj por dentro](docs/aparato.md) | Las piezas y lo que se ha medido |
| [El sistema](docs/sistema.md) y [el programa](docs/programa.md) | Qué lleva cada zona y de dónde sale cada dato |
| [Cómo se instala](docs/instalacion.md) | Las opciones que había y cómo se vuelve atrás |
| [Actualizaciones](docs/actualizaciones.md) | Cómo funcionan, la firma y cómo publicar una |
| [Novedades](NOVEDADES.md) | Qué trae cada versión |
| [Seguridad](SECURITY.md) y [licencias](docs/licencias.md) | Cómo avisar de un fallo y de quién es cada pieza |

## Hacer tu propia versión

Puedes hacer un fork y cambiar lo que quieras: la licencia es [MIT](LICENSE). Antes de instalarlo en un reloj,
**cambia de dónde se actualiza**. Si no, tu reloj se bajará la versión de este repositorio y borrará tus cambios.
Son dos cosas:

1. En `Directory.Build.props`, pon tu repositorio en `UpdateRepository`.
2. En `src/Perihelio.Core/Updates/claves.txt`, borra las claves que haya y crea la tuya, como explica
   [Actualizaciones](docs/actualizaciones.md).

## Licencia

El código es [MIT](LICENSE). Lo que usa conserva [la suya](docs/licencias.md). Este proyecto no tiene relación con Xiaomi.
