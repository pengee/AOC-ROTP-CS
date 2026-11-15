b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4372
# compute SIP start offset
offset=2+128+1+1+128+1
print('offset',offset)
bits=[]
for i in range(20):
    idx=start+offset+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    bits.append(bit)
print(bits[:16])
# decode cont first
val=0
shift=0
pos=0
while True:
    cont=bits[pos]
    data=0
    for j in range(7):
        data |= bits[pos+1+j] << j
    print('group',pos,'cont',cont,'data',data)
    val |= data << shift
    if cont==0:
        break
    shift+=7
    pos+=8
print('decoded',val)
