// Android guarda en un servicio propio las «propiedades» con las que se entienden sus programas. Aquí no existe ese servicio,
// y los dos que encienden el chip del wifi lo necesitan. Se carga delante de ellos: guarda cada una en un archivo de /data
// y escribe sus mensajes donde se puedan leer.
#include <fcntl.h>
#include <stdarg.h>
#include <stdio.h>
#include <string.h>
#include <unistd.h>

#define LONGEST_VALUE 92

static void FindFile(const char *key, char *path, size_t size)
{
    snprintf(path, size, "/data/%s", key);
}

int property_get(const char *key, char *value, const char *otherwise)
{
    char path[160];
    FindFile(key, path, sizeof path);
    int file = open(path, O_RDONLY | O_CLOEXEC);
    ssize_t length = file < 0 ? 0 : read(file, value, LONGEST_VALUE - 1);
    if (file >= 0) close(file);
    if (length <= 0)
    {
        snprintf(value, LONGEST_VALUE, "%s", otherwise ? otherwise : "");
        return (int)strlen(value);
    }
    value[length] = 0;
    return (int)length;
}

int property_set(const char *key, const char *value)
{
    char path[160];
    FindFile(key, path, sizeof path);
    int file = open(path, O_WRONLY | O_CREAT | O_TRUNC | O_CLOEXEC, 0600);
    if (file < 0) return -1;
    size_t length = strlen(value);
    int failed = write(file, value, length) != (ssize_t)length;
    close(file);
    dprintf(2, "%s=%s\n", key, value);
    return failed ? -1 : 0;
}

int __android_log_print(int level, const char *tag, const char *format, ...)
{
    char line[400];
    va_list arguments;
    va_start(arguments, format);
    int length = vsnprintf(line, sizeof line, format, arguments);
    va_end(arguments);
    line[strcspn(line, "\n")] = 0;
    dprintf(2, "%s (%d): %s\n", tag, level, line);
    return length;
}
