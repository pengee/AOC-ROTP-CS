# Bit-level diff report
Capture: D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\bin\Debug\net9.0\Resources\cs_sulv_pkt21_964.bin
Emit: D:\DEV\AOC\AOC-ROTP-CS\src\Debugging\output\cs_sulv_emit_cs_sulv_pkt21_964.bin
StartBit: 0  V3StartBit: 4140  MaxHandle: 65536

Capture size: 964 bytes
Emit size: 964 bytes

## Full-Payload Bitwise XOR
Comparable bits: 7712 (start 0)
Length mismatch: False (cap 964 vs emit 964)
First diff bit: -1
Total differing bits: 0

## V3 Block Walk + Post-V3 Handle
Capture V3 blocks: 2 (firstPostV3Handle=-1, err=False)
Emit    V3 blocks: 2 (firstPostV3Handle=-1, err=False)

## Per-Block Diff (V3 region)
Block 0: Type=DynamicSubObject StartBit=4140 ConsumedBits=293 PayloadBits=24 ObjectDeleted=False CloseReason=0x00
Block 1: Type=DynamicSubObject StartBit=4433 ConsumedBits=43 PayloadBits=14 ObjectDeleted=False CloseReason=0x00
Block 2: Type=ActorRootNoRepLayout StartBit=4476 ConsumedBits=26 PayloadBits=405322 ObjectDeleted=False CloseReason=0x00
Block 0: Type=DynamicSubObject StartBit=4140 ConsumedBits=293 PayloadBits=24 ObjectDeleted=False CloseReason=0x00
Block 1: Type=DynamicSubObject StartBit=4433 ConsumedBits=43 PayloadBits=14 ObjectDeleted=False CloseReason=0x00
Block 2: Type=ActorRootNoRepLayout StartBit=4476 ConsumedBits=26 PayloadBits=405322 ObjectDeleted=False CloseReason=0x00
Capture V3 blocks parsed: 3
Emit V3 blocks parsed: 3

