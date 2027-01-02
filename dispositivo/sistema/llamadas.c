// En los procesadores ARM de 32 bits, la biblioteca C de Alpine espera de 64 datos que Avalonia le pasa de 32, y lee lo que haya
// al lado. Aquí está lo que usa Avalonia, pedido directamente al núcleo. Program.cs se lo da si está.
//
// - mmap, con la memoria de los dibujos: la petición falla y no arranca.
// - timerfd_settime, con el próximo aviso: en vez de en un segundo lo pone dentro de semanas. Mientras algo se mueve o alguien
//   toca no se nota, pero con la pantalla quieta el programa no despierta: ni cambia la hora ni suena la alarma.
//
// Avalonia busca lo demás de su espera en la misma biblioteca, y por eso va entero.
#define READ 3
#define WRITE 4
#define UNMAP 91
#define MAP_PAGES 192
#define EPOLL_CONTROL 251
#define EPOLL_WAIT 252
#define TIMER_CREATE 350
#define TIMER_SET 353
#define EPOLL_CREATE 357
#define PIPE 359

static long Call(long number, long a, long b, long c, long d, long e, long f)
{
    register long r0 __asm__("r0") = a;
    register long r1 __asm__("r1") = b;
    register long r2 __asm__("r2") = c;
    register long r3 __asm__("r3") = d;
    register long r4 __asm__("r4") = e;
    register long r5 __asm__("r5") = f;
    // En este modo del compilador r7 es suyo: se guarda y se devuelve.
    __asm__ volatile("push {r7}\n mov r7, %[number]\n svc 0\n pop {r7}"
        : "+r"(r0) : [number] "r"(number), "r"(r1), "r"(r2), "r"(r3), "r"(r4), "r"(r5) : "memory", "lr", "ip");
    return r0;
}

void *mmap(void *address, unsigned long length, int protection, int flags, int file, unsigned long offset)
{
    long result = Call(MAP_PAGES, (long)address, (long)length, protection, flags, file, (long)(offset / 4096));
    return (void *)(result < 0 && result > -4096 ? -1 : result);
}

// Como las de siempre: -1 si algo va mal. El motivo no lo mira nadie.
static long Result(long result)
{
    return result < 0 && result > -4096 ? -1 : result;
}

long read(int file, void *into, unsigned long size) { return Result(Call(READ, file, (long)into, (long)size, 0, 0, 0)); }

long write(int file, const void *from, unsigned long size) { return Result(Call(WRITE, file, (long)from, (long)size, 0, 0, 0)); }

int pipe2(int *ends, int flags) { return (int)Result(Call(PIPE, (long)ends, flags, 0, 0, 0, 0)); }

int epoll_create1(int flags) { return (int)Result(Call(EPOLL_CREATE, flags, 0, 0, 0, 0, 0)); }

int epoll_ctl(int epoll, int order, int file, void *event)
{
    return (int)Result(Call(EPOLL_CONTROL, epoll, order, file, (long)event, 0, 0));
}

int epoll_wait(int epoll, void *events, int most, int limit)
{
    return (int)Result(Call(EPOLL_WAIT, epoll, (long)events, most, limit, 0, 0));
}

int timerfd_create(int clock, int flags) { return (int)Result(Call(TIMER_CREATE, clock, flags, 0, 0, 0, 0)); }

// La llamada antigua, con los tiempos de 32 bits. Quien la busca por su nombre en Alpine recibe la que lleva el 64.
int timerfd_settime(int timer, int flags, const void *next, void *before)
{
    return (int)Result(Call(TIMER_SET, timer, flags, (long)next, (long)before, 0, 0));
}

int __timerfd_settime64(int, int, const void *, void *) __attribute__((alias("timerfd_settime")));

int munmap(void *address, unsigned long length)
{
    return Call(UNMAP, (long)address, (long)length, 0, 0, 0, 0) == 0 ? 0 : -1;
}
