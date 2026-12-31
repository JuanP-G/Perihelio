# Copia de seguridad del reloj

[English](copia.en.md)

Todo lo de esta página **solo lee**: no cambia nada en el reloj. Es lo que permite volver atrás, porque no hay
ninguna descarga oficial del sistema del X04G. Además, guarda datos que solo tiene tu unidad (las direcciones
del wifi y del Bluetooth y su calibración).

> Estos pasos salen de las guías de [octathorp](https://github.com/octathorp/x04g_tools/blob/HEAD/howtos/BackupFlash.md)
> y de [adamk324](https://github.com/adamk324/X04G_LINUX/blob/main/docs/RECOVERY.md). **Aún no se han probado con
> este reloj.** Si algo no sale como aquí, para y míralo antes de seguir.

## Qué hace falta

- Un cable micro-USB **de datos**. Muchos solo cargan: si el PC no detecta nada, prueba otro.
- Un puerto USB del propio PC, mejor trasero. Ni regleta ni concentrador: el cable también alimenta el reloj.
- Unos 10 GB libres.
- [Python](https://www.python.org/) 3.10 o posterior y [Git](https://git-scm.com/).
- [UsbDk](https://github.com/daynix/UsbDk/releases) de 64 bits. Es un controlador USB, pide permisos de
  administrador y puede necesitar un reinicio.

## 1. Preparar mtkclient

Es el programa que habla con el procesador del reloj. Se usa una versión fija, la que revisó la guía de
adamk324, para que no cambie por sorpresa. Ojo: la guía la revisó leyendo el código, pero no consta que nadie haya
copiado un X04G con ella, y hubo un aviso de que la copia de este modelo fallaba con versiones nuevas.

```powershell
git clone https://github.com/bkerler/mtkclient herramientas/mtkclient
```

```powershell
git -C herramientas/mtkclient checkout 118a000
```

```powershell
python -m venv herramientas/mtkclient/.venv
```

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe -m pip install -r herramientas/mtkclient/requirements.txt
```

```powershell
New-Item -ItemType Directory -Force copias/original
```

## 2. Conectar el reloj

Hay que repetirlo **antes de cada orden** del paso 3:

1. Desenchufa el reloj.
2. Lanza la orden. Se queda esperando.
3. Mantén pulsado **volumen +** y, sin soltarlo, conecta el cable al PC.
4. Suelta cuando empiecen a salir mensajes.

Si no pasa nada, desenchufa y vuelve a empezar. Mientras no escribas nada, equivocarse aquí no estropea el
reloj: al desenchufarlo y enchufarlo arranca como siempre.

## 3. Leerlo todo

Primero, una prueba corta: enseña la lista de particiones. Si falla, **para aquí**: no pruebes otras órdenes de mtkclient,
porque algunas borran o escriben.

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py printgpt --noreconnect
```

Las dos zonas de arranque:

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py r preloader copias/original/boot1.bin --parttype boot1 --noreconnect
```

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py r preloader copias/original/boot2.bin --parttype boot2 --noreconnect
```

Todas las particiones, por separado:

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py rl copias/original/particiones --noreconnect
```

Y la memoria entera en un archivo de unos 3,7 GB:

```powershell
herramientas/mtkclient/.venv/Scripts/python.exe herramientas/mtkclient/mtk.py rf copias/original/completa.bin --noreconnect
```

## 4. Comprobar que vale

- `completa.bin` ocupa unos 3,7 GB, y la carpeta `particiones` suma casi lo mismo.
- En `particiones` están, al menos: `seccfg`, `lk`, `boot`, `recovery`, `vbmeta`, `super`, `nvram`, `nvdata`,
  `proinfo` y `persist`.
- Las órdenes han terminado sin errores.

Falta un programa que compare cada partición con la copia completa. Hay que hacerlo **antes de escribir nada**
en el reloj.

## 5. Guardarla bien

- Cópiala a un segundo disco. Una sola copia no cuenta.
- **No la publiques ni la subas a GitHub**: lleva el número de serie, las direcciones de red y software de
  Xiaomi. La carpeta `copias/` ya está excluida de Git, igual que los registros que deja
  mtkclient (`logs/`, `.state`, `hwparam.json`).
