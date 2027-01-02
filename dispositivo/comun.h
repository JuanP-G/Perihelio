// Lo que comparten los programas que arrancan en el reloj: archivos, registro, dibujo, pantalla y piezas.
#pragma once

#include <ctype.h>
#include <dirent.h>
#include <errno.h>
#include <fcntl.h>
#include <linux/fb.h>
#include <linux/input.h>
#include <poll.h>
#include <stdarg.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/ioctl.h>
#include <sys/klog.h>
#include <sys/mman.h>
#include <sys/mount.h>
#include <sys/stat.h>
#include <sys/sysmacros.h>
#include <sys/wait.h>
#include <time.h>
#include <unistd.h>

#include "letters.h"
#include "layout.h"

#define WIDTH 800
#define HEIGHT 480
#define COUNT(array) (sizeof(array) / sizeof((array)[0]))

enum { BACKGROUND = 0x0E1116, CARD = 0x1B2028, TEXT = 0xF2F4F7, MUTED = 0x9AA4B2, GOOD = 0x3FB970, WAITING = 0x4A5361, ACCENT = 0xF2A93B };

static uint32_t canvas[WIDTH * HEIGHT];
static int notes = -1;
static off_t notesEnd;

// Lo que se apunta antes de encontrar dónde guardarlo.
static char early[8192];
static size_t earlyLength;

// --- Archivos ---------------------------------------------------------------------------------------------------------

static double Uptime(void)
{
    struct timespec now;
    clock_gettime(CLOCK_BOOTTIME, &now);
    return now.tv_sec + now.tv_nsec / 1e9;
}

/// Lo que dice un archivo pequeño, sin el salto de línea final. Falso si no se puede leer.
static bool ReadText(const char *path, char *text, size_t size)
{
    text[0] = 0;
    int file = open(path, O_RDONLY | O_CLOEXEC | O_NONBLOCK);
    if (file < 0) return false;
    ssize_t length = read(file, text, size - 1);
    close(file);
    if (length < 0) return false;
    while (length > 0 && isspace((unsigned char)text[length - 1])) length--;
    text[length] = 0;
    return true;
}

static bool WriteText(const char *path, const char *text)
{
    int file = open(path, O_WRONLY | O_CLOEXEC);
    if (file < 0) return false;
    bool written = write(file, text, strlen(text)) == (ssize_t)strlen(text);
    close(file);
    return written;
}

/// El valor de una línea CLAVE=valor.
static bool FindValue(const char *text, const char *key, char separator, char *value, size_t size)
{
    size_t length = strlen(key);
    for (const char *at = text; (at = strstr(at, key)); at += length)
    {
        if ((at == text || isspace((unsigned char)at[-1])) && at[length] == '=')
        {
            at += length + 1;
            size_t count = 0;
            while (at[count] && at[count] != separator && at[count] != '\n' && count < size - 1) count++;
            memcpy(value, at, count);
            value[count] = 0;
            return true;
        }
    }
    return false;
}

// --- Registro ---------------------------------------------------------------------------------------------------------

static void Append(const char *text, size_t length)
{
    if (notesEnd + (off_t)length > NOTES_START + NOTES_SIZE) return;
    if (pwrite(notes, text, length, notesEnd) != (ssize_t)length || fsync(notes) != 0)
    {
        close(notes);
        notes = -1;
        return;
    }
    notesEnd += length;
}

/// Apunta una línea en el hueco de la recuperación, para leerla después por cable.
static void Note(const char *format, ...)
{
    char line[512];
    int length = snprintf(line, sizeof line, "%8.1f ", Uptime());
    va_list arguments;
    va_start(arguments, format);
    length += vsnprintf(line + length, sizeof line - length - 1, format, arguments);
    va_end(arguments);
    if (length > (int)sizeof line - 2) length = sizeof line - 2;
    line[length++] = '\n';
    if (notes >= 0) Append(line, length);
    else if (earlyLength + length <= sizeof early)
    {
        memcpy(early + earlyLength, line, length);
        earlyLength += length;
    }
}

/// Guarda lo que ha dicho el núcleo desde que arrancó.
static void SaveKernelLog(void)
{
    static char text[KERNEL_SIZE];
    if (notes < 0) return;
    memset(text, 0, sizeof text);
    int length = klogctl(3, text, sizeof text); // 3: leerlo entero sin borrarlo.
    if (length > 0 && (pwrite(notes, text, sizeof text, KERNEL_START) != sizeof text || fsync(notes) != 0))
    {
        Note("No se ha podido guardar el registro del núcleo: %s", strerror(errno));
    }
}

/// Lo último que dijo el núcleo antes de un reinicio por fallo, si quedó en la memoria.
static void SavePreviousCrash(void)
{
    static char text[CRASH_SIZE];
    mkdir("/pstore", 0755);
    if (mount("pstore", "/pstore", "pstore", 0, NULL) != 0) return;
    int file = open("/pstore/console-ramoops-0", O_RDONLY | O_CLOEXEC);
    if (file < 0) file = open("/pstore/console-ramoops", O_RDONLY | O_CLOEXEC);
    if (file < 0) return;
    ssize_t length = 0, block;
    while (length < (ssize_t)sizeof text && (block = read(file, text + length, sizeof text - length)) > 0) length += block;
    close(file);
    if (length <= 0) return;
    Note("Quedaba el registro de un arranque anterior (%zd bytes)", length);
    if (notes >= 0 && pwrite(notes, text, sizeof text, CRASH_START) == sizeof text) fsync(notes);
}

/// Busca la recuperación por su nombre, y solo la abre si tiene la marca de que el hueco es nuestro.
static void OpenNotes(void)
{
    DIR *blocks = opendir("/sys/dev/block");
    if (!blocks) return;
    struct dirent *entry;
    while (notes < 0 && (entry = readdir(blocks)))
    {
        char path[320], text[512], name[64], node[128];
        snprintf(path, sizeof path, "/sys/dev/block/%s/uevent", entry->d_name);
        if (entry->d_name[0] == '.' || !ReadText(path, text, sizeof text)
            || !FindValue(text, "PARTNAME", '\n', name, sizeof name) || strcmp(name, "recovery") != 0
            || !FindValue(text, "DEVNAME", '\n', name, sizeof name))
        {
            continue;
        }
        snprintf(node, sizeof node, "/dev/%s", name);
        int file = open(node, O_RDWR | O_CLOEXEC);
        char mark[sizeof NOTES_MARK] = "";
        if (file < 0) continue;
        if (pread(file, mark, sizeof mark, MARK_START) != sizeof mark || memcmp(mark, NOTES_MARK, sizeof mark) != 0)
        {
            close(file);
            continue;
        }
        notes = file;
    }
    closedir(blocks);
    if (notes < 0) return;

    // Se sigue detrás de lo que apuntó el arranque anterior.
    char block[4096];
    for (notesEnd = NOTES_START; notesEnd < NOTES_START + NOTES_SIZE; notesEnd += sizeof block)
    {
        if (pread(notes, block, sizeof block, notesEnd) != sizeof block) break;
        size_t used = strnlen(block, sizeof block);
        if (used < sizeof block)
        {
            notesEnd += used;
            break;
        }
    }
    Append(early, earlyLength);
    earlyLength = 0;
}

// --- Dibujo -----------------------------------------------------------------------------------------------------------

static void Fill(int left, int top, int width, int height, uint32_t color)
{
    for (int y = top < 0 ? 0 : top; y < top + height && y < HEIGHT; y++)
        for (int x = left < 0 ? 0 : left; x < left + width && x < WIDTH; x++) canvas[y * WIDTH + x] = color;
}

static uint32_t Blend(uint32_t under, uint32_t over, unsigned amount)
{
    uint32_t result = 0;
    for (int shift = 0; shift < 24; shift += 8)
    {
        unsigned from = under >> shift & 255, to = over >> shift & 255;
        result |= (from * (255 - amount) + to * amount) / 255 << shift;
    }
    return result;
}

static uint32_t NextLetter(const char **text)
{
    const unsigned char *at = (const unsigned char *)*text;
    int more = *at >= 0xF0 ? 3 : *at >= 0xE0 ? 2 : *at >= 0xC0 ? 1 : 0;
    uint32_t letter = more == 0 ? *at : *at & (0x3F >> more);
    for (at++; more > 0 && *at; more--) letter = letter << 6 | (*at++ & 0x3F);
    *text = (const char *)at;
    return letter;
}

/// Escribe un texto con su línea base en y. Devuelve dónde acaba.
static int Write(const struct Font *font, int x, int y, uint32_t color, const char *format, ...)
{
    char text[256];
    va_list arguments;
    va_start(arguments, format);
    vsnprintf(text, sizeof text, format, arguments);
    va_end(arguments);
    for (const char *at = text; *at;)
    {
        uint32_t code = NextLetter(&at);
        const struct Letter *letter = NULL;
        for (int i = 0; i < font->count && !letter; i++)
            if (font->letters[i].code == code) letter = &font->letters[i];
        if (!letter) continue;
        const unsigned char *pixels = font->pixels + letter->start;
        for (int row = 0; row < letter->height; row++)
            for (int column = 0; column < letter->width; column++)
            {
                int toX = x + letter->left + column, toY = y + letter->top + row;
                unsigned amount = pixels[row * letter->width + column];
                if (amount && toX >= 0 && toX < WIDTH && toY >= 0 && toY < HEIGHT)
                    canvas[toY * WIDTH + toX] = Blend(canvas[toY * WIDTH + toX], color, amount);
            }
        x += letter->advance;
    }
    return x;
}

// --- Pantalla ---------------------------------------------------------------------------------------------------------

struct Screen
{
    int file;
    struct fb_var_screeninfo shape;
    struct fb_fix_screeninfo memory;
    uint8_t *pixels;
    int pages;
    bool direct;     ///< Escribir en la página que se ve, sin avisar al núcleo. Así lo hace hoy Perihelio.
    int lastError;
    double lastTime; ///< Lo que costó enseñar el último dibujo, en milisegundos.
};

static bool OpenScreen(struct Screen *screen)
{
    screen->file = open("/dev/fb0", O_RDWR | O_CLOEXEC);
    if (screen->file < 0) screen->file = open("/dev/graphics/fb0", O_RDWR | O_CLOEXEC);
    if (screen->file < 0) return false;
    if (ioctl(screen->file, FBIOGET_VSCREENINFO, &screen->shape) != 0
        || ioctl(screen->file, FBIOGET_FSCREENINFO, &screen->memory) != 0)
    {
        Note("La pantalla no dice cómo es: %s", strerror(errno));
        close(screen->file);
        return false;
    }

    struct fb_var_screeninfo *shape = &screen->shape;
    size_t page = (size_t)screen->memory.line_length * shape->yres;
    Note("Pantalla: %ux%u, virtual %ux%u, %u bits, rojo %u verde %u azul %u, fila %u, memoria %u", shape->xres, shape->yres,
        shape->xres_virtual, shape->yres_virtual, shape->bits_per_pixel, shape->red.offset, shape->green.offset,
        shape->blue.offset, screen->memory.line_length, screen->memory.smem_len);
    if (shape->bits_per_pixel != 32 || shape->yres != WIDTH || shape->xres != HEIGHT || screen->memory.smem_len < page)
    {
        Note("No es una pantalla de 480x800 con 32 bits por punto");
        close(screen->file);
        return false;
    }

    screen->pages = shape->yres_virtual >= shape->yres * 2 && screen->memory.smem_len >= page * 2 ? 2 : 1;
    screen->pixels = mmap(NULL, page * screen->pages, PROT_READ | PROT_WRITE, MAP_SHARED, screen->file, 0);
    if (screen->pixels == MAP_FAILED)
    {
        Note("No se puede usar la memoria de la pantalla: %s", strerror(errno));
        close(screen->file);
        return false;
    }
    return true;
}

/// Copia el dibujo girado un cuarto de vuelta a la izquierda, como está montada la pantalla, y lo enseña.
static void Show(struct Screen *screen)
{
    double start = Uptime();
    struct fb_var_screeninfo *shape = &screen->shape;
    unsigned current = shape->yoffset / shape->yres;
    unsigned next = screen->direct || screen->pages == 1 ? current : 1 - (current & 1);
    unsigned stride = screen->memory.line_length / 4;
    uint32_t *page = (uint32_t *)screen->pixels + (size_t)next * stride * shape->yres;
    uint32_t solid = shape->transp.length ? 255u << shape->transp.offset : 0xFFu << 24;
    for (int top = 0; top < WIDTH; top += 16)
        for (int left = 0; left < HEIGHT; left += 16)
            for (int row = top; row < top + 16; row++)
                for (int column = left; column < left + 16; column++)
                {
                    uint32_t color = canvas[column * WIDTH + WIDTH - 1 - row];
                    page[row * stride + column] = (color >> 16 & 255) << shape->red.offset
                        | (color >> 8 & 255) << shape->green.offset | (color & 255) << shape->blue.offset | solid;
                }
    __sync_synchronize();

    if (!screen->direct)
    {
        // El mismo aviso que da la recuperación original.
        shape->yoffset = next * shape->yres;
        shape->activate = FB_ACTIVATE_VBL;
        int error = ioctl(screen->file, FBIOPUT_VSCREENINFO, shape) == 0 ? 0 : errno;
        if (error != screen->lastError) Note("Enseñar el dibujo: %s", error ? strerror(error) : "bien");
        screen->lastError = error;
    }
    screen->lastTime = (Uptime() - start) * 1000;
}

// --- Piezas -----------------------------------------------------------------------------------------------------------

/// Crea los archivos de /dev, que este núcleo no crea solo. Se repite porque algunas piezas tardan en aparecer.
static void MakeDevices(const char *kind, mode_t mode)
{
    DIR *devices = opendir(kind);
    if (!devices) return;
    struct dirent *entry;
    while ((entry = readdir(devices)))
    {
        unsigned first, second;
        char path[320], text[512], name[128];
        if (sscanf(entry->d_name, "%u:%u", &first, &second) != 2) continue;
        snprintf(path, sizeof path, "%s/%s/uevent", kind, entry->d_name);
        if (!ReadText(path, text, sizeof text) || !FindValue(text, "DEVNAME", '\n', name, sizeof name) || strstr(name, "..")) continue;
        snprintf(path, sizeof path, "/dev/%s", name);
        for (char *slash = path + 5; (slash = strchr(slash, '/')); slash++)
        {
            *slash = 0;
            mkdir(path, 0755);
            *slash = '/';
        }
        mknod(path, mode | 0600, makedev(first, second));
    }
    closedir(devices);
}

static int SetBrightness(int percent)
{
    char text[32];
    int most = ReadText("/sys/class/leds/lcd-backlight/max_brightness", text, sizeof text) ? atoi(text) : 0;
    if (most <= 0) most = 255;
    snprintf(text, sizeof text, "%d", most * percent / 100);
    return WriteText("/sys/class/leds/lcd-backlight/brightness", text) ? percent : -1;
}

/// La temperatura más alta de las que tienen sentido, en grados. Con details, apunta todas.
static double Temperature(bool details)
{
    double hottest = -1;
    for (int zone = 0; zone < 32; zone++)
    {
        char path[96], text[32], name[48];
        snprintf(path, sizeof path, "/sys/class/thermal/thermal_zone%d/type", zone);
        if (!ReadText(path, name, sizeof name)) break;
        snprintf(path, sizeof path, "/sys/class/thermal/thermal_zone%d/temp", zone);
        if (!ReadText(path, text, sizeof text)) continue;
        double degrees = atof(text) / 1000;
        if (details) Note("Temperatura de %s: %.1f", name, degrees);
        if (degrees > hottest && degrees < 200) hottest = degrees;
    }
    return hottest;
}

/// Busca el archivo del sensor de luz entre los de los controladores y lo enciende.
static bool FindLight(char *found, size_t size)
{
    static const char *const folders[] = { "/sys/bus/platform/drivers", "/sys/bus/i2c/drivers" };
    WriteText("/sys/class/sensor/m_als_misc/alsactive", "1");
    for (size_t i = 0; i < COUNT(folders); i++)
    {
        DIR *drivers = opendir(folders[i]);
        if (!drivers) continue;
        struct dirent *entry;
        bool exists = false;
        while (!exists && (entry = readdir(drivers)))
        {
            snprintf(found, size, "%s/%s/als", folders[i], entry->d_name);
            exists = entry->d_name[0] != '.' && access(found, R_OK) == 0;
        }
        closedir(drivers);
        if (exists) return true;
    }
    found[0] = 0;
    return false;
}
