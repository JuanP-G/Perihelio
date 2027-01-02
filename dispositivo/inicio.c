// El primer programa del sistema del reloj. Va en la recuperación, encima del núcleo original, y hace lo justo:
//
//   - crea los archivos de /dev, que este núcleo no crea solo;
//   - lanza arranque.sh, que prepara el sistema y abre Perihelio, y lo vuelve a lanzar si termina;
//   - apunta lo que dicen los dos en el hueco de la recuperación, para leerlo por cable;
//   - dibuja en la pantalla mientras no está Perihelio, y cuenta el fallo si no consigue abrirse.
//
// Lo monta tools/sistema/sistema.py.
#include "comun.h"

#include <linux/kd.h>
#include <sys/reboot.h>
#include <linux/types.h>
#include <signal.h>

/// Si se cierra antes, no cuenta como que ha funcionado.
#define GOOD_START_SECONDS 60
#define TRIES_BEFORE_RESTING 3
#define REST_SECONDS 60

static char lastLines[8][96];
static int lineCount;
static char status[96] = "Arrancando";
static bool ownsScreen = true;

#define HOT_DEGREES 85
#define HOT_READINGS 3
#define HOT_SECONDS 10

/// Android no le da batería al reloj del procesador, así que al encender no hay azar suficiente para las conexiones
/// seguras. Se aprovecha el que se guardó la otra vez, y se guarda otro distinto para la próxima.
static int UseSavedRandom(const char *path)
{
    // RNDADDENTROPY: cuánto azar lleva, cuántos bytes son y los bytes.
    struct { int bits, size; unsigned char bytes[64]; } seed = { .bits = 512, .size = 64 };
    int pool = open("/dev/urandom", O_RDWR | O_CLOEXEC), file = open(path, O_RDWR | O_CLOEXEC);
    if (pool < 0 || file < 0 || read(file, seed.bytes, sizeof seed.bytes) != sizeof seed.bytes) return 1;
    // Primero se cambia la guardada: la misma dos veces no sería azar.
    unsigned char next[64];
    if (write(pool, seed.bytes, sizeof seed.bytes) != sizeof seed.bytes || read(pool, next, sizeof next) != sizeof next
        || pwrite(file, next, sizeof next, 0) != sizeof next || fsync(file) != 0)
    {
        return 1;
    }
    return ioctl(pool, _IOW('R', 0x03, int[2]), &seed) == 0 ? 0 : 1;
}

/// Repite lo que le llega y lo deja también en un archivo que ya tiene el espacio reservado y va lleno de ceros. Se guarda al
/// momento, por si el reloj se reinicia. Cuando se llena sigue leyendo: si no, quien escribe se quedaría parado.
static int SaveWhatArrives(const char *path)
{
    static char text[4096];
    int file = open(path, O_RDWR | O_CLOEXEC);
    off_t size = file < 0 ? 0 : lseek(file, 0, SEEK_END), at = 0;
    ssize_t length;
    for (bool found = false; !found && at < size && (length = pread(file, text, sizeof text, at)) > 0; )
    {
        char *end = memchr(text, 0, length);
        found = end != NULL;
        at += found ? end - text : length;
    }
    while ((length = read(0, text, sizeof text)) > 0 || (length < 0 && errno == EINTR))
    {
        if (length < 0) continue;
        for (ssize_t done = 0, wrote; done < length; done += wrote)
        {
            if ((wrote = write(1, text + done, length - done)) <= 0) break;
        }
        ssize_t fits = length < size - at ? length : size - at;
        if (fits > 0 && pwrite(file, text, fits, at) == fits)
        {
            at += fits;
            fdatasync(file);
        }
    }
    return 0;
}

/// Repite lo que va diciendo el núcleo desde ahora. Cada lectura da un aviso entero, y falla si no cabe: por eso no sirven
/// las órdenes de siempre, que leen de menos en menos.
static int RepeatKernel(void)
{
    static char record[8193];
    int kernel = open("/dev/kmsg", O_RDONLY | O_CLOEXEC);
    if (kernel < 0 || lseek(kernel, 0, SEEK_END) < 0) return 1;
    for (int lines = 0; lines < 1800; )
    {
        ssize_t length = read(kernel, record, sizeof record - 1);
        // EPIPE: ha hablado más deprisa de lo que se lee, y se sigue por lo más viejo que quede.
        if (length < 0 && (errno == EPIPE || errno == EINTR)) continue;
        if (length <= 0) return 1;
        record[length] = 0;
        unsigned long long when = 0;
        char *text = strchr(record, ';');
        if (!text || sscanf(record, "%*u,%*u,%llu", &when) != 1) continue;
        text[strcspn(text, "\n")] = 0;
        // El táctil, el USB y la pantalla hablan sin parar, y llenarían el sitio.
        if (strstr(text, "do_connection_work") || strstr(text, "display_esd") || strstr(text, "[tlsc]") || strstr(text, "tpd_fb")) continue;
        dprintf(1, "nucleo: %.3f %.220s\n", when / 1e6, text + 1);
        lines++;
    }
    return 0;
}

/// Hay núcleos que escriben su texto encima de lo que se dibuja. El de Xiaomi no lo lleva.
static void HideTextConsole(void)
{
    int console = open("/dev/tty0", O_RDWR | O_CLOEXEC);
    if (console >= 0) ioctl(console, KDSETMODE, KD_GRAPHICS); // No se cierra: al hacerlo volvería el texto.
}

/// El núcleo sabe apagarse por calor, pero los límites se los da un programa de Android que aquí no está.
/// Hacen falta varias lecturas seguidas, por si una sale mal.
static void SwitchOffIfHot(double limit)
{
    static int times = 0;
    double degrees = Temperature(false);
    times = degrees >= limit ? times + 1 : 0;
    if (times < HOT_READINGS) return;
    Note("Demasiado calor: %.1f grados. Se apaga.", degrees);
    sync();
    reboot(RB_POWER_OFF);
}

static void DrawStatus(struct Screen *screen, bool failed)
{
    Fill(0, 0, WIDTH, HEIGHT, BACKGROUND);
    Write(&fontLarge, 60, 90, TEXT, "Perihelio");
    Write(&fontSmall, 60, 128, failed ? ACCENT : MUTED, "%s", status);
    for (int i = 0; failed && i < (int)COUNT(lastLines); i++)
    {
        int line = lineCount - (int)COUNT(lastLines) + i;
        if (line >= 0) Write(&fontSmall, 60, 180 + i * 30, MUTED, "%s", lastLines[line % COUNT(lastLines)]);
    }
    if (failed) Write(&fontSmall, 60, 450, MUTED, "Lo ha apuntado. Se saca por cable con grabar.py registro.");
    Show(screen);
}

/// Una línea de arranque.sh, de Perihelio o de los que trabajan aparte, que solo se apunta. Las que empiezan por @ son para la pantalla; @@ es que ya la usa Perihelio.
static bool HandleLine(const char *line, bool aside)
{
    if (!aside && strcmp(line, "@@") == 0)
    {
        ownsScreen = false;
        return false;
    }
    Note("%s", line);
    if (aside) return false;
    bool shown = line[0] == '@';
    if (shown) snprintf(status, sizeof status, "%s", ++line);
    // En la pantalla hace más falta el motivo que el camino hasta él.
    if (strncmp(line, "   at ", 6) != 0) snprintf(lastLines[lineCount++ % COUNT(lastLines)], sizeof lastLines[0], "%s", line);
    return shown;
}

/// Por dónde llegan líneas, y lo que se lleva leído de la última.
struct Source
{
    int file;
    bool aside;
    char line[400];
    size_t length;
};

/// Lee lo que haya. Devuelve verdadero si hay que volver a dibujar.
static bool ReadLines(struct Source *source)
{
    char text[512];
    ssize_t length;
    bool draw = false;
    while (source->file >= 0 && (length = read(source->file, text, sizeof text)) > 0)
    {
        for (ssize_t i = 0; i < length; i++)
        {
            bool full = source->length == sizeof source->line - 1;
            if (text[i] == '\n' || full)
            {
                source->line[source->length] = 0;
                if (source->length > 0) draw |= HandleLine(source->line, source->aside);
                source->length = 0;
            }
            if (text[i] != '\n') source->line[source->length++] = text[i];
        }
    }
    return draw;
}

static pid_t StartSystem(int *output)
{
    int ends[2];
    if (pipe2(ends, O_CLOEXEC) != 0) return -1;
    pid_t system = fork();
    if (system == 0)
    {
        setsid();
        int nothing = open("/dev/null", O_RDONLY);
        dup2(nothing, 0);
        dup2(ends[1], 1);
        dup2(ends[1], 2);
        execl("/busybox", "busybox", "sh", "/arranque.sh", (char *)NULL);
        dprintf(2, "No se puede lanzar arranque.sh: %s\n", strerror(errno));
        _exit(127);
    }
    close(ends[1]);
    fcntl(ends[0], F_SETFL, O_NONBLOCK);
    *output = ends[0];
    return system;
}

static void Work(void)
{
    static char lightFile[320];
    // Lo que dice el sistema, y un sitio donde pueden apuntar los programas que trabajan aparte.
    static struct Source output = { .file = -1 }, others = { .aside = true };
    char reason[48] = "no lo dice", commands[2048], light[32] = "";
    struct Screen screen = { .lastError = -1 };
    bool visible = false, draw = true, failed = false, hasLight = false;
    int failures = 0;
    pid_t system = -1;
    double startedAt = 0, startAt = 0, nextDevices = 0, nextNotes = 0, nextHealth = 10, nextKernel = 6, nextHeat = 0;
    double hottest = HOT_DEGREES;

    mkfifo("/apuntes", 0600);
    others.file = open("/apuntes", O_RDWR | O_NONBLOCK | O_CLOEXEC);

    Note("=== Perihelio " TEST_VERSION ", sistema propio ===");
    if (ReadText("/proc/cmdline", commands, sizeof commands)) FindValue(commands, "androidboot.bootreason", ' ', reason, sizeof reason);
    Note("Motivo del arranque: %s", reason);
    // Solo lo usan las pruebas, que no tienen termómetro.
    if (FindValue(commands, "perihelio.calor", ' ', light, sizeof light)) hottest = atof(light);
    light[0] = 0;

    while (true)
    {
        double now = Uptime();
        if (now >= nextDevices)
        {
            // Los controladores del wifi se cargan más tarde, y hay que estar atento.
            nextDevices = now + (now < 120 ? 0.5 : 5);
            MakeDevices("/sys/dev/block", S_IFBLK);
            MakeDevices("/sys/dev/char", S_IFCHR);
            if (!visible && (visible = OpenScreen(&screen)))
            {
                HideTextConsole();
                SetBrightness(50);
                draw = true;
            }
        }
        if (notes < 0 && now >= nextNotes && now < 60)
        {
            nextNotes = now + 1;
            OpenNotes();
            if (notes >= 0) SavePreviousCrash();
        }
        if (system < 0 && now >= startAt)
        {
            system = StartSystem(&output.file);
            startedAt = now;
            failed = false;
        }
        if (now >= nextHeat)
        {
            nextHeat = now + HOT_SECONDS;
            SwitchOffIfHot(hottest);
        }
        if (now >= nextHealth)
        {
            char memory[256] = "", load[64] = "";
            nextHealth = now + 60;
            if (!hasLight) hasLight = FindLight(lightFile, sizeof lightFile);
            if (hasLight) ReadText(lightFile, light, sizeof light);
            ReadText("/proc/loadavg", load, sizeof load);
            const char *available = ReadText("/proc/meminfo", memory, sizeof memory) ? strstr(memory, "MemAvailable:") : NULL;
            Note("temperatura %.1f  luz %s  memoria %ld MB  carga %s", Temperature(false), light[0] ? light : "-",
                available ? atol(available + 13) / 1024 : -1, load);
        }
        if (now >= nextKernel)
        {
            nextKernel = now < 120 ? now + 30 : now + 600;
            SaveKernelLog();
        }

        struct pollfd wait[] = { { .fd = output.file, .events = POLLIN }, { .fd = others.file, .events = POLLIN } };
        poll(wait, COUNT(wait), 250);
        draw |= ReadLines(&output);
        draw |= ReadLines(&others);

        int result = 0;
        if (system > 0 && waitpid(system, &result, WNOHANG) == system)
        {
            // Lo último que dijo puede no haberse leído aún.
            ReadLines(&output);
            close(output.file);
            output.file = -1;
            system = -1;
            ownsScreen = true;
            failures = now - startedAt < GOOD_START_SECONDS ? failures + 1 : 1;
            if (WIFSIGNALED(result)) Note("Se ha cerrado por la señal %d", WTERMSIG(result));
            else Note("Se ha cerrado (%d)", WEXITSTATUS(result));
            // Así se cierra para estrenar una versión: no es un fallo, si no lo hace una y otra vez.
            bool wanted = WIFEXITED(result) && WEXITSTATUS(result) == 0 && failures < TRIES_BEFORE_RESTING;
            bool rest = failures % TRIES_BEFORE_RESTING == 0;
            startAt = now + (rest ? REST_SECONDS : wanted ? 0 : 2);
            snprintf(status, sizeof status, wanted ? "Arrancando" : rest ? "No consigue abrirse. Se intenta otra vez en un minuto." : "Se ha cerrado. Se vuelve a abrir.");
            Note("%s", status);
            failed = !wanted;
            draw = true;
            nextKernel = now; // En la próxima vuelta: guardarlo tarda, y antes hay que enseñar el aviso.
        }

        if (draw && visible && ownsScreen)
        {
            DrawStatus(&screen, failed);
            draw = false;
        }
    }
}

int main(int count, char **arguments)
{
    if (count == 3 && strcmp(arguments[1], "azar") == 0) return UseSavedRandom(arguments[2]);
    if (count == 3 && strcmp(arguments[1], "apuntar") == 0) return SaveWhatArrives(arguments[2]);
    if (count == 2 && strcmp(arguments[1], "nucleo") == 0) return RepeatKernel();

    mount("proc", "/proc", "proc", 0, NULL);
    mount("sysfs", "/sys", "sysfs", 0, NULL);
    MakeDevices("/sys/dev/block", S_IFBLK);
    MakeDevices("/sys/dev/char", S_IFCHR);
    while (true)
    {
        // El primer programa no puede terminar nunca: el núcleo se reiniciaría. Por eso el trabajo lo hace otro.
        pid_t worker = fork();
        if (worker == 0)
        {
            Work();
            _exit(0);
        }
        int result = 0;
        pid_t ended;
        // También recoge los programas que se quedan sin padre.
        while ((ended = waitpid(-1, &result, 0)) != worker && (ended > 0 || errno == EINTR)) { }
        kill(-1, SIGKILL);
        sleep(3);
    }
}
