# Actualizaciones

[English](actualizaciones.en.md)

El reloj mira un archivo de la rama `main` de este repositorio. Si anuncia una versión más nueva que la suya y la firma
es buena, la baja, la instala y se reinicia. Si la nueva no funciona, vuelve a la anterior.

> Está probado en el PC, con el sistema completo en un reloj imitado. En el reloj de verdad se instaló así la 0.5.0.

## Qué hace el reloj

1. **Busca** al minuto de arrancar, cada 6 horas y al tocar «Buscar». Si hay una nueva, lo dice en el panel, y de madrugada,
   entre las 3:00 y las 5:00, la instala sola. Si «Instalar de madrugada» está apagado, solo avisa. Lee
   `actualizacion/version.txt`, que lleva la versión, sus novedades, el tamaño y la huella del paquete, y la firma.
2. **Comprueba la firma** con las claves de `src/Perihelio.Core/Updates/claves.txt`. Sin una firma buena no hace nada más.
   Tampoco acepta una versión igual o más antigua, ni la de otro aparato.
3. **Baja el paquete** de la release de esa versión y comprueba su huella.
4. **Lo guarda aparte.** La versión que funciona no se toca, así que un apagón no la estropea. Al arrancar se abre en la memoria.
5. **Se reinicia**, pero nunca con la radio puesta, con una alarma sonando o a menos de 15 minutos de una: espera. Con
   el botón «Reiniciar» lo hace al momento y apaga la radio, pero tampoco con una alarma cerca. De
   madrugada ni siquiera empieza si queda menos de una hora hasta la próxima alarma.
6. **La prueba.** Si aguanta un minuto en marcha, se queda. Si se cierra o se cuelga tres veces, el arranque vuelve a la
   anterior y esa versión no se instala más: se espera a la siguiente.

Las alarmas y los ajustes se guardan aparte. GitHub ve la dirección de internet del reloj, como al
abrir cualquier página; el reloj no manda nada más.

En el reloj queda así:

```text
/datos/programa/estado                 qué versión se usa y cuál está a prueba
/datos/programa/versiones/0.3.0.zip    el paquete de cada versión
```

Por wifi solo cambia Perihelio. El [sistema](sistema.md) de debajo (el núcleo, el wifi, `ffmpeg` y el propio arranque) se graba por
cable, y al hacerlo se pone también la versión de Perihelio que lleve dentro.

## Crear la clave

Solo una vez, y siempre lo hace una persona. La orden pide una contraseña nueva, de 4 caracteres o más, y otra vez la misma.
Al escribirla no se ve nada en pantalla: es normal. Después se vuelve a pedir cada vez que se firma una versión.

```powershell
dotnet run --project tools/Perihelio.Publish -- clave
```

La clave privada se guarda cifrada en `.perihelio-firma`, en tu carpeta de usuario (o donde diga la variable
`PERIHELIO_FIRMA`). La pública se apunta sola en `claves.txt`, que sí se sube.

- **Nunca subas la privada**, ni siquiera a los secretos de GitHub: la firma sirve justo por si alguien entra en tu cuenta.
- **La contraseña solo protege si alguien se lleva ese archivo**, y una corta se adivina enseguida. Con una corta, lo que
  hay que cuidar es el archivo.
- **Guarda una copia** de la clave y de la contraseña fuera del PC. Si se pierden, los relojes instalados solo se
  podrán actualizar por cable.

Para cambiarla más adelante, publica una versión firmada con la vieja que ya lleve las dos en `claves.txt`. Cuando todos
los relojes la tengan, firma con la nueva y quita la vieja.

## Publicar una versión

1. Sube `Version` en `Directory.Build.props` y cuenta qué trae en `NOVEDADES.md`. Es lo que se lee en el reloj: hasta
   8 frases de 70 letras como mucho.
2. Con la clave ya creada, pasa las pruebas y [monta el sistema](sistema.md#los-pasos), que compila también el programa.
3. Prepara y firma:

   ```powershell
   dotnet run --project tools/Perihelio.Publish -- preparar copias/sistema/programa
   ```

4. Crea la release `v0.3.0` (con su número) y sube a ella el `.zip` de `paquetes/`.
5. **Después**, sube a `main` el archivo `actualizacion/version.txt`. En cuanto está ahí, los relojes lo ven.
6. Comprueba lo publicado igual que lo haría un reloj:

   ```powershell
   dotnet run --project tools/Perihelio.Publish -- comprobar
   ```

Para retirar una versión mala, publica otra con un número mayor. Volver a poner el archivo anterior evita que la
instalen más relojes, pero no la quita de los que ya la tienen.
