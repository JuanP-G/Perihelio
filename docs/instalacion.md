# Cómo se instalará

[English](instalacion.en.md)

Es el plan, no una guía para seguir ya. No lleva órdenes a propósito: se escribirán cuando la copia esté
hecha y comprobada.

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

- [ ] El reloj ya no se apaga solo. Un corte a mitad de una escritura puede dejarlo sin arrancar.
- [ ] La [copia](copia.md) está hecha, comprobada y en dos discos.
- [ ] La conexión con volumen + funciona siempre. Es la vía de rescate.

Nunca se tocan el arranque de MediaTek (`preloader`, `lk`, `tee`), la tabla de particiones ni los datos
únicos (`nvram`, `nvdata`, `proinfo`, `persist`).

## Las dos bases posibles

**Linux propio**, la preferida: se elige casi todo lo que lleva.

- A favor: hay un [núcleo adaptado al reloj](https://github.com/lscorcia/linux) que se actualiza a menudo (ramas
  `x04g-*`). Su autor da la pantalla por [probada en este modelo](https://ratatoskr.run/linux-devicetree/2026/05/3546264/t).
- En contra: [otra persona](https://github.com/adamk324/X04G_LINUX) no consiguió que arrancara en noviembre
  de 2026. El sistema original usa un núcleo de 32 bits y eso complica el arranque.
- El wifi y el Bluetooth dependen de un [controlador aparte](https://github.com/lscorcia/linux-mt8167-consys) sin terminar.
- La tarjeta gráfica no está soportada: dibuja el procesador.

**Android original recortado**, el plan B: el sistema que ya trae, con esta interfaz como pantalla principal y
sin lo que sobre.

- A favor: pantalla, wifi y sonido ya funcionan.
- En contra: es Android 10, sin parches, y quedan piezas cerradas de Xiaomi.

En los dos casos siguen siendo cerrados el arranque de MediaTek y el firmware del wifi.

## Orden

1. Copia.
2. Desbloqueo. Puede borrar los ajustes del reloj.
3. Arrancar Linux de forma temporal, sin instalarlo. Al desenchufar vuelve el sistema de Xiaomi.
4. Probar la interfaz allí y medir si va fluida.
5. Elegir la base e instalarla.
