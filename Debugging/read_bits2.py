b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
def read_bits(start, n):
    bits=[]
    for i in range(n):
        idx=start+i
        byte=b[idx//8]
        bit=(byte>>(idx%8))&1
        bits.append(bit)
    return bits

start=4266
b0=read_bits(start,2)
print('first2',b0)
sip_bits=read_bits(start+2,8)
print('sip_bits',sip_bits)
val=sum((1<<i) for i,bit in enumerate(sip_bits))
print('val',val,hex(val))
