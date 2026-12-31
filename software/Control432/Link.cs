using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using static System.Buffers.Binary.BinaryPrimitives;

static partial class Firmware {
 public static byte[] Encode(Profile p){
  p.Validate();
  var table=ProgramFor(p);
  var json=JsonSerializer.SerializeToUtf8Bytes(p);
  if(p.Dpi%50!=0)throw new Exception("Choose DPI in steps of 50.");
  using var stream=new MemoryStream();
  using var w=new BinaryWriter(stream);
  w.Write(0x344d4d4f);w.Write((ushort)p.Dpi);w.Write((ushort)p.Hz);
  w.Write((ushort)(json.Length+8));w.Write((ushort)1);w.Write(json);
  foreach(int seconds in p.SleepSeconds)w.Write((ushort)seconds);
  for(int j=0;j<table.Length;j+=4096)w.Write(table,j,4+4*BitConverter.ToUInt16(table,j+1));
  if(stream.Length>16352)throw new Exception("Profile exceeds 16,352 bytes. Remove unused macros or shorten them.");
  return stream.ToArray();
 }
 public static Profile Decode(byte[] b){
  int n=BitConverter.ToUInt16(b,8);
  int format=BitConverter.ToUInt16(b,10);
  if(format>1||n<2+8*format||12+n>b.Length)throw new IOException("Invalid mouse profile header.");
  var p=JsonSerializer.Deserialize<Profile>(b.AsSpan(12,n-8*format));
  int[] times=format==0?new Profile().SleepSeconds:Enumerable.Range(0,4).Select(i=>(int)BitConverter.ToUInt16(b,12+n-8+i*2)).ToArray();
  if(!times.SequenceEqual(p.SleepSeconds))throw new IOException("Sleep times differ from the profile.");
  var check=Encode(p);
  if(!b.AsSpan(0,8).SequenceEqual(check.AsSpan(0,8))||
     !b.AsSpan(12+n).SequenceEqual(check.AsSpan(12+BitConverter.ToUInt16(check,8))))
    throw new Exception("Mouse actions differ from the profile. Check the firmware version.");
  return p;
 }
 public static uint Crc(byte[] bytes){
  uint c=uint.MaxValue;
  foreach(byte b in bytes){c^=b;for(int i=0;i<8;i++)c=(c>>1)^((c&1)==0?0u:0xedb88320u);}
  return ~c;
 }
 public delegate byte[] Command(byte op,int offset,byte[] data);
 public static (Profile profile,bool temporary) Transfer(Command send,Profile update,bool save,bool revert,Action<string> progress){
  byte[] info=send((byte)(revert?6:1),0,null);
  byte[] target=null;
  if(update!=null){
   if(save&&info[7]==0)throw new IOException("Storage unavailable. Try a temporary profile.");
   if(info[7]==1)throw new IOException("Update Mouse TX to 4.5 before sending sleep settings. Keep Receiver 4.3.");
   target=Encode(update);
   var crc=BitConverter.GetBytes(Crc(target));
   send(2,target.Length,crc);
   for(int i=0;i<target.Length;i+=12){
    if(i%120==0)progress($"Sending   {100*i/target.Length}%");
    send(3,i,target[i..Math.Min(i+12,target.Length)]);
   }
   progress(save?"Writing to flash…":"Applying…");
   info=send(4,save?1:0,crc);
   if((info[6]!=0)==save)throw new IOException("Unexpected storage status.");
  }
  int size=BitConverter.ToUInt16(info,4);
  if(size<48||size>16352)throw new IOException("Unexpected profile size.");
  byte[] b=new byte[size];
  for(int i=0;i<size;i+=10){
   if(i%100==0)progress($"Reading back   {100*i/size}%");
   send(5,i,null).AsSpan(0,Math.Min(10,size-i)).CopyTo(b.AsSpan(i));
  }
  if(Crc(b)!=BitConverter.ToUInt32(info)||target!=null&&!target.SequenceEqual(b))
    throw new IOException("Readback mismatch. Read the mouse again to check the active profile.");
  return (Decode(b),info[6]!=0);
 }
}
partial class Main {
 [DllImport("hid.dll")]static extern void HidD_GetHidGuid(out Guid g);
 [DllImport("cfgmgr32.dll")]static extern uint CM_Get_Device_Interface_List_SizeW(out uint n,ref Guid g,IntPtr id,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern uint CM_Get_Device_Interface_ListW(ref Guid g,IntPtr id,[Out]char[] paths,uint n,uint flags);
 [DllImport("hid.dll")]static extern byte HidD_GetPreparsedData(SafeFileHandle h,out IntPtr p);
 [DllImport("hid.dll")]static extern byte HidD_FreePreparsedData(IntPtr p);
 [DllImport("hid.dll")]static extern int HidP_GetCaps(IntPtr p,[Out]ushort[] caps);
 [DllImport("hid.dll")]static extern byte HidD_GetFeature(SafeFileHandle h,[In,Out]byte[] b,int n);
 [DllImport("hid.dll")]static extern byte HidD_SetFeature(SafeFileHandle h,byte[] b,int n);
 static bool Query(SafeFileHandle h,byte[] r){
  r[0]=4;
  return HidD_GetFeature(h,r,32)!=0&&r.AsSpan(0,4).SequenceEqual("\u0004OM4"u8);
 }
 static SafeFileHandle OpenLink(){
  HidD_GetHidGuid(out Guid g);
  if(CM_Get_Device_Interface_List_SizeW(out uint n,ref g,IntPtr.Zero,0)!=0)throw new IOException("Unable to enumerate HID devices.");
  var buf=new char[n];
  if(CM_Get_Device_Interface_ListW(ref g,IntPtr.Zero,buf,n,0)!=0)throw new IOException("USB devices changed. Try again.");
  SafeFileHandle match=null;
  foreach(var path in new string(buf).Split('\0')){
   if(!path.Contains("vid_2fe3&pid_0001",StringComparison.OrdinalIgnoreCase))continue;
   using var h=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
   if(h.IsInvalid||HidD_GetPreparsedData(h,out var p)==0)continue;
   var caps=new ushort[32];
   try{if(HidP_GetCaps(p,caps)!=0x110000||caps[1]!=0xff42||caps[0]!=1||caps[4]!=32)continue;}
   finally{HidD_FreePreparsedData(p);}
   var probe=new byte[32];
   if(!Query(h,probe))continue;
   if(probe[25]!=0)throw new IOException("Receiver startup failed at stage "+probe[25]+".");
   if(match!=null){match.Dispose();throw new IOException("Connect only one OMMMOM receiver.");}
   match=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
  }
  return match??throw new IOException("No v4 receiver answered. Plug in the paired dongle or complete setup below.");
 }
 static byte[] Exchange(SafeFileHandle h,byte op,int offset,byte[] payload){
  var q=new byte[32];"\u0004OM4"u8.CopyTo(q);
  RandomNumberGenerator.Fill(q.AsSpan(4,4));q[8]=op;WriteUInt16LittleEndian(q.AsSpan(9),(ushort)offset);
  payload?.CopyTo(q,11);
  if(HidD_SetFeature(h,q,32)==0)throw new IOException("USB command failed.");
  long end=Environment.TickCount64+5500;
  var r=new byte[32];
  do{
   Thread.Sleep(4);
   if(!Query(h,r))throw new IOException("Receiver disconnected or USB read failed.");
   if(!r.AsSpan(4,7).SequenceEqual(q.AsSpan(4,7))||r[23]==1)continue;
   if(r[23]==0)return r[11..21];
   if(r[23]==39&&op==1&&offset>=0x7a30&&offset<0x7a36)return new byte[10];
   throw new IOException(r[23] switch{
    3=>"Transfer out of order. Retry.",4=>"Mouse rejected the profile or checksum.",
    5=>"Flash verification failed or storage is occupied.",6=>"Sensor could not verify DPI.",
    9=>"Mouse timed out. Check power and pairing.",10=>"Mouse restarted. Try again.",
    24 or 25 or 37=>"No writable profile slot. Open Device and choose Check storage.",
    2 when op==1 && offset>=0x7a30=>"Freeing space requires Mouse TX 4.7.1. Keep receiver 4.3.",
    38=>"Could not read mouse storage. Reconnect the mouse and try again.",
    39=>"Storage changed or is busy. Run the check again before repairing.",
    40=>"The mouse could not erase damaged data. Keep your backup.",
    41=>"The mouse could not verify the erased area. Keep your backup.",
    >=20 and <=36=>"Mouse storage error "+r[23]+". Open Device and choose Check storage.",
    _=>"Receiver error "+r[23]});
  }while(Environment.TickCount64<end);
  throw new IOException("No confirmation. Read the mouse before retrying.");
 }
}
