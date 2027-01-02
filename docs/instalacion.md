# Cómo se instalará

[English](instalacion.en.md)

Es el plan, no una guía para seguir ya. Lo único que ya tiene sus órdenes es
[la primera prueba](prueba.md).

## Cable o wifi

| Qué | Cómo | Cuándo |
|---|---|---|
| Copia de seguridad | Cable | Una vez |
| Desbloquear | Cable | Una vez |
| Instalar el sistema | Cable | La primera vez y al cambiar su base |
| Actualizar la interfaz | Wifi | Las demás veces |
| Rescatarlo si no arranca | Cable | Ojalá nunca |

El cable es el micro-USB de siempre y el reloj no se abre. El wifi no sirve para la primera vez porque el
sistema de Xiaomi no deja instalar nada. Tampoco sirve para rescatarlo, porque hace falta que el sistema
arranque.

La actualización por wifi solo acepta versiones [firmadas](actualizaciones.md), y es el reloj el que las busca: no deja
ningún acceso abierto en la red de casa. Está hecha para Linux. Con el plan B, Android, habría que escribir otra forma
de instalar.

## Antes de escribir nada en el reloj

- [ ] El reloj ya no se apaga solo. Un corte a mitad de una escritura puede dejarlo sin arrancar. Para la prueba basta con que
      aguante conectado al PC con volumen +, donde la copia se leyó casi 3 horas sin cortes.
- [ ] La [copia](copia.md) está hecha, comprobada y en dos discos.
- [ ] La conexión con volumen + funciona siempre. Es la vía de rescate.

Nunca se tocan el arranque de MediaTek (`preloader`, `lk`, `tee`), la tabla de particiones ni los datos
únicos (`nvram`, `nvdata`, `proinfo`, `persist`).

## Las tres bases posibles

Lo que se sabe del aparato está en [Cómo es el reloj por dentro](aparato.md).

**Linux propio con el núcleo original**, por donde se empieza: el núcleo de Xiaomi con sus controladores, y encima solo lo
nuestro, sin Android.

- A favor: ese núcleo ya maneja la pantalla, el táctil, el sonido, el sensor y el wifi de este reloj.
- En contra: es de 32 bits, de 2021 y sin parches. El wifi necesita además dos programas cerrados de MediaTek
  (`wmt_loader` y `wmt_launcher`), que usan librerías de Android.
- Le faltan cosas habituales: `/dev` hay que llenarlo a mano (sin `DEVTMPFS`), no sirve para `systemd` (sin `FHANDLE` ni
  `NAMESPACES`) y solo deja usar la red a root y a los grupos de Android.
- Hay que adaptar el [programa](programa.md): compilarlo para 32 bits, y leer de otro sitio el sensor de luz, el brillo y el
  tamaño de la pantalla, porque MediaTek no usa los habituales de Linux.
- Sin probar: **no consta que nadie haya arrancado en este reloj un sistema propio sobre ese núcleo**. Cuando adamk324 cargó el
  arranque original con `fastboot boot`, el reloj se reinició a los 6,5 segundos.

**Linux propio con un núcleo moderno**, la meta. La interfaz es la misma; cambia la parte que habla con las piezas, que ya está
escrita para este.

- A favor: hay un [núcleo adaptado al reloj](https://github.com/lscorcia/linux) que se actualiza a menudo (ramas
  `x04g-*`). Su autor da la pantalla por [probada en este modelo](https://ratatoskr.run/linux-devicetree/2026/05/3546264/t).
- En contra: a [otra persona](https://github.com/adamk324/X04G_LINUX) se le quedó colgado a mitad del arranque en noviembre
  de 2026.
- El wifi y el Bluetooth dependen de un [controlador aparte](https://github.com/lscorcia/linux-mt8167-consys) sin terminar.
- La tarjeta gráfica no está soportada: dibuja el procesador.

**Android original recortado**, el plan B: el sistema que ya trae, con esta interfaz como pantalla principal y
sin lo que sobre.

- A favor: pantalla, wifi y sonido ya funcionan.
- En contra: es Android 10, sin parches, y quedan piezas cerradas de Xiaomi.

En los tres casos siguen siendo cerrados el arranque de MediaTek y el firmware del wifi.

## Cómo se vuelve atrás

| Qué se hizo | Qué escribe | Cómo se deshace |
|---|---|---|
| Desbloquear | `seccfg`, 256 KB | Escribir el de la copia y volver a leerlo para compararlo |
| Poner la prueba | La recuperación, 16 MB | Lo mismo. Xiaomi también la repone al arrancar |
| Poner Perihelio de ensayo | La recuperación y el principio de `cache` | Lo mismo, con lo que había en `cache` justo antes |
| Instalar | Lo que se decida entonces | Escribir esas mismas particiones de la copia |

Se hace por cable con volumen +, aunque el sistema no arranque. mtkclient termina sin error incluso cuando falla, así que una
escritura solo vale después de leerla otra vez. **Devolver la copia todavía no se ha probado.**

Si Android borra sus datos tras desbloquear, eso es aparte. El último borrado de un X04G tardó cinco minutos y medio, y no
hay que desenchufarlo mientras.

## Orden

1. Copia.
2. [Ensayo de escritura](prueba.md): poner y quitar una marca en un hueco vacío.
3. Desbloqueo. Solo cambia `seccfg`, pero Android puede pedir que se borren sus datos.
4. La prueba en la zona de recuperación, para ver qué piezas responden. Otra versión buscará por qué se apaga.
5. [Perihelio completo](sistema.md) en la recuperación y en `cache`, para medir si va fluido y averiguar cómo encender el wifi y el
   altavoz.
6. Elegir la base e instalarla.

El plan era arrancar desde la memoria con `fastboot boot`, sin escribir nada. En este reloj no sirve: hace falta tenerlo conectado
al PC, y con la corriente de los USB probados se reinicia al encenderse.
