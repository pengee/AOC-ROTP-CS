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
# first 2 bits
b0=read_bits(start,2)
print('first2',b0)
# next 8 bits for SIP
sip_bits=read_bits(start+2,8)
val=sum((1<<i) for i,bit in enumerate(sip_bits))
print('sip byte',hex(val),val)
# decode value as val>>1
print('decoded',val>>1)
# read next 88 bits
payload=read_bits(start+2+8,88)
# print first 16 bits
print('payload first 16',payload[:16])
