"""r146 BodySync-crash triage: parse a UE4SS minidump's Exception stream and map
the faulting address + accessed address onto module+offsets from the ModuleList.

Usage:  python -I -X utf8 r146_dump_triage.py <path-to.dmp>

Pure struct parsing of the Microsoft minidump format (streams: 3 ThreadList,
4 ModuleList, 6 Exception). No external deps.
"""
import struct
import sys

STREAM_NAMES = {3: "ThreadList", 4: "ModuleList", 5: "MemoryList", 6: "Exception",
                7: "SystemInfo", 15: "ThreadNames"}


def read_string(data: bytes, rva: int) -> str:
    (ln,) = struct.unpack_from("<I", data, rva)
    return data[rva + 4: rva + 4 + ln].decode("utf-16-le", "replace")


def main(path: str) -> None:
    data = open(path, "rb").read()
    sig, _, n_streams, dir_rva = struct.unpack_from("<4sIII", data, 0)
    if sig != b"MDMP":
        sys.exit(f"not a minidump (sig={sig!r})")
    streams = {}
    for i in range(n_streams):
        stype, dsz, drva = struct.unpack_from("<III", data, dir_rva + i * 12)
        streams.setdefault(stype, (dsz, drva))
    print("streams: " + ", ".join(f"{STREAM_NAMES.get(t, t)}({sz})" for t, (sz, _) in sorted(streams.items())))

    # ---- modules
    modules = []  # (base, size, name)
    if 4 in streams:
        dsz, drva = streams[4]
        (count,) = struct.unpack_from("<I", data, drva)
        # MINIDUMP_MODULE is 108 bytes on disk (VS_FIXEDFILEINFO=52 + 8+8+4 + padding to 108).
        stride = None
        for cand in (108, 96, 92):
            try:
                base, size = struct.unpack_from("<QI", data, drva + 4)
                name_rva, = struct.unpack_from("<I", data, drva + 4 + 16)
                nm = read_string(data, name_rva)
                if size and 0x1000 <= size <= 0x80000000 and "\\" in nm:
                    stride = cand
                    break
            except Exception:
                continue
        if stride is None:
            stride = 108
        for i in range(count):
            off = drva + 4 + i * stride
            base, size = struct.unpack_from("<QI", data, off)
            name_rva, = struct.unpack_from("<I", data, off + 16)
            try:
                nm = read_string(data, name_rva)
            except Exception:
                nm = "?"
            modules.append((base, size, nm))
    print(f"modules: {len(modules)}")
    for base, size, nm in sorted(modules):
        print(f"  0x{base:016X} size 0x{size:8X}  {nm!r}")

    def find_mod(addr: int):
        for base, size, nm in modules:
            if base <= addr < base + size:
                return base, size, nm
        return None

    # ---- exception stream (may be >1 for chained dumps; dump all)
    if 6 not in streams:
        print("NO Exception stream (dump may be non-exception or truncated)")
        return
    dsz, drva = streams[6]
    # MINIDUMP_EXCEPTION_STREAM: ThreadId u32, align u32, ExceptionRecord{ Code u32, Flags u32,
    #   Record u64, Address u64, nParams u32, align u32, Info[15] u64 } (152), ThreadContext LOCDESC(8)
    rec_sz = 8 + 152 + 8
    n = dsz // rec_sz
    for i in range(n):
        off = drva + i * rec_sz
        tid = struct.unpack_from("<I", data, off)[0]
        code, flags = struct.unpack_from("<II", data, off + 8)
        addr, = struct.unpack_from("<Q", data, off + 24)
        nparams, = struct.unpack_from("<I", data, off + 32)
        info = struct.unpack_from("<15Q", data, off + 40)
        print(f"\nexception[{i}] thread={tid} code=0x{code:08X} flags=0x{flags:08X} "
              f"nparams={nparams}")
        m = find_mod(addr)
        if m:
            print(f"  faulting addr 0x{addr:016X} = {m[2].split(chr(92))[-1]} + 0x{addr - m[0]:X}"
                  f"   (module base 0x{m[0]:X}, size 0x{m[1]:X})")
        else:
            print(f"  faulting addr 0x{addr:016X} = NOT IN ANY LISTED MODULE")
        if code == 0xC0000005 and nparams >= 2:
            kind = {0: "READ", 1: "WRITE", 8: "DEP-EXEC"}.get(info[0], str(info[0]))
            am = find_mod(info[1])
            tgt = f" = {am[2].split(chr(92))[-1]} + 0x{info[1] - am[0]:X}" if am else ""
            print(f"  ACCESS VIOLATION {kind} of 0x{info[1]:016X}{tgt}")
        for p in range(min(nparams, 15)):
            if p not in (0, 1) and info[p]:
                pm = find_mod(info[p])
                extra = f" = {pm[2].split(chr(92))[-1]} + 0x{info[p] - pm[0]:X}" if pm else ""
                print(f"  info[{p}] 0x{info[p]:016X}{extra}")

        # ---- thread name
        if 15 in streams:
            dsz2, drva2 = streams[15]
            off2 = drva2
            while off2 + 12 <= drva2 + dsz2:
                th_id = struct.unpack_from("<I", data, off2)[0]
                ld_sz, ld_rva = struct.unpack_from("<II", data, off2 + 4)
                if th_id == tid and ld_rva:
                    print(f"  crashed thread name: {read_string(data, ld_rva)!r}")
                    break
                off2 += 12

        # ---- x64 CONTEXT registers + crude stack scan for module return addresses
        ctx_sz, ctx_rva = struct.unpack_from("<II", data, off + 160)
        if ctx_sz >= 0x108 and ctx_rva:
            regs = {}
            for nm, roff in (("Rax", 0x78), ("Rcx", 0x80), ("Rdx", 0x88), ("Rbx", 0x90),
                             ("Rsp", 0x98), ("Rbp", 0xA0), ("Rsi", 0xA8), ("Rdi", 0xB0),
                             ("R8", 0xB8), ("R9", 0xC0), ("R12", 0xD8), ("R15", 0xF0),
                             ("Rip", 0xF8)):
                regs[nm] = struct.unpack_from("<Q", data, ctx_rva + roff)[0]
            line = "  ".join(f"{k}=0x{v:X}" for k, v in (("Rip", regs["Rip"]), ("Rsp", regs["Rsp"]),
                                                          ("Rbp", regs["Rbp"]), ("Rcx", regs["Rcx"]),
                                                          ("Rdx", regs["Rdx"]), ("R8", regs["R8"])))
            rm = find_mod(regs["Rip"])
            print(f"  {line}" + (f"   Rip={rm[2].split(chr(92))[-1]}+0x{regs['Rip']-rm[0]:X}" if rm else ""))
            print(f"  Rax=0x{regs['Rax']:X} Rbx=0x{regs['Rbx']:X} Rsi=0x{regs['Rsi']:X} "
                  f"Rdi=0x{regs['Rdi']:X} R12=0x{regs['R12']:X} R15=0x{regs['R15']:X}")
            # memory map for stack reads
            ranges = []
            if 5 in streams:
                dsz3, drva3 = streams[5]
                (mc,) = struct.unpack_from("<I", data, drva3)
                for i in range(mc):
                    mr, msz, mrva = struct.unpack_from("<QII", data, drva3 + 4 + i * 16)
                    ranges.append((mr, msz, mrva))

            def read_mem(addr, n=8):
                for mr, msz, mrva in ranges:
                    if mr <= addr and addr + n <= mr + msz:
                        return struct.unpack_from("<" + {4: "I", 8: "Q"}[n], data, mrva + (addr - mr))[0]
                return None

            print("  stack scan (qwords pointing into modules = candidate return addrs):")
            seen = 0
            sp = regs["Rsp"]
            for k in range(0, 0x800, 8):
                try:
                    v = read_mem(sp + k)
                except Exception:
                    break
                if v is None:
                    continue
                m = find_mod(v)
                if m and ("UE4SS" in m[2] or "AOCClient" in m[2] or "cpp20" in m[2] or "UE4SS" not in m[2]):
                    if m and (v & 0xFFFF) != 0:
                        print(f"    RSP+0x{k:03X} -> {m[2].split(chr(92))[-1]:24s} +0x{v - m[0]:X}")
                        seen += 1
                        if seen >= 24:
                            break


if __name__ == "__main__":
    main(sys.argv[1])
