b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4372
bits=[]
for i in range(40):
    idx=start+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    bits.append(bit)
print(bits[:20])
# first 2 bits
print('header',bits[0],bits[1])
# SIP decode cont first
offset=2
def decode_sip(bits,off):
    val=0
    shift=0
    while True:
        cont=bits[off+shift]
        data=0
        for j in range(7):
            data |= bits[off+shift+1+j] << j
        val |= data << shift
        if cont==0:
            break
        shift+=7
        # Actually need to move offset? Hmm
    return val
# simpler manual
# first group
cont=bits[2]
data=sum(bits[3+ j] << j for j in range(7))
print('group0 cont',cont,'data',data)
# next group
cont2=bits[10]
data2=sum(bits[11+j] << j for j in range(7))
print('group1 cont',cont2,'data',data2)
