// El primer sistema propio del reloj: un solo programa encima del núcleo original, para ver qué piezas responden.
//
// Enciende la pantalla, enseña dónde se toca y qué botón se pulsa, y apunta temperatura y tiempo encendido para saber
// por qué se apaga. Va en la zona de recuperación y solo escribe en un hueco de esa misma zona, si montar.py lo marcó.
// Lo monta tools/prueba/montar.py, que también hace letters.h.
#include "comun.h"

static void Disc(int centerX, int centerY, int radius, uint32_t color)
{
    for (int y = -radius; y <= radius; y++)
    {
        int half = 0;
        while ((half + 1) * (half + 1) + y * y <= radius * radius) half++;
        Fill(centerX - half, centerY + y, half * 2 + 1, 1, color);
    }
}

struct Key
{
    int code;
    const char *name;
    bool pressed;
};

struct Input
{
    struct pollfd files[16];
    char names[16][32];
    int count;
    int fingerX, fingerY, rangeX, rangeY;
    bool touching, seen;
    int touches, strange;
};

static void OpenInputs(struct Input *input)
{
    for (int number = 0; number < 16; number++)
    {
        char path[32];
        snprintf(path, sizeof path, "event%d", number);
        bool open_already = false;
        for (int i = 0; i < input->count; i++) open_already |= strcmp(input->names[i], path) == 0;
        if (open_already || input->count == COUNT(input->files)) continue;
        snprintf(path, sizeof path, "/dev/input/event%d", number);
        int file = open(path, O_RDONLY | O_NONBLOCK | O_CLOEXEC);
        if (file < 0) continue;

        char name[64] = "?";
        struct input_absinfo x = { 0 }, y = { 0 };
        ioctl(file, EVIOCGNAME(sizeof name), name);
        if (ioctl(file, EVIOCGABS(ABS_MT_POSITION_X), &x) == 0 && ioctl(file, EVIOCGABS(ABS_MT_POSITION_Y), &y) == 0
            && x.maximum > 0 && y.maximum > 0 && strcmp(name, "fts_ts") != 0)
        {
            // fts_ts es el controlador de otra pantalla, que este reloj no lleva.
            input->rangeX = x.maximum;
            input->rangeY = y.maximum;
        }
        Note("Entrada %d: %s, hasta %d x %d", number, name, x.maximum, y.maximum);
        snprintf(input->names[input->count], sizeof input->names[0], "event%d", number);
        input->files[input->count++] = (struct pollfd) { .fd = file, .events = POLLIN };
    }
}

// --- El programa ------------------------------------------------------------------------------------------------------

struct Target
{
    int x, y;
    bool touched;
};

static struct Target targets[] = { { 70, 70, 0 }, { 730, 70, 0 }, { 400, 240, 0 }, { 70, 410, 0 }, { 730, 410, 0 } };
static struct Key keys[] = { { KEY_VOLUMEUP, "volumen +", 0 }, { KEY_VOLUMEDOWN, "volumen −", 0 }, { KEY_MICMUTE, "silencio", 0 } };

static void Draw(const struct Screen *screen, const struct Input *input, int brightness, double temperature, const char *reason,
    const char *light, int pendingOrder)
{
    Fill(0, 0, WIDTH, HEIGHT, BACKGROUND);
    Write(&fontLarge, 130, 62, TEXT, "Perihelio · prueba " TEST_VERSION);
    int seconds = (int)Uptime();
    Write(&fontSmall, 130, 92, MUTED, "Encendido hace %d:%02d:%02d", seconds / 3600, seconds / 60 % 60, seconds % 60);

    static const struct { uint32_t color; const char *name; } bars[] = { { 0xE02020, "ROJO" }, { 0x20B040, "VERDE" }, { 0x2050E0, "AZUL" } };
    for (size_t i = 0; i < COUNT(bars); i++)
    {
        Fill(440 + (int)i * 78, 136, 74, 34, bars[i].color);
        Write(&fontSmall, 446 + (int)i * 78, 160, 0xFFFFFF, "%s", bars[i].name);
    }

    Write(&fontSmall, 130, 124, TEXT, "Motivo del arranque: %s", reason);
    if (temperature >= 0) Write(&fontSmall, 130, 156, TEXT, "Temperatura interior: %.0f °C", temperature);
    Write(&fontSmall, 130, 186, TEXT, "Sensor de luz: %s", light[0] ? light : "sin lectura");
    if (brightness >= 0) Write(&fontSmall, 440, 196, TEXT, "Brillo: %d %%", brightness);
    else Write(&fontSmall, 440, 196, TEXT, "Brillo: no responde");

    Write(&fontSmall, 130, 300, TEXT, "Dibujo: %s, %.0f ms", screen->direct ? "directo" : "con aviso", screen->lastTime);
    Write(&fontSmall, 440, 300, notes >= 0 ? TEXT : ACCENT, "Registro: %s", notes >= 0 ? "se guarda" : "no se guarda");
    int x = Write(&fontSmall, 130, 326, TEXT, "Botones: ");
    for (size_t i = 0; i < COUNT(keys); i++) x = Write(&fontSmall, x, 326, keys[i].pressed ? GOOD : MUTED, "%s   ", keys[i].name);
    if (input->strange) Write(&fontSmall, x, 326, ACCENT, "otro (%d)", input->strange);

    Write(&fontSmall, 130, 366, MUTED, "Toca los cinco círculos y pulsa los tres botones.");
    Write(&fontSmall, 130, 392, MUTED, "Volumen + cambia el dibujo; volumen −, el brillo.");
    if (input->count == 0) Write(&fontSmall, 130, 418, ACCENT, "No aparece ni el táctil ni los botones.");
    else if (pendingOrder > 0) Write(&fontSmall, 130, 418, ACCENT, "Android dejó una orden pendiente.");
    else Write(&fontSmall, 130, 418, MUTED, "Para salir, desenchufa el reloj.");

    for (size_t i = 0; i < COUNT(targets); i++)
    {
        Disc(targets[i].x, targets[i].y, 34, targets[i].touched ? GOOD : WAITING);
        if (!targets[i].touched) Disc(targets[i].x, targets[i].y, 29, CARD);
    }
    if (input->seen)
    {
        // La cruz se queda donde se tocó por última vez, para ver si cae debajo del dedo.
        uint32_t color = input->touching ? ACCENT : MUTED;
        Fill(input->fingerX - 24, input->fingerY - 1, 49, 3, color);
        Fill(input->fingerX - 1, input->fingerY - 24, 3, 49, color);
        Write(&fontSmall, 130, 452, MUTED, "Toques: %d   Último: %d, %d", input->touches, input->fingerX, input->fingerY);
    }
}

/// Devuelve verdadero si hay algo nuevo que dibujar.
static bool ReadInput(struct Input *input, struct Screen *screen, int *brightness)
{
    bool changed = false;
    for (int i = 0; i < input->count; i++)
    {
        struct input_event event;
        if (!(input->files[i].revents & POLLIN)) continue;
        bool contact = input->touching, moved = false;
        while (read(input->files[i].fd, &event, sizeof event) == sizeof event)
        {
            if (event.type == EV_ABS && input->rangeX && input->rangeY)
            {
                // La pantalla está montada en vertical, pero el táctil ya habla con ella tumbada.
                if (event.code == ABS_MT_POSITION_X) input->fingerX = event.value * (WIDTH - 1) / input->rangeX;
                if (event.code == ABS_MT_POSITION_Y) input->fingerY = event.value * (HEIGHT - 1) / input->rangeY;
                moved |= event.code == ABS_MT_POSITION_X || event.code == ABS_MT_POSITION_Y;
                if (event.code == ABS_MT_TRACKING_ID) contact = event.value >= 0;
            }
            else if (event.type == EV_KEY && event.code == BTN_TOUCH) contact = event.value != 0;
            else if (event.type == EV_KEY && event.value == 1)
            {
                bool known = false;
                for (size_t k = 0; k < COUNT(keys); k++)
                    if (keys[k].code == event.code) known = keys[k].pressed = true;
                if (!known) input->strange = event.code;
                Note("Botón %d en %s", event.code, input->names[i]);
                if (event.code == KEY_VOLUMEUP) screen->direct = !screen->direct;
                if (event.code == KEY_VOLUMEDOWN) *brightness = SetBrightness(*brightness > 60 ? 10 : *brightness > 30 ? 100 : 50);
                changed = true;
            }
            else if (event.type == EV_SYN && event.code == SYN_REPORT)
            {
                if (moved) input->seen = true;
                if (contact && !input->touching)
                {
                    input->touches++;
                    Note("Toque en %d, %d", input->fingerX, input->fingerY);
                }
                changed |= moved || contact != input->touching;
                input->touching = contact;
                for (size_t t = 0; t < COUNT(targets) && moved; t++)
                {
                    int dx = input->fingerX - targets[t].x, dy = input->fingerY - targets[t].y;
                    targets[t].touched |= dx * dx + dy * dy <= 45 * 45;
                }
            }
        }
        if (input->files[i].revents & (POLLERR | POLLHUP)) input->files[i].fd = -1;
    }
    return changed;
}

/// Si Android dejó algo apuntado para la recuperación (por ejemplo, borrar sus datos), hay que decirlo: aquí no se hace.
/// Devuelve -1 mientras no aparezca la partición donde se apunta.
static int FindPendingOrder(void)
{
    DIR *blocks = opendir("/sys/dev/block");
    struct dirent *entry;
    int pending = -1;
    while (blocks && (entry = readdir(blocks)))
    {
        char path[320], text[512], name[64], order[2048];
        snprintf(path, sizeof path, "/sys/dev/block/%s/uevent", entry->d_name);
        if (entry->d_name[0] == '.' || !ReadText(path, text, sizeof text)
            || !FindValue(text, "PARTNAME", '\n', name, sizeof name) || (strcmp(name, "para") != 0 && strcmp(name, "misc") != 0)
            || !FindValue(text, "DEVNAME", '\n', name, sizeof name))
        {
            continue;
        }
        snprintf(path, sizeof path, "/dev/%s", name);
        int file = open(path, O_RDONLY | O_CLOEXEC);
        if (file >= 0 && read(file, order, sizeof order) == sizeof order)
        {
            pending = 0;
            for (size_t i = 0; i < sizeof order; i++) pending |= order[i] != 0;
        }
        if (file >= 0) close(file);
    }
    if (blocks) closedir(blocks);
    return pending;
}

static void Work(void)
{
    static char commands[4096], light[32], lightFile[320];
    char reason[48] = "no lo dice";
    struct Screen screen = { .lastError = -1 };
    struct Input input = { 0 };

    Note("=== Perihelio, prueba " TEST_VERSION " ===");
    if (ReadText("/proc/cmdline", commands, sizeof commands))
        FindValue(commands, "androidboot.bootreason", ' ', reason, sizeof reason);
    Note("Motivo del arranque: %s", reason);

    int pendingOrder = -1;
    bool visible = false, hasLight = false;
    int brightness = 50;
    double nextSecond = 0, nextNote = 0, nextKernel = 5, temperature = -1;
    while (true)
    {
        double now = Uptime();
        bool draw = false;
        if (now >= nextSecond)
        {
            nextSecond = now + 1;
            draw = true;
            if (now < 60 && (notes < 0 || pendingOrder < 0))
            {
                MakeDevices("/sys/dev/block", S_IFBLK);
                if (notes < 0)
                {
                    OpenNotes();
                    if (notes >= 0) SavePreviousCrash();
                }
                if (pendingOrder < 0 && (pendingOrder = FindPendingOrder()) > 0)
                    Note("Android dejó una orden pendiente para la recuperación");
            }
            if (now < 30 || !visible || input.count == 0)
            {
                MakeDevices("/sys/dev/char", S_IFCHR);
                OpenInputs(&input);
                if (!hasLight) hasLight = FindLight(lightFile, sizeof lightFile);
            }
            if (!visible && (visible = OpenScreen(&screen)))
            {
                brightness = SetBrightness(brightness);
                Note("Brillo: %d", brightness);
            }
            if (hasLight) ReadText(lightFile, light, sizeof light);
            temperature = Temperature(nextNote == 0);
        }
        if (now >= nextNote)
        {
            char load[64], memory[256], available[32] = "?";
            nextNote = now + 10;
            ReadText("/proc/loadavg", load, sizeof load);
            if (ReadText("/proc/meminfo", memory, sizeof memory))
            {
                const char *line = strstr(memory, "MemAvailable:");
                if (line) snprintf(available, sizeof available, "%ld", atol(line + 13) / 1024);
            }
            Note("temperatura %.1f  luz %s  memoria %s MB  carga %s  dibujo %.1f ms", temperature, light[0] ? light : "-", available,
                load, screen.lastTime);
        }
        if (now >= nextKernel)
        {
            nextKernel = now < 20 ? now + 15 : now + 600;
            SaveKernelLog();
        }

        if (draw && visible)
        {
            Draw(&screen, &input, brightness, temperature, reason, light, pendingOrder);
            Show(&screen);
        }
        int wait = (int)((nextSecond - Uptime()) * 1000);
        if (poll(input.files, input.count, wait < 0 ? 0 : wait) > 0 && ReadInput(&input, &screen, &brightness) && visible)
        {
            Draw(&screen, &input, brightness, temperature, reason, light, pendingOrder);
            Show(&screen);
        }
    }
}

/// El primer programa no puede terminar nunca: el núcleo se reiniciaría. Por eso el trabajo lo hace otro, y si falla se repite.
int main(void)
{
    mkdir("/proc", 0755);
    mkdir("/sys", 0755);
    mkdir("/dev", 0755);
    mount("proc", "/proc", "proc", 0, NULL);
    mount("sysfs", "/sys", "sysfs", 0, NULL);
    MakeDevices("/sys/dev/block", S_IFBLK);
    MakeDevices("/sys/dev/char", S_IFCHR);
    while (true)
    {
        pid_t worker = fork();
        if (worker == 0)
        {
            Work();
            _exit(0);
        }
        int status = 0;
        while (worker > 0 && waitpid(worker, &status, 0) < 0 && errno == EINTR) { }
        OpenNotes();
        Note("El programa ha terminado (estado %#x) y se vuelve a lanzar", status);
        if (notes >= 0) close(notes);
        notes = -1;
        sleep(3);
    }
}
