using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32.SafeHandles;

partial class Main {

 void SetLights(int mask){
  bool changed=false;
  for(int i=0;i<held.Length;i++){
   bool down=(mask&(1<<i))!=0;
   changed|=held[i]!=down;
   held[i]=down;
  }
  if(changed)ShowKeys();
 }
 Task lightsTask=Task.CompletedTask;
 bool ViewerVisible()=>IsVisible && WindowState!=WindowState.Minimized && !closing && !exitRequested;
 static byte[] ViewerRequest(bool active){
  var data=new byte[32];
  "\u0004OM4"u8.CopyTo(data);
  data[8]=7;data[9]=(byte)(active?1:0);
  return data;
 }
 async Task WatchLights(){
  SafeFileHandle link=null;
  var data=new byte[32];
  long renew=0;
  async Task Release(){
   var old=link;link=null;renew=0;
   if(old==null)return;
   await Task.Run(()=>{
    using(old)HidD_SetFeature(old,ViewerRequest(false),32);
   });
  }
  try{
   while(!closing && !exitRequested){
    if(!ViewerVisible()){
     SetLights(0);
     await Release();
     await Task.Delay(100);continue;
    }
    int mask=0;
    try{
     mask=await Task.Run(()=>{
      link??=OpenLink();
      if(Environment.TickCount64>=renew){
       if(HidD_SetFeature(link,ViewerRequest(true),32)==0)throw new IOException();
       renew=Environment.TickCount64+350;
      }
      if(!Query(link,data))throw new IOException();
      return data[24]!=0&&(data[31]&0x80)!=0?data[30]|((data[31]&63)<<8):0;
     });
    }catch(IOException){link?.Dispose();link=null;renew=0;}
    SetLights(ViewerVisible()?mask:0);
    if(!ViewerVisible())continue;
    await Task.Delay(link==null?500:30);
   }
  }finally{await Release();}
 }
}
