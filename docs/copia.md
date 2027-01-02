# Copia de seguridad del reloj

[English](copia.en.md)

Todo lo de esta página **solo lee**: no cambia nada en el reloj. Es lo que permite volver atrás, porque Xiaomi no ofrece
ninguna descarga del sistema del X04G. Además, guarda datos que solo tiene tu unidad (las direcciones del wifi y del
Bluetooth y su calibración).

> Lo hace un asistente, `tools/copia/copia.py`. **Ha copiado entero un X04G de verdad** el 1 de enero de 2027, con las dos
> lecturas iguales. Devolver esa copia al reloj no se ha probado. Los pasos y la versión de mtkclient son los que
> [chchaoo](https://github.com/chchaoo/lx04-flashing-guide) usó en Windows con un LX04, el mismo aparato con el sistema chino.
> Si algo no sale como aquí, para y míralo antes de seguir.

## Qué hace falta

- Un PC con Windows 10 u 11 de 64 bits, 10 GB libres, [Python](https://www.python.org/) 3.12 y [Git](https://git-scm.com/).
- Un cable USB a micro-USB **de datos**. Muchos solo cargan.
- Una tarde: son unos minutos de atención y casi 3 horas de espera.

## Cómo se conecta

El cable va del **micro-USB del reloj**, donde se enchufa su cargador, a un **USB del PC**. El cargador no se usa: el
reloj se alimenta del PC. Mejor un puerto de la parte de atrás, sin regletas USB. No hay que abrir nada.

## 1. Preparar el PC

Una vez, y sin el reloj. Baja [mtkclient](https://github.com/bkerler/mtkclient), el programa que habla con el procesador del
reloj, y lo que necesita: unos 80 MB, siempre las mismas versiones. Queda todo en la carpeta `herramientas`.

```powershell
python tools/copia/copia.py preparar
```

Y el controlador USB, [UsbDk](https://github.com/daynix/UsbDk). Pide permiso de administrador. Reinicia el PC después.

```powershell
winget install --id daynix.UsbDk --exact
```

mtkclient aprovecha un fallo del procesador para poder leerlo, así que un antivirus puede desconfiar de él. Si salta un aviso,
no lo desactives: mira antes qué archivo señala.

## 2. Comprobar el cable

Con el reloj conectado al PC y **sin tocar ningún botón**. Dice si el PC lo ve:

```powershell
python tools/copia/copia.py cable
```

## 3. Hacer la copia

```powershell
python tools/copia/copia.py
```

Va paso a paso y, en cada uno, pide lo mismo:

1. Desenchufa el reloj y espera a que te avise: tarda unos 5 segundos.
2. Mantén pulsado **volumen +** y, sin soltarlo, conéctalo al PC.
3. Suéltalo cuando empiecen a salir mensajes.

| Paso | Tarda |
|---|---|
| Prueba de conexión | Menos de un minuto |
| Arranque, 1 y 2 | Menos de un minuto cada uno |
| La memoria entera | 1 hora y 20 minutos |
| Segunda lectura, para compararla | 1 hora y 20 minutos |

Mientras lee, la pantalla se queda en negro. No muevas el cable ni apagues el PC; de que no se duerma se encarga el
asistente. Si se corta, vuelve a lanzar la misma orden: sigue por donde iba. Cortar una lectura no estropea el reloj, que al
desenchufarlo y enchufarlo arranca como siempre.

Al final compara las dos lecturas. La copia solo vale si termina con **COPIA COMPROBADA**.

Si la prueba de conexión falla, **para ahí** y no pruebes otras órdenes de mtkclient: algunas borran o escriben.

## 4. Guardarla en otro disco

Una sola copia no cuenta. Con un pendrive o un disco externo, cambiando `E:\` por su letra:

```powershell
python tools/copia/copia.py guardar E:\
```

**No la publiques ni la subas a GitHub**: lleva el número de serie, las direcciones de red y software de Xiaomi. La carpeta
`copias/` ya está excluida de Git.

Cuando ya no vayas a conectar más el reloj, el controlador se quita con `winget uninstall --id daynix.UsbDk`.
