using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
partial class Main {
 // Decode indexed faces. Each shared vertex is stored as integer deltas at 0.01 mm precision.
 static MemoryStream UnpackMesh(Stream source){
  using var br=new BrotliStream(source,CompressionMode.Decompress);
  using var input=new MemoryStream();
  br.CopyTo(input);
  var data=input.GetBuffer();
  int flag=8, index=flag+BitConverter.ToInt32(data,0), coord=index+BitConverter.ToInt32(data,4);
  int ReadDelta(ref int pos){
   ulong v=0;
   for(int shift=0;shift<=28;shift+=7){
    byte b=data[pos++];v|=(ulong)(b&127)<<shift;
    if(b<128)return unchecked((int)(v>>1))^-(int)(v&1);
   }
   throw new InvalidDataException();
  }
  float Component(double prediction)=>(float)(prediction+ReadDelta(ref coord));
  var result=new MemoryStream();
  using var writer=new BinaryWriter(result,System.Text.Encoding.UTF8,true);
  for(int part=0;part<16;part++){
   int count=BitConverter.ToInt32(data,flag);flag+=4;writer.Write(count);
   var known=new List<(float x,float y,float z)>();
   var edges=new Queue<(int,int,int)>();
   int Point(int a=-1,int b=-1,int c=-1){
    int back=ReadDelta(ref index);
    if(back!=0)return known.Count-back;
    (float x,float y,float z) u=a<0?default:known[a],v=b<0?default:known[b],w=c<0?default:known[c];
    known.Add((Component((double)u.x+v.x-w.x),Component((double)u.y+v.y-w.y),Component((double)u.z+v.z-w.z)));
    return known.Count-1;
   }
   void Emit(int i){var p=known[i];writer.Write(p.x/100f);writer.Write(p.y/100f);writer.Write(p.z/100f);count--;}
   while(count>0){
    int a=Point(),b=Point(a),c=Point(b);
    Emit(a);Emit(b);Emit(c);
    edges.Enqueue((b,a,c));edges.Enqueue((c,b,a));edges.Enqueue((a,c,b));
    while(edges.TryDequeue(out var edge)){
     if(data[flag++]==0)continue;
     var (u,v,w)=edge;
     int x=Point(u,v,w);
     Emit(u);Emit(v);Emit(x);
     edges.Enqueue((x,v,u));edges.Enqueue((u,x,v));
    }
   }
   if(count!=0)throw new InvalidDataException();
  }
  result.Position=0;
  return result;
 }
}

