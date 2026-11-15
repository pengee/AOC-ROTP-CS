b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4266
offset=2+16 # SIP 16 bits
payload_bits=[]
for i in range(88):
    idx=start+offset+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    payload_bits.append(bit)
# convert to bytes
bytes_out=[]
for i in range(0,88,8):
    val=0
    for j in range(8):
        if i+j<88:
            val |= payload_bits[i+j] << j
    bytes_out.append(val)
print('bytes', ' '.join(f'{x:02X}' for x in bytes_out))
# expected
expected=[0x00,0x00,0x00,0x04,0xEE,0x9E,0x04,0x03,0x00,0x00,0x80]
print('expected', ' '.join(f'{x:02X}' for x in expected))
print('match', bytes_out==expected)
