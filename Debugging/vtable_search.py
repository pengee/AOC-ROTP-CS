import traceback

try:
    import idaapi
    import idc
    import ida_bytes
    import idautils
    import struct

    TS = TE = RS = RE = None

    for ea in idautils.Segments():
        nm = idc.get_segm_name(ea)
        seg = idaapi.getseg(ea)
        ty = seg.type

        if ty == 2 and TS is None:
            TS, TE = ea, seg.end_ea

        if nm in (".rdata", ".rodata") and RS is None:
            RS, RE = ea, seg.end_ea

    print(
        "text %s..%s rdata %s..%s"
        % (hex(TS), hex(TE), hex(RS), hex(RE))
    )

    CHUNK = 0x20000
    pos = RS
    cands = []

    while pos < RE:
        n = min(CHUNK, RE - pos)
        d = ida_bytes.get_bytes(pos, n)

        if d:
            m = n - (n % 8)
            q = struct.unpack("<%dQ" % (m // 8), d[:m])

            for i in range(len(q) - 70):
                s48 = q[i + 48]

                if not (TS <= s48 < TE):
                    continue

                s9 = q[i + 9]
                s49 = q[i + 49]
                s50 = q[i + 50]
                s51 = q[i + 51]
                s69 = q[i + 69]

                if (
                    (TS <= s9 < TE)
                    and (TS <= s49 < TE)
                    and (TS <= s50 < TE)
                    and (TS <= s51 < TE)
                    and (TS <= s69 < TE)
                ):
                    cands.append(
                        (
                            pos + i * 8,
                            s9,
                            s48,
                            s49,
                            s50,
                            s51,
                            q[i + 64],
                            s69,
                        )
                    )

        pos += n

    print("candidates:", len(cands))

    for c in cands:
        print(
            "  vtable@%s s9=%s s48=%s s49=%s s50=%s s51=%s s64=%s s69=%s"
            % tuple(hex(x) for x in c)
        )

except Exception:
    traceback.print_exc()