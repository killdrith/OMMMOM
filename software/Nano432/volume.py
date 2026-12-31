import struct
from pathlib import Path
data=Path('CONTROL.ZIP').read_bytes()
assert len(data)<=1427*512
disk=bytearray(1440*512)
disk[:3]=bytes([235,60,144])
disk[3:11]=b'OMMMOM  '
struct.pack_into('<HBHBHHBHHHII',disk,11,512,1,1,2,32,1440,248,5,9,2,0,0)
disk[36]=128;disk[38]=41
disk[39:43]=b'0432'
disk[43:54]=b'OMMMOM     '
disk[54:62]=b'FAT12   '
disk[510:512]=bytes([85,170])
count=(len(data)+511)//512
fat=[4088,4095]+list(range(3,count+2))+[4095,0]
for i in range(0,len(fat)-1,2):
 off=512+i*3//2
 disk[off:off+3]=(fat[i]+4096*fat[i+1]).to_bytes(3,'little')
disk[3072:5632]=disk[512:3072]
off=5632
disk[off:off+12]=b'OMMMOM     '+bytes([8])
off+=32
disk[off:off+12]=b'CONTROL ZIP'+bytes([33])
struct.pack_into('<HHI',disk,off+24,((2026-1980)<<9)+(12<<5)+24,2,len(data))
disk[6656:6656+len(data)]=data
# Synthesize trailing empty sectors to save flash.
Path('volume.img').write_bytes(disk)
with open('rx/src/drive.inc','w') as f:
 for i in range(0,6656+len(data),64):
  f.write(','.join(map(str,disk[i:i+64]))+',\n')
