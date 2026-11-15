b=open('D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin','rb').read()
start=4266
# read bits LSB first
bits=[]
for i in range(200):
    idx=start+i
    byte=b[idx//8]
    bit=(byte>>(idx%8))&1
    bits.append(bit)

# first 2 bits
print('first2',bits[0:2])
# decode SIP starting at offset 2
offset=2
value=0
shift=0
group_num=0
while True:
    data=0
    for j in range(7):
        if offset+shift+j >= len(bits):
            break
        data |= bits[offset+shift+j] << j
    cont = bits[offset+shift+7]
    value |= data << shift
    print(f'group {group_num}: data={data}, cont={cont}')
    if cont==0:
        break
    shift +=7
    group_num+=1
    offset+=7+1
print('decoded value',value)
