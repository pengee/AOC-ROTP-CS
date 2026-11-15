b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4266
bits=[]
for i in range(100):
    idx=start+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    bits.append(bit)
offset=2
value=0
shift=0
while True:
    cont=bits[offset+shift]
    data=0
    for j in range(7):
        data |= bits[offset+shift+1+j] << j
    value |= data << shift
    print('cont',cont,'data',data)
    if cont==0:
        break
    shift+=7
    offset+=8
print('value',value)
