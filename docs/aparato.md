# Cómo es el reloj por dentro

[English](aparato.en.md)

Lo que se ha averiguado del X04G leyendo su [copia de seguridad](copia.md) el 1 de enero de 2027, versión 1.7.5. Cada cosa dice de
dónde sale, porque no es lo mismo leerla que verla funcionar. Aquí no hay datos propios de la unidad ni archivos de Xiaomi.

El registro de arranque de la copia es anterior a la versión 1.7.5: su núcleo es de julio de 2021.

## Piezas

| Qué | Cuál | De dónde sale |
|---|---|---|
| Procesador | MediaTek MT8167, 4 núcleos | Conexión por cable |
| Memoria | 1 GB, y 3,7 GB para guardar | Registro de arranque |
| Pantalla | 480×800 en vertical y girada, controlador JD9161Z | Registro de arranque |
| Táctil | TLSC6x, dos dedos (i2c `0x2e`) | Registro de arranque |
| Sensor de luz y proximidad | EM3071x (i2c `0x24`) | Registro de arranque: el núcleo lo inicia sin errores |
| Micrófono | ES7243, dos micrófonos | Registro de arranque |
| Altavoz | El del procesador, con un amplificador aparte | Descripción del aparato |
| Wifi y Bluetooth | Los del procesador, con firmware cerrado | Archivos del sistema |

El sistema original sirve para ocho pantallas distintas, así que otra unidad puede llevar otra.

## Visto funcionar

Con [la primera prueba](prueba.md), el 1 de enero de 2027, 17 minutos encendido con su cargador y sin reiniciarse:

| Qué | Lo que se ha visto |
|---|---|
| Pantalla | 480×800 en vertical, 32 bits, rojo primero, tres páginas de memoria. Dibujarla entera cuesta entre 9 y 26 ms |
| Táctil | `mtk-tpd`, ejes `ABS_MT_POSITION` hasta 800×480, **ya tumbados**: no hay que girarlos |
| Volumen + | Código 115, en `mtk-kpd` |
| Volumen − y silencio | Códigos 114 y **248** (silenciar el micrófono), en `mtk-pmic-keys` |
| Sensor de luz | 12 o 13 en la habitación, entre 1 y 2 tapado |
| Brillo | Responde |
| Temperatura del procesador | Entre 35 y 39 °C |
| Memoria libre | 927 MB con ese sistema mínimo |

## Arranque

- El cargador (`lk`, `mico_x04g-451d69f-20210619014509-20211214131701`) está **bloqueado**: solo arranca sistemas de Xiaomi.
- `fastboot flashing unlock` no sirve tal cual: el permiso, que se guarda en `frp`, está a cero. La vía conocida es cambiar
  `seccfg` por cable con mtkclient, como hizo [Informatic](https://github.com/Informatic/xiaomi-x04g-research).
- Tiene la orden `fastboot boot`, que **arranca un sistema desde la memoria sin instalarlo**. Hace falta desbloquearlo antes.
- El núcleo original es de 32 bits. El cargador acepta también los de 64: lo decide `bootopt` en la imagen de arranque.
- Con los dos botones de volumen pulsados al encender entra en la recuperación («No command»). Según Informatic, su menú sale con
  silencio y volumen +, no siempre a la primera, y desde ahí se llega a `fastboot`.
- En cada arranque normal, Android comprueba su recuperación y la repone si ha cambiado (`flash_recovery`).

Es la misma versión del cargador que estudió [adamk324](https://github.com/adamk324/X04G_LINUX). Allí, `fastboot boot` arrancó en
un reloj de verdad un programa mínimo propio, tanto de 32 como de 64 bits.

## Por qué va lento

El núcleo y las aplicaciones van en 1 GB de memoria, con la pantalla de Google Assistant (130 MB), otro navegador web entero
(55 MB) y servicios de teléfono móvil que un reloj no usa. Es una explicación razonable, no una medición.

## Por qué se apaga

**No se sabe.** El volcado de fallos del núcleo está vacío y los registros del día a día están cifrados con una clave que no sale
del reloj. Lo que sí se ha visto:

- Xiaomi lo apaga si el procesador llega a **100 °C**, y lo reinicia a 117 °C. También hay un límite de 62 °C para la batería, que
  este reloj no tiene; su temperatura parece fija en 25 °C.
- No lleva batería: cualquier bajón de corriente lo apaga. En tres puertos USB de un PC se reiniciaba al encenderse, y con su cargador no.

El motivo del último arranque se puede leer desde un sistema propio (`androidboot.bootreason`). Lo apunta [la primera prueba](prueba.md).
