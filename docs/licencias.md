# Licencias de lo que usa

[English](licencias.en.md)

El código de este repositorio es [MIT](../LICENSE). Lo de esta página es de otros y conserva su licencia.

## Lo que va en el paquete que se descarga

El `.zip` de cada release lleva Perihelio compilado junto con:

| Pieza | Licencia |
|---|---|
| [.NET 10](https://github.com/dotnet/runtime) | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | MIT |
| [SkiaSharp y HarfBuzzSharp](https://github.com/mono/SkiaSharp) | MIT |
| [Skia](https://skia.org) | BSD-3-Clause |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | MIT |
| [Inter](https://github.com/rsms/inter) | OFL-1.1 |

## Lo que lleva el sistema del reloj

El sistema se monta en el PC de cada uno con paquetes de [Alpine Linux](https://alpinelinux.org), que se bajan de sus servidores. **Aquí no se
reparten.** La lista entera, con versión y huella, está en [`piezas.txt`](../tools/sistema/piezas.txt). Las principales:

| Paquete | Licencia que declara Alpine |
|---|---|
| `ffmpeg` | GPL-2.0-or-later, LGPL-2.1-or-later |
| `busybox` | GPL-2.0-only |
| `bash`, `readline` | GPL-3.0-or-later |
| `alsa-lib`, `alsa-utils` | LGPL-2.1-or-later, GPL-2.0-or-later |
| `wpa_supplicant` | BSD-3-Clause |
| `openssl` (`libssl3`, `libcrypto3`) | Apache-2.0 |
| `musl` | MIT |
| `ca-certificates-bundle` | MPL-2.0, MIT |
| `tzdata` | Dominio público |

Si repartes una imagen montada, tienes que cumplir esas licencias. Las GPL obligan a ofrecer también el código de esos programas.

## Lo que es de Xiaomi y MediaTek

El núcleo, los controladores y el firmware del wifi, el cargador y el sistema original **no están aquí ni se pueden descargar de este proyecto**.
Las herramientas los toman de la copia que cada uno hace de su reloj. No repartas imágenes que los lleven.

## Datos

- **El tiempo**: [Open-Meteo](https://open-meteo.com), CC BY 4.0. Su servicio gratuito es para uso no comercial.
- **Las emisoras**: la lista de partida es de [radio-browser.info](https://www.radio-browser.info). Lo que se oye es de cada emisora.

## Herramientas

[mtkclient](https://github.com/bkerler/mtkclient), [UsbDk](https://github.com/daynix/UsbDk) y [QEMU](https://www.qemu.org) se instalan aparte, cada una con su licencia.
