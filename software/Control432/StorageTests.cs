using System;
using System.IO;
using System.Linq;

static class StorageTests {
 public static void Run(){
  var dir=Path.GetFullPath("storage-test-"+Guid.NewGuid().ToString("N"));
  bool old=true,damage=false;
  int writes=0;
  var raw=Enumerable.Range(0,16384).Select(i=>(byte)i).ToArray();
  byte[] Send(byte op,int off,byte[] data){
   var result=new byte[10];
   if(old){result[7]=3;return result;}
   int id=off&15;
   if(op!=1||id>5)throw new Exception();
   switch(off>>4){
    case 0x7a0:
     result[0]=(byte)(id==0?3:id==1?1:id==2&&writes==0?2:0);
     result[1]=(byte)(id==1?1:0);
     BitConverter.GetBytes(Firmware.Crc(raw)).CopyTo(result,2);
     result[6]=(byte)id;result[7]=0x47;result[8]=83;result[9]=68;
     break;
    case 0x7a1:
     if(id!=2)throw new Exception();
     int pos=BitConverter.ToUInt16(data);
     Array.Copy(raw,pos,result,0,Math.Min(10,16384-pos));
     if(damage&&pos==0)result[0]++;
     break;
    case 0x7a2:
     if(id!=2||!File.ReadAllBytes(Path.Combine(dir,"slot-2.bin")).SequenceEqual(raw)||
        !data.AsSpan(4).SequenceEqual("REPAIR47"u8)||BitConverter.ToUInt32(data)!=Firmware.Crc(raw))throw new Exception();
     writes++;break;
    default:throw new Exception();
   }
   return result;
  }
  try{Storage.Scan(Send);throw new Exception("Legacy protocol accepted");}catch(IOException){}
  old=false;var scan=Storage.Scan(Send);
  damage=true;
  try{Storage.Repair(Send,scan,dir,_=>{});throw new Exception("Damaged backup accepted");}catch(IOException){}
  if(writes!=0)throw new Exception();
  damage=false;
  Storage.Repair(Send,scan,dir,_=>{});
  if(writes!=1||Storage.Scan(Send).Any(s=>s.Repairable))throw new Exception();
  try{Storage.Repair(Send,scan,dir,_=>{});throw new Exception("Stale scan");}catch(IOException){}
  if(writes!=1)throw new Exception();
  bool cleared=false;
  byte[] Full(byte op,int off,byte[] data){
   if(off==0x7a32){
    var a=new byte[10];BitConverter.GetBytes(Firmware.Crc(raw)).CopyTo(a,0);"BACKUP"u8.CopyTo(a.AsSpan(4));return a;
   }
   if(off==0x7a42){
    if(!data.AsSpan(4).SequenceEqual("FREE471!"u8))throw new Exception();
    cleared=true;return new byte[10];
   }
   var r=Send(op,off,data);
   if(off>=0x7a02&&off<=0x7a05&&!(cleared&&off==0x7a02))r[0]=3;
   return r;
  }
  var full=Storage.Scan(Full);
  if(!Storage.Blocked(full)||Storage.Reclaim(Full,full,dir+"cancel",_=>{},path=>false)||cleared)throw new Exception("Cancellation");
  if(!Storage.Reclaim(Full,full,dir+"confirm",_=>{},path=>File.ReadAllBytes(path).SequenceEqual(raw))||!cleared||Storage.Blocked(Storage.Scan(Full)))throw new Exception("Recovery");
 }
}
