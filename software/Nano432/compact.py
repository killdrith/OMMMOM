from pathlib import Path
import shutil
d=Path('Control')
d.mkdir(exist_ok=True)
for f in Path('../Control432').iterdir():
 if f.is_file():shutil.copy(f,d)
s=Path('topo.py').read_text().split('for scale in (0,1000)')[0]
exec(s)
f,i,q=pack(100)
Path('raw.bin').write_bytes(struct.pack('<ii',len(f),len(i))+f+i+q)
b=(d/'mouse.ico').read_bytes()
sizes=[16,32]
table=bytearray(struct.pack('<HHH',0,1,len(sizes)))
payload=bytearray()
for j in range(b[4]):
 meta=b[6+16*j:22+16*j]
 if meta[0] not in sizes:continue
 n,off=struct.unpack_from('<II',meta,8)
 table+=meta[:12]+struct.pack('<I',6+16*len(sizes)+len(payload))
 payload+=b[off:off+n]
(d/'mouse.ico').write_bytes(table+payload)
p=d/'Model.cs'
t=p.read_text()
t=t.replace('using var f=new BinaryReader(Assembly','using var f=new BinaryReader(UnpackMesh(Assembly').replace('EndsWith("mouse.bin"))));','EndsWith("mouse.bin")))));')
p.write_text(t)

p=d/'Control.csproj'
p.write_text(p.read_text().replace('<Resource Include="Head.png"/>',''))
p=d/'Main.xaml'
p.write_text(p.read_text().replace('Source="Head.png"','Source="mouse.ico"'))
