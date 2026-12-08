import struct, sys
from minidump.minidumpfile import MinidumpFile

p = sys.argv[1]
BASE = 0x7FF6E0220000
SIZE = 0xE555000
TARGET_TID = int(sys.argv[2]) if len(sys.argv) > 2 else None

mf = MinidumpFile.parse(p)
fh = mf.file_handle

# Build list of (start, rva, size) memory segments
segs = []
for s in (mf.memory_segments_64.memory_segments if mf.memory_segments_64 else
          mf.memory_segments.memory_segments):
    segs.append((s.start_virtual_address, s.start_file_address, s.size))

def read_at(addr, size):
    for sa, fo, sz in segs:
        if sa <= addr and addr + size <= sa + sz:
            fh.seek(fo + (addr - sa))
            return fh.read(size)
    return None

# Find target thread; default to exception thread
ex_rec = mf.exception.exception_records[0]
def vv(x): return getattr(x, 'value', x)
ex_tid = ex_rec.ThreadId
tid = TARGET_TID or ex_tid
print('scanning thread', tid, '(exception thread =', ex_tid, ')')

# RSP from thread context
tc_loc = ex_rec.ThreadContext if tid == ex_tid else None
if tc_loc is None:
    for t in mf.threads.threads:
        if t.ThreadId == tid:
            tc_loc = t.ThreadContext
            break
raw = read_at(tc_loc.Rva + 0, tc_loc.DataSize) if tc_loc else None
# tc_loc.Rva is a file RVA not a memory addr; read directly
fh.seek(tc_loc.Rva)
tc = fh.read(tc_loc.DataSize)
RSP = struct.unpack_from('<Q', tc, 0x98)[0]
RIP = struct.unpack_from('<Q', tc, 0xF8)[0]
RBP = struct.unpack_from('<Q', tc, 0xA0)[0]
print('RSP=%016X RBP=%016X RIP=%016X' % (RSP, RBP, RIP))

# Linear stack scan for AOCClient code addrs
data = read_at(RSP, 0x4000)
if not data:
    # try smaller
    for n in (0x2000, 0x1000, 0x800, 0x400, 0x200, 0x100):
        data = read_at(RSP, n)
        if data: break
print('stack bytes read:', len(data) if data else 0)
if data:
    print('return-address candidates (rsp+off -> RVA):')
    for off in range(0, len(data) - 8, 8):
        q = struct.unpack_from('<Q', data, off)[0]
        if BASE <= q < BASE + SIZE:
            print('  rsp+0x%04X -> 0x%X (IDA 0x%X)' % (off, q - BASE, 0x140000000 + q - BASE))
