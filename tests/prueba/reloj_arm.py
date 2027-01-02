"""Un reloj imitado: ejecuta el programa ARM de verdad y contesta a lo que pide al núcleo, con las piezas del X04G.

Sirve para ver que el programa hace lo que debe. No dice si el núcleo de Xiaomi responde igual: eso solo lo dice el reloj.
"""
import struct

from unicorn import UC_ARCH_ARM, UC_HOOK_INTR, UC_MODE_ARM, UC_PROT_ALL, Uc, UcError
from unicorn.arm_const import (UC_ARM_REG_C1_C0_2, UC_ARM_REG_C13_C0_3, UC_ARM_REG_FPEXC, UC_ARM_REG_LR, UC_ARM_REG_PC,
                               UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3, UC_ARM_REG_R4, UC_ARM_REG_R5,
                               UC_ARM_REG_R7, UC_ARM_REG_SP)

PAGE = 4096
SCREEN = 0xA0000000
ENOENT, EAGAIN, EEXIST, EINVAL, ENOTTY, ENOSYS = 2, 11, 17, 22, 25, 38
NAMES = {1: "exit", 3: "read", 4: "write", 6: "close", 19: "lseek", 20: "getpid", 45: "brk", 54: "ioctl", 91: "munmap",
         103: "syslog", 114: "wait4", 118: "fsync", 120: "clone", 122: "uname", 125: "mprotect", 146: "writev",
         162: "nanosleep", 168: "poll", 172: "prctl", 174: "rt_sigaction", 175: "rt_sigprocmask", 180: "pread64",
         181: "pwrite64", 21: "mount", 192: "mmap2", 197: "fstat64", 217: "getdents64", 220: "madvise", 221: "fcntl64",
         224: "gettid", 240: "futex", 248: "exit_group", 256: "set_tid_address", 263: "clock_gettime",
         265: "clock_nanosleep", 322: "openat", 323: "mkdirat", 324: "mknodat", 332: "readlinkat", 334: "faccessat",
         336: "ppoll", 338: "set_robust_list", 384: "getrandom", 0xF0005: "set_tls", 0xF0002: "cacheflush",
         186: "sigaltstack", 191: "ugetrlimit", 403: "clock_gettime64", 241: "sched_setaffinity", 242: "sched_getaffinity",
         398: "rseq", 268: "tgkill", 126: "sigprocmask", 199: "getuid32", 201: "geteuid32", 200: "getgid32", 202: "getegid32",
         136: "personality", 157: "sched_getscheduler", 281: "socket", 439: "faccessat2"}


class Finished(Exception):
    """Se ha acabado el tiempo de la prueba."""


class Clock:
    """Las piezas del reloj, y lo que el programa hace con ellas."""

    def __init__(self, recovery, para=bytes(4096), screen_at=0.0, events=(), until=20.0, command_line="", forks_return=0,
                 disks_at=0.0):
        self.disks = {"recovery": bytearray(recovery), "para": bytearray(para)}
        self.until, self.now = until, 1.0
        self.events = sorted(events, key=lambda event: event[0])
        self.screen_at = screen_at
        self.forks_return, self.forks = forks_return, 0
        self.frames, self.writes, self.written_files, self.opened = [], [], {}, []
        self.nodes, self.mounts, self.problems = {"/dev/console": (5, 1), "/dev/null": (1, 3)}, [], []
        self.offset = 0
        self.files = {
            "/proc/cmdline": command_line.encode(), "/proc/loadavg": b"0.10 0.05 0.01 1/80 200\n",
            "/proc/meminfo": b"MemTotal: 1020000 kB\nMemFree: 900000 kB\nMemAvailable:  912345 kB\n",
            "/sys/class/leds/lcd-backlight/max_brightness": b"255\n", "/sys/class/leds/lcd-backlight/brightness": b"0\n",
            "/sys/class/thermal/thermal_zone0/type": b"mtktscpu\n", "/sys/class/thermal/thermal_zone0/temp": b"47300\n",
            "/sys/class/thermal/thermal_zone1/type": b"mtktsbattery\n", "/sys/class/thermal/thermal_zone1/temp": b"25000\n",
            "/sys/class/sensor/m_als_misc/alsactive": b"0\n", "/sys/bus/platform/drivers/als_ps/als": b"132\n",
            "/sys/bus/i2c/drivers/otro/name": b"x\n",
            "/sys/dev/block/179:0/uevent": b"MAJOR=179\nMINOR=0\nDEVNAME=mmcblk0\nDEVTYPE=disk\n",
            "/sys/dev/block/179:8/uevent": b"MAJOR=179\nMINOR=8\nDEVNAME=mmcblk0p8\nDEVTYPE=partition\nPARTN=8\nPARTNAME=recovery\n",
            "/sys/dev/block/179:11/uevent": b"MAJOR=179\nMINOR=11\nDEVNAME=mmcblk0p11\nPARTNAME=para\n",
            "/sys/dev/char/10:130/uevent": b"MAJOR=10\nMINOR=130\nDEVNAME=watchdog\n",
            "/sys/dev/char/13:64/uevent": b"MAJOR=13\nMINOR=64\nDEVNAME=input/event0\n",
            "/sys/dev/char/13:65/uevent": b"MAJOR=13\nMINOR=65\nDEVNAME=input/event1\n",
        }
        # Estas tardan en aparecer, como en el registro del reloj.
        self.later = [(screen_at, "/sys/dev/char/29:0/uevent", b"MAJOR=29\nMINOR=0\nDEVNAME=fb0\n"),
                      (3.5, "/sys/dev/char/13:66/uevent", b"MAJOR=13\nMINOR=66\nDEVNAME=input/event2\n"),
                      (2.0, "/sys/dev/char/13:67/uevent", b"MAJOR=13\nMINOR=67\nDEVNAME=input/event3\n")]
        if disks_at:
            self.later += [(disks_at, name, self.files.pop(name)) for name in [*self.files] if name.startswith("/sys/dev/block/")]
        self.inputs = {64: ("mtk-kpd", 0, 0), 65: ("mtk-pmic-keys", 0, 0), 66: ("mtk-tpd", 800, 480), 67: ("fts_ts", 1080, 1920)}
        self.queues = {minor: bytearray() for minor in self.inputs}
        self.open_files, self.next_file = {}, 3
        self.next_memory = 0x50000000
        self.unknown = set()

    # --- El tiempo ----------------------------------------------------------------------------------------------------

    def advance(self, seconds):
        self.now += seconds
        while self.events and self.events[0][0] <= self.now:
            _, minor, reports = self.events.pop(0)
            for kind, code, value in reports:
                self.queues[minor] += struct.pack("<IIHHi", int(self.now), 0, kind, code, value)
        for item in [item for item in self.later if item[0] <= self.now]:
            self.files[item[1]] = item[2]
            self.later.remove(item)
        if self.now > self.until:
            raise Finished

    # --- El programa --------------------------------------------------------------------------------------------------

    def run(self, program):
        self.cpu = cpu = Uc(UC_ARCH_ARM, UC_MODE_ARM)
        cpu.ctl_set_cpu_model(17)  # Cortex-A15: ARMv7 con NEON, como lo que acepta el núcleo de 32 bits.
        header = struct.unpack_from("<16sHHIIIIIHHHHHH", program)
        if program[:5] != b"\x7fELF\x01" or header[2] != 40 or header[1] != 2:
            raise AssertionError("no es un programa ARM de 32 bits sin partes sueltas")
        entry, table, count = header[4], header[5], header[10]
        for index in range(count):
            kind, offset, address, _, in_file, in_memory, _, _ = struct.unpack_from("<8I", program, table + 32 * index)
            if kind == 3:
                raise AssertionError("necesita un cargador que en el reloj no está")
            if kind == 1:
                self.map(address & -PAGE, (address & PAGE - 1) + in_memory)
                cpu.mem_write(address, program[offset:offset + in_file])
                if offset == 0:
                    headers = address + table
        cpu.mem_map(0x7F000000, 0x800000, UC_PROT_ALL)
        cpu.mem_map(SCREEN, 480 * 4 * 800 * 2, UC_PROT_ALL)
        top = 0x7F7F0000
        cpu.mem_write(top, b"/init\0".ljust(16, b"\0") + bytes(range(16)))
        auxiliary = [(3, headers), (4, 32), (5, count), (6, PAGE), (7, 0), (9, entry), (11, 0), (12, 0), (13, 0), (14, 0),
                     (16, 0x3FB0D7), (23, 0), (25, top + 16), (31, top), (0, 0)]
        words = [1, top, 0, 0] + [word for pair in auxiliary for word in pair]
        stack = (top - 4 * len(words)) & ~7
        cpu.mem_write(stack, struct.pack(f"<{len(words)}I", *words))
        cpu.reg_write(UC_ARM_REG_SP, stack)
        cpu.reg_write(UC_ARM_REG_C1_C0_2, cpu.reg_read(UC_ARM_REG_C1_C0_2) | 0xF << 20)
        cpu.reg_write(UC_ARM_REG_FPEXC, 0x40000000)
        self.failure = None
        cpu.hook_add(UC_HOOK_INTR, self.interrupt)
        try:
            cpu.emu_start(entry, 0xFFFFFFFE)
        except UcError as error:
            raise AssertionError(f"el programa se ha roto en {cpu.reg_read(UC_ARM_REG_PC):#x} "
                                 f"(llamado desde {cpu.reg_read(UC_ARM_REG_LR):#x}): {error}; {self.text_written()}") from error
        if self.failure and not isinstance(self.failure, Finished):
            raise self.failure
        return self

    def map(self, address, length):
        self.cpu.mem_map(address, -(-length // PAGE) * PAGE, UC_PROT_ALL)

    def interrupt(self, cpu, number, _):
        try:
            if number != 2:
                raise AssertionError(f"fallo del programa ({number}) en {cpu.reg_read(UC_ARM_REG_PC):#x}; {self.text_written()}")
            call = cpu.reg_read(UC_ARM_REG_R7)
            values = [cpu.reg_read(register) for register in
                      (UC_ARM_REG_R0, UC_ARM_REG_R1, UC_ARM_REG_R2, UC_ARM_REG_R3, UC_ARM_REG_R4, UC_ARM_REG_R5)]
            name = NAMES.get(call, str(call))
            self.advance(0.00001)
            action = getattr(self, "do_" + name, None)
            if action is None:
                self.unknown.add(name)
            result = -ENOSYS if action is None else action(*values)
            cpu.reg_write(UC_ARM_REG_R0, (result or 0) & 0xFFFFFFFF)
        except Exception as error:
            self.failure = error
            cpu.emu_stop()

    def text_written(self):
        return bytes(self.written_files.get("consola", b"")).decode("utf-8", "replace")

    def text(self, address):
        data = bytearray()
        while (byte := self.cpu.mem_read(address, 1)[0]) and len(data) < 4096:
            data.append(byte)
            address += 1
        return data.decode()

    # --- Lo que se pide al núcleo ---------------------------------------------------------------------------------------

    def _nothing(self, *_):
        return 0

    do_close = do_munmap = do_mprotect = do_prctl = do_rt_sigaction = do_rt_sigprocmask = do_madvise = _nothing
    do_set_robust_list = do_futex = do_sigaltstack = do_cacheflush = do_sigprocmask = _nothing
    do_personality = do_sched_getscheduler = _nothing
    do_getuid32 = do_geteuid32 = do_getgid32 = do_getegid32 = _nothing

    def do_getpid(self, *_):
        return 1

    do_gettid = do_set_tid_address = do_getpid

    def do_set_tls(self, value, *_):
        self.cpu.reg_write(UC_ARM_REG_C13_C0_3, value)

    def do_brk(self, *_):
        return 0

    def do_getrandom(self, address, length, *_):
        self.cpu.mem_write(address, bytes(length))
        return length

    def do_mmap2(self, _address, length, _protection, flags, file, offset):
        if not flags & 0x20:
            if self.open_files[file]["device"] != (29, 0) or length != 480 * 4 * 800 * 2 or offset:
                raise AssertionError("solo se esperaba usar la memoria de la pantalla")
            return SCREEN
        address, size = self.next_memory, -(-length // PAGE) * PAGE
        self.next_memory += size + PAGE
        self.map(address, size)
        return address

    def do_exit_group(self, code, *_):
        raise AssertionError(f"el programa ha terminado ({code}), y no puede: {self.text_written()}")

    do_exit = do_exit_group

    def do_tgkill(self, *_):
        raise AssertionError("el programa se ha rendido: " + self.text_written())

    def do_clone(self, *_):
        self.forks += 1
        return self.forks_return

    def do_wait4(self, _process, status, *_):
        self.cpu.mem_write(status, struct.pack("<I", 11))
        return self.forks_return

    def do_mount(self, source, target, kind, *_):
        self.mounts.append(self.text(target))
        return -22 if self.text(kind) == "pstore" else 0

    def do_mkdirat(self, *_):
        return 0

    def do_mknodat(self, _folder, path, mode, device, *_):
        path = self.text(path)
        if path in self.nodes:
            return -EEXIST
        self.nodes[path] = (device >> 8 & 0xFFF, device & 0xFF | device >> 12 & 0xFFF00)
        if (mode & 0o170000 == 0o060000) != (self.nodes[path][0] == 179):
            raise AssertionError(f"{path} se ha creado con el tipo equivocado")
        return 0

    def do_faccessat(self, _folder, path, *_):
        return 0 if self.text(path) in self.files else -ENOENT

    do_faccessat2 = do_faccessat

    def do_openat(self, _folder, path, flags, *_):
        path = self.text(path)
        self.opened.append(path)
        mounted = {"/proc": "/proc" in self.mounts, "/sys/": "/sys" in self.mounts}
        if not mounted.get(path[:5], True):
            return -ENOENT
        item = {"path": path, "at": 0, "device": self.nodes.get(path), "listed": False, "flags": flags}
        if path not in self.nodes and path not in self.files and not any(name.startswith(path + "/") for name in self.files):
            return -ENOENT
        if item["device"] == (29, 0) and self.now < self.screen_at:
            return -ENOENT
        self.next_file += 1
        self.open_files[self.next_file] = item
        return self.next_file

    def disk(self, item):
        return self.disks[{8: "recovery", 11: "para"}[item["device"][1]]]

    def do_read(self, file, address, length, *_):
        item = self.open_files[file]
        if item["device"] and item["device"][0] == 13:
            queue = self.queues[item["device"][1]]
            if not queue:
                return -EAGAIN
            data = bytes(queue[:length // 16 * 16])
            del queue[:len(data)]
        else:
            source = self.disk(item) if item["device"] else self.files[item["path"]]
            data = bytes(source[item["at"]:item["at"] + length])
            item["at"] += len(data)
        self.cpu.mem_write(address, data)
        return len(data)

    def do_write(self, file, address, length, *_):
        data = bytes(self.cpu.mem_read(address, length))
        if file < 3:
            self.written_files["consola"] = self.written_files.get("consola", b"") + data
            return length
        item = self.open_files[file]
        if item["device"] or item["path"] not in self.files:
            raise AssertionError("escribe donde no debe: " + item["path"])
        self.written_files.setdefault(item["path"], []).append(data)
        return length

    def do_writev(self, file, vector, count, *_):
        total = 0
        for index in range(count):
            address, length = struct.unpack("<II", self.cpu.mem_read(vector + 8 * index, 8))
            total += self.do_write(file, address, length)
        return total

    # En ARM, las posiciones de 64 bits van en los registros 4 y 5.
    def do_pread64(self, file, address, length, _, low, high):
        start = low | high << 32
        data = bytes(self.disk(self.open_files[file])[start:start + length])
        self.cpu.mem_write(address, data)
        return len(data)

    def do_pwrite64(self, file, address, length, _, low, high):
        item, start = self.open_files[file], low | high << 32
        if item["device"] != (179, 8):
            raise AssertionError("escribe en otra partición: " + item["path"])
        self.writes.append((start, length))
        self.disks["recovery"][start:start + length] = self.cpu.mem_read(address, length)
        return length

    def do_fsync(self, *_):
        return 0

    def do_syslog(self, kind, address, length, *_):
        if kind != 3:
            raise AssertionError("el registro del núcleo solo se lee")
        text = b"<5>[    0.000000] Linux version imitado\n"
        self.cpu.mem_write(address, text)
        return len(text)

    def do_fcntl64(self, *_):
        return 0

    def do_fstat64(self, _file, address, *_):
        self.cpu.mem_write(address, bytes(16) + struct.pack("<I", 0o040755) + bytes(84))
        return 0

    def do_getdents64(self, file, address, length, *_):
        item = self.open_files[file]
        if item["listed"]:
            return 0
        item["listed"] = True
        start = len(item["path"]) + 1
        names = {".", ".."} | {name[start:].split("/")[0] for name in self.files if name.startswith(item["path"] + "/")}
        data = b""
        for name in sorted(names):
            size = -(-(19 + len(name) + 1) // 8) * 8
            data += struct.pack("<QqHB", 1, 0, size, 0) + name.encode().ljust(size - 19, b"\0")
        assert len(data) <= length
        self.cpu.mem_write(address, data)
        return len(data)

    def do_ioctl(self, file, request, address, *_):
        device = self.open_files[file]["device"]
        if device == (29, 0):
            return self.screen_request(request, address)
        if device and device[0] == 13:
            name, width, height = self.inputs[device[1]]
            if request & 0xFF00FFFF == 0x80004506:
                self.cpu.mem_write(address, name.encode() + b"\0")
                return len(name) + 1
            if request in (0x80184575, 0x80184576) and width:
                self.cpu.mem_write(address, struct.pack("<6i", 0, 0, width if request == 0x80184575 else height, 0, 0, 0))
                return 0
            return -EINVAL
        return -ENOTTY

    def screen_request(self, request, address):
        if request == 0x4600:
            shape = struct.pack("<8I", 480, 800, 480, 1600, 0, self.offset, 32, 0)
            colors = b"".join(struct.pack("<3I", start, 8, 0) for start in (0, 8, 16, 24))
            self.cpu.mem_write(address, (shape + colors).ljust(160, b"\0"))
        elif request == 0x4602:
            self.cpu.mem_write(address, struct.pack("<16sIIIIIHHHHI", b"mtkfb", 0, 7340032, 0, 0, 2, 1, 1, 0, 0, 1920).ljust(68, b"\0"))
        elif request == 0x4601:
            self.offset = struct.unpack("<I", self.cpu.mem_read(address + 20, 4))[0]
            if self.offset not in (0, 800):
                raise AssertionError(f"enseña una página que no existe ({self.offset})")
            self.frames.append(self.now)
        else:
            raise AssertionError(f"orden de pantalla no esperada: {request:#x}")
        return 0

    def visible(self):
        """Lo que se ve, ya derecho: 800x480 en RGB."""
        raw = self.cpu.mem_read(SCREEN + self.offset * 1920, 480 * 800 * 4)
        picture = bytearray(800 * 480 * 3)
        for channel in range(3):
            plane = raw[channel::4]
            for y in range(480):
                picture[y * 2400 + channel:(y + 1) * 2400:3] = plane[y::480][::-1]
        return bytes(picture)

    def do_clock_gettime(self, _clock, address, *_):
        self.cpu.mem_write(address, struct.pack("<II", int(self.now), int(self.now % 1 * 1e9)))
        return 0

    def do_poll(self, address, count, wait, *_):
        ready, end = 0, self.now + wait / 1000
        while True:
            for index in range(count):
                file, _ = struct.unpack("<ih", self.cpu.mem_read(address + 8 * index, 6))
                has = file >= 0 and bool(self.queues[self.open_files[file]["device"][1]])
                self.cpu.mem_write(address + 8 * index + 6, struct.pack("<h", int(has)))
                ready += has
            if ready or self.now >= end:
                return ready
            self.advance(min(0.01, max(end - self.now, 0.0001)))

    def do_ppoll(self, address, count, timeout, *_):
        seconds, nanoseconds = struct.unpack("<II", self.cpu.mem_read(timeout, 8))
        return self.do_poll(address, count, seconds * 1000 + nanoseconds / 1e6)

    def do_nanosleep(self, address, *_):
        seconds, nanoseconds = struct.unpack("<II", self.cpu.mem_read(address, 8))
        self.advance(seconds + nanoseconds / 1e9)
        return 0

    def do_clock_nanosleep(self, _clock, _flags, address, *_):
        return self.do_nanosleep(address)
