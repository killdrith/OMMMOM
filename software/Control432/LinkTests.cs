using System;
using System.IO;
using System.Linq;
static class LinkTests{
 public static void Run(Profile p){
  byte[] live=Firmware.Encode(new Profile()),stage=null;
  bool temp=false,damage=false;
  byte[] Send(byte op,int off,byte[] d){
   var r=new byte[10];
   if(op==2)stage=new byte[off];
   if(op==3)d.CopyTo(stage,off);
   if(op==4){if(Firmware.Crc(stage)!=BitConverter.ToUInt32(d))throw new Exception();live=stage;temp=off==0;}
   if(op==5){Array.Copy(live,off,r,0,Math.Min(10,live.Length-off));if(damage)r[0]^=1;return r;}
   BitConverter.GetBytes(Firmware.Crc(live)).CopyTo(r,0);
   BitConverter.GetBytes((ushort)live.Length).CopyTo(r,4);
   r[6]=(byte)(temp?1:0);r[7]=3;return r;
  }
  foreach(bool save in new[]{false,true}){
   var q=Firmware.Transfer(Send,p,save,false,_=>{});
   if(q.temporary==save||Library.Json(p)!=Library.Json(q.profile))throw new Exception("Profile mismatch");
  }
  damage=true;
  try{Firmware.Transfer(Send,null,false,false,_=>{});throw new Exception("Accepted damaged read");}
  catch(IOException){}
 }
}
