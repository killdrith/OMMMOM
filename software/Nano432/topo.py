from pathlib import Path
import struct,io,lzma,collections
m=Path('../Control432/mouse.bin').read_bytes()
files=sorted(p for p in Path('../App432').iterdir() if p.suffix not in ('.pdb','.txt'))
a=b''.join(p.read_bytes() for p in files)
def var(buf,n):
 n=n*2 if n>=0 else -n*2-1
 while n>=128:buf.append(128+n%128);n>>=7
 buf.append(n)
def pack(scale):
 s=io.BytesIO(m)
 q=bytearray()
 idx=bytearray()
 flags=bytearray()
 while s.tell()<len(m):
  n=struct.unpack('<I',s.read(4))[0]
  flags.extend(struct.pack('<i',n))
  points=list(struct.iter_unpack('<fff',s.read(12*n)))

  triangles=[points[i:i+3] for i in range(0,n,3)]
  edges={}
  for i,t in enumerate(triangles):
   for j in range(3):edges[t[j],t[(j+1)%3]]=i,t[(j+2)%3]
  seen={};queue=collections.deque();done=set()
  def point(v,pred=(0,0,0)):
   if v in seen:
    var(idx,len(seen)-seen[v]);return
   var(idx,0)
   seen[v]=len(seen)
   for x,y in zip(v,pred):
    if scale:var(q,round(x*scale)-round(y))
    else:var(q,struct.unpack('<i',struct.pack('<f',x))[0]-struct.unpack('<i',struct.pack('<f',y))[0])
  for i,t in enumerate(triangles):
   if i in done:continue
   done.add(i)
   u,v,w=t
   point(u);point(v,[round(x*scale) for x in u]);point(w,[round(x*scale) for x in v])
   queue.extend([(v,u,w),(w,v,u),(u,w,v)])
   while queue:
    u,v,w=queue.popleft()
    edge=edges.get((u,v))
    if not edge or edge[0] in done:flags.append(0);continue
    k,x=edge;done.add(k);flags.append(1)
    point(x,tuple(round(l*scale)+round(r*scale)-round(b*scale) for l,r,b in zip(u,v,w)))
    queue.extend([(x,v,u),(u,x,v)])
 return flags,idx,q
for scale in (0,1000):
 f,i,q=pack(scale)
 data=a.replace(m,f+i+q)
 print(scale,*[len(lzma.compress(x)) for x in (f,i,q,data)])
 Path(str(scale)+'.dat').write_bytes(data)
