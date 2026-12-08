import sys
from minidump.minidumpfile import MinidumpFile

p = sys.argv[1]
mf = MinidumpFile.parse(p)
r = mf.exception.exception_records[0]
er = r.ExceptionRecord

def v(x):
    return getattr(x, 'value', x)

code = v(er.ExceptionCode)
addr = v(er.ExceptionAddress)
info = [v(x) for x in er.ExceptionInformation]
n = v(er.NumberParameters)

mods = []
for m in mf.modules.modules:
    if m.baseaddress and m.size:
        mods.append((m.baseaddress, m.size, m.name))

def mod_of(a):
    for ba, sz, nm in mods:
        if ba <= a < ba + sz:
            short = nm.replace('\\', '/').split('/')[-1]
            return short, ba, 'RVA+0x%X' % (a - ba)
    return None

print('thread', r.ThreadId, 'code', hex(code))
print('exc_addr', hex(addr) if addr is not None else addr, mod_of(addr) if addr else '')
print('n_args', n, 'info', [hex(x) for x in info[:n]])
if code == 0xC0000005:
    typ = {0: 'READ', 1: 'WRITE', 8: 'DEP-EXEC'}.get(info[0], info[0])
    print('AV', typ, 'FAULT', hex(info[1]), mod_of(info[1]))

# thread context registers (x64): rip at offset 0xF8, rsp 0x98, rbp 0xA0, rcx 0x78, rdx 0x88, r8 0x20
loc = r.ThreadContext
fraw = open(p, 'rb')
fraw.seek(loc.Rva)
tc = fraw.read(loc.DataSize)
import struct
def reg(off):
    return struct.unpack_from('<Q', tc, off)[0]
regs = dict(rax=0x78, rcx=0x80, rdx=0x88, rbx=0x90, rsp=0x98, rbp=0xA0, rsi=0xA8, rdi=0xB0,
            r8=0xB8, r9=0xC0, r10=0xC8, r11=0xD0, r12=0xD8, r13=0xE0, r14=0xE8, r15=0xF0, rip=0xF8)
# NOTE: correct x64 CONTEXT offsets:
regs = dict(rax=0x78, rcx=0x80, rdx=0x88, rbx=0x90, rsp=0x98, rbp=0xA0, rsi=0xA8, rdi=0xB0,
            r8=0xB8, r9=0xC0, r10=0xC8, r11=0xD0, r12=0xD8, r13=0xE0, r14=0xE8, r15=0xF0, rip=0xF8)
print('ctx len', len(tc))
for name, off in sorted(regs.items(), key=lambda kv: kv[1]):
    val = reg(off)
    print(' %-4s = %016X' % (name, val), mod_of(val) or '')

# AOCClient module base for rebasing
aoc = [m for m in mods if 'AOCClient' in m[2]]
if aoc:
    print('AOCClient base', hex(aoc[0][0]), 'size', hex(aoc[0][1]))
