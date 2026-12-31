using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using Microsoft.Win32;
static partial class Firmware {
 static int Usage(int v){
  if(v>=65&&v<=90)return v-65+4;
  if(v>=49&&v<=57)return v-49+30;
  if(v>=112&&v<=123)return v-112+58;
  if(v>=124&&v<=135)return v-124+104;
  return v switch{
   48=>39,13=>40,27=>41,8=>42,9=>43,32=>44,189=>45,187=>46,219=>47,221=>48,
   192=>53,188=>54,190=>55,191=>56,20=>57,45=>73,36=>74,33=>75,46=>76,35=>77,34=>78,
   39=>79,37=>80,40=>81,38=>82,
   1=>120,2=>121,4=>122,5=>123,6=>124,
   // Keyboard usages 0x46-0x48. Action 131 sets the left GUI modifier bit.
   44=>70,145=>71,19=>72,
   17=>128,16=>129,18=>130,91=>131,
   175=>136,174=>137,173=>138,179=>139,176=>140,177=>141,166=>142,167=>143,
   _=>throw new Exception("Unsupported key "+v)
  };
 }
 public static byte[] ProgramFor(Profile p){
  p.Validate();
  // Leave the original nine-program layout intact when all wheel actions are native.
  int slots=p.Wheel.All(a=>a=="Original")?9:12;
  var table=new byte[4096*slots];
  for(int i=0;i<slots;i++){
   int baseAt=4096*i;
   int count=0;
   void Step(int op,int val){
    if(count>=1023)throw new Exception("Shorten the assigned macro.");
    int k=baseAt+4+count++*4;
    table[k]=(byte)op;
    if(op==0){table[k+2]=(byte)val;table[k+3]=(byte)(val>>8);}
    else table[k+1]=(byte)val;
   }
   string a=p[i];
   if(a=="Original"){
    if(i<9)Step(1,104+i);
    else table[baseAt]=2;
   }
   else if(a.StartsWith("Macro · ")){
    table[baseAt]=1;
    foreach(var (cmd,keys,ms) in Profile.Parse(p.Macros[a[8..]])){
     if(cmd=="wait"){Step(0,ms);continue;}
     if(cmd!="up")foreach(int k in keys)Step(1,Usage(k));
     if(cmd=="tap")Step(0,30);
     if(cmd!="down")foreach(int k in keys.Reverse())Step(2,Usage(k));
     Step(0,Math.Max(6,1000/p.Hz+1));
    }
   }else if(a!="Disabled"){
    var chord=Profile.Chord(a);
    foreach(int k in chord)Step(1,Usage(k));
    // A wheel detent has no physical release. Send one timed tap per step.
    if(i==9||i==10){
     table[baseAt]=1;
     int gap=Math.Max(8,1000/p.Hz+2);
     Step(0,gap);
     foreach(int k in chord.Reverse())Step(2,Usage(k));
     Step(0,gap);
    }
   }
   table[baseAt+1]=(byte)count;table[baseAt+2]=(byte)(count>>8);
  }
  return table;
 }
 static void Patch(byte[] data,byte[] code,string name,byte[] value){
   var marker=Encoding.ASCII.GetBytes(name);
   int i=code.AsSpan().IndexOf(marker);
   if(i<0||code.AsSpan().LastIndexOf(marker)!=i||code.AsSpan(i+marker.Length,value.Length).IndexOfAnyExcept((byte)0)>=0)throw new Exception("Invalid template for "+name);
   for(int j=0;j<value.Length;j++)data[Index(i+marker.Length+j)]=value[j];
 }
 public static (byte[],byte[]) Pair(){
  byte[] key=RandomNumberGenerator.GetBytes(32);
  return (Build("tx.uf2",key),Build("rx.uf2",key));
 }
}
partial class Main {
 void ExportPair(){
  var folder=new OpenFolderDialog{Title="Choose a private PC folder for the new matched pair"};
  if(folder.ShowDialog()!=true)return;
  if(new DriveInfo(Path.GetPathRoot(folder.FolderName)).DriveType==DriveType.Removable)throw new Exception("Choose a local PC folder.");
  var (tx,rx)=Firmware.Pair();
  var path=Path.Combine(folder.FolderName,"OMMMOM-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
  if(Directory.Exists(path))throw new Exception("Please retry in one second.");
  Directory.CreateDirectory(path);
  File.WriteAllBytes(Path.Combine(path,"Mouse-TX-4.7.4.uf2"),tx);
  File.WriteAllBytes(Path.Combine(path,"Receiver-RX-4.5.uf2"),rx);
  File.WriteAllText(Path.Combine(path,"Read first.txt"),"Experimental matched firmware for the two project Pro Micros. Keep both files private. Each export has a new shared key. Flash Receiver-RX only to the dongle and Mouse-TX only to the mouse. Power cycle both. To roll back use the original RX 3.4 and TX 3.3 files. Use Device in Control to apply or save wirelessly.");
  Status("Saved the pair in "+path);
  System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
 }
}
