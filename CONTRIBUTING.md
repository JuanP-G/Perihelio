# Cómo colaborar

[English](CONTRIBUTING.en.md)

Gracias por mirar el proyecto. Aquí está lo que hace falta para cambiar algo sin romper el reloj de nadie.

## Preparar el PC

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

## Antes de enviar un cambio

1. Lanza `dotnet test`. Las pruebas guardan capturas de cada pantalla: si cambias la interfaz, míralas.
2. Si tocas `tools/copia` o `tools/prueba`, lanza también `python tests/copia/prueba_copia.py` y `python tests/prueba/prueba_grabar.py`.
3. Si tocas lo que arranca en el reloj, lanza `python tests/sistema/prueba_arranque.py`. Necesita QEMU y la copia de un reloj; si no la tienes, dilo en la propuesta.
4. Cambia la documentación a la vez que el código, en español y en inglés. Si cambia cómo funciona algo, también el manual.

GitHub repite las del PC con cada cambio, en un procesador ARM.

## Normas

- **La interfaz, los comentarios y los commits van en español.** Las propuestas y los avisos pueden ir también en inglés.
- **Ligero ante todo.** Una biblioteca nueva o una animación que no para tiene que merecer lo que cuesta.
- **Las reglas van en `Core`, sin pantalla**, y cada una con su prueba. Lo que es del aparato va en `Device`, detrás de una interfaz.
- **Nada que escriba en el reloj fuera de las zonas permitidas.** Están en `WRITABLE`, en `tools/prueba/grabar.py`.
- **Di hasta dónde lo has probado**: en el PC, en el reloj imitado o en uno de verdad.
- **No subas nunca** copias del reloj, archivos de Xiaomi, números de serie, direcciones de red ni claves.

## Rendimiento

El reloj no tiene gráfica utilizable: cada punto lo dibuja el procesador. Por eso el fondo se mueve con los mínimos fotogramas (de 10 a 20 por segundo, y ninguno si está despejado, a
oscuras, bajo el panel o en otra página). Las pruebas dejan en `capturas/coste.txt` lo que cuesta cada cielo en el PC. Eso
**no** demuestra que vaya fluido en el reloj: hay que medirlo allí y, si hace falta, bajar los fotogramas en
`SkyView.FramesPerSecond`.

Las animaciones de la interfaz (páginas, pestañas, botones e iconos) duran décimas de segundo y ninguna se repite,
así que en reposo no cuestan nada. Están en `Transitions.axaml` y `Touch/Motion.cs`; lo que tarda cada fotograma en
el PC queda en `capturas/coste-movimientos.txt`. Si en el reloj van a tirones, hay que quitar o acortar algunas.

## El manual

Está en `docs/manual`, en LaTeX. Para compilarlo hace falta MiKTeX o TeX Live. Desde esa carpeta, tres veces para que cuadre el índice:

```powershell
pdflatex perihelio-manual.tex
```

Al cambiarlo, sube también el PDF, y apunta la edición en la tabla «Cambios del documento».
