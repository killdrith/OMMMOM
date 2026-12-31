using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

static partial class Firmware {
 static byte[] Magic=Encoding.ASCII.GetBytes("OMMMOMPROFILE001");
 static int Index(int i)=>i/256*512+32+i%256;
 static byte[] Build(string image,byte[] key){
  var asm=Assembly.GetExecutingAssembly();
  using var f=asm.GetManifestResourceStream(asm.GetManifestResourceNames().Single(s=>s.EndsWith(image)));
  byte[] data=new byte[f.Length];f.ReadExactly(data);
  var code=new byte[data.Length/2];
  for(int i=0;i<code.Length;i+=256){
   int b=2*i;
   if(BitConverter.ToUInt32(data,b+12)!=0x26000+i||BitConverter.ToUInt32(data,b+28)!=0xada52840||BitConverter.ToUInt32(data,b+16)!=256)throw new Exception("Unexpected firmware layout");
   Array.Copy(data,b+32,code,i,256);
  }

  Patch(data,code,"OMMMOMPAIRKEY001",key);
  return data;
 }
 public static Profile Read(string path){
  var data=File.ReadAllBytes(path);
  using var code=new MemoryStream();
  for(int b=0;b+512<=data.Length;b+=512){
   int n=BitConverter.ToInt32(data,b+16);if(n>0&&n<=476)code.Write(data,b+32,n);
  }
  var raw=code.ToArray();
  int i=raw.AsSpan().IndexOf(Magic);
  if(i<0||i+24>raw.Length)throw new Exception("This UF2 has no OMMMOM profile.");
  int size=BitConverter.ToInt32(raw,i+20);
  if(size<1||size>16360)throw new Exception("Invalid profile size.");
  var p=JsonSerializer.Deserialize<Profile>(raw.AsSpan(i+24,size));p.Validate();return p;
 }
}
partial class Main {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr a,uint mode,uint flags,IntPtr template);
 [DllImport("kernel32.dll")]static extern bool EscapeCommFunction(SafeFileHandle h,int op);
 [DllImport("kernel32.dll")]static extern bool SetCommTimeouts(SafeFileHandle h,uint[] timeouts);
 [DllImport("kernel32.dll")]static extern bool ReadFile(SafeFileHandle h,byte[] buf,int n,out int read,IntPtr ov);
 CancellationTokenSource serial;
 TextBlock stats;
 string telemetry="Connect the mouse by USB and close the serial tester first.";
 void StopPort(){serial?.Cancel();serial=null;telemetry="Serial monitor closed.";}
 static string[] Ports(){
  using var reg=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
  return reg?.GetValueNames().Select(x=>reg.GetValue(x)?.ToString()).Where(x=>x!=null&&Regex.IsMatch(x,@"^COM\d+$")).Distinct().ToArray()??Array.Empty<string>();
 }
 void Monitor(string port){
  if(port==null)throw new Exception("Select the mouse COM port.");
  StopPort();serial=new();var cancel=serial.Token;
  void ShowValue(string text)=>Dispatcher.BeginInvoke(new Action(()=>{if(!cancel.IsCancellationRequested){telemetry=text;stats.Text=text;}}));
  Task.Run(()=>{
   using var h=CreateFile(@"\\.\"+port,0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
   if(h.IsInvalid||!SetCommTimeouts(h,new uint[]{20,0,200,0,200})||!EscapeCommFunction(h,5)){
    ShowValue("Could not open "+port+". Close other testers and try again.");return;
   }
   try{
    var buf=new byte[2048];string rem="";
    ShowValue("Listening on "+port+" for mouse diagnostics…");
    DateTime last=DateTime.UtcNow;
    while(!cancel.IsCancellationRequested){
     if(!ReadFile(h,buf,buf.Length,out int n,IntPtr.Zero)){ShowValue("Mouse disconnected.");break;}
     if((DateTime.UtcNow-last).TotalSeconds>3){ShowValue("No recent TX reports on "+port+".");last=DateTime.UtcNow;}
     var lines=(rem+Encoding.ASCII.GetString(buf,0,n)).Split('\n');rem=lines.Last();if(rem.Length>1024)rem="";
     foreach(string line in lines.SkipLast(1)){
      if(line.StartsWith("TX v")&&line.Contains(" STOP ")){last=DateTime.UtcNow;ShowValue(line.Trim());continue;}
      if(!line.StartsWith("TX v")||!line.Contains(" ACK "))continue;
      last=DateTime.UtcNow;
      string Field(string label){var m=Regex.Match(line," "+label+@" (\w+)");return m.Success?m.Groups[1].Value:"–";}
      ShowValue(port+"   /   "+line.Split(' ')[1]+"    ·    ACK "+Field("ACK")+"    Missed "+Field("noACK")+"    Queue errors "+Field("Q")+"\nAxis "+Field("axis")+"    Bad reads "+Field("bad")+"    DPI "+Field("dpi")+"    Rate target "+Field("hz"));
     }
    }
   }finally{EscapeCommFunction(h,6);}
  });
 }
 TextBlock sleepDetail;
 string sleepStatus="Waiting for mouse status";
 static readonly string[] stages={"Active","Light","Medium","Deep","Maximum saving"};
 void SleepSettings(){
  Text("Sleep",18,"White",18);
  sleepDetail=Text(sleepStatus,16,Mint);
  Text("Sleep mode activation after inactivity in seconds",13);
  var fields=Add(new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Rows=1});
  var boxes=new TextBox[4];
  var durations=new TextBlock[4];
  for(int i=0;i<4;i++){
   var group=new StackPanel{Margin=new Thickness(0,0,6,0)};
   group.Children.Add(new TextBlock{Text=stages[i+1],FontSize=13,Foreground=B(Dim),TextWrapping=TextWrapping.Wrap});
   boxes[i]=new TextBox{Text=P.SleepSeconds[i].ToString(),MaxLength=5,Margin=new Thickness(0,4,0,4)};
   System.Windows.Automation.AutomationProperties.SetName(boxes[i],stages[i+1]+" after seconds");
   group.Children.Add(boxes[i]);
   durations[i]=new TextBlock{FontSize=12,Foreground=B(Dim)};
   group.Children.Add(durations[i]);fields.Children.Add(group);
  }
  var hint=Text("",13,Gold);
  bool resetting=false;
  void Update(){
   if(resetting)return;
   var times=boxes.Select(x=>int.TryParse(x.Text,out var v)?v:0).ToArray();
   for(int i=0;i<4;i++)durations[i].Text=times[i] is >0 and <=65535?TimeSpan.FromSeconds(times[i]).ToString(@"hh\:mm\:ss"):"—";
   if(!Profile.Ordered(times)){
    draftError=hint.Text="Draft only. Enter increasing whole seconds from 1 to 65535.";return;
   }
   draftError=null;hint.Text="";
   if(P.SleepSeconds.SequenceEqual(times))return;
   P.SleepSeconds=times;Save("Sleep times edited",false);
  }
  foreach(var box in boxes)box.TextChanged+=(_,_)=>Update();
  Update();
  Row(ButtonFor("Reset sleep times",()=>{
   resetting=true;var defaults=new Profile().SleepSeconds;
   for(int i=0;i<4;i++)boxes[i].Text=defaults[i].ToString();
   resetting=false;Update();
  }));
 }
 void Device(){
  Heading("Battery");
  batteryDetail=Text(powerInfo,16,Mint);

  Row(ButtonFor("Battery Graph",OpenGraph,true),ButtonFor("Test battery alert",TestBatteryAlert));

  SleepSettings();
  Text("Onboard profile",18,"White",18);
  Text("Edits go live automatically. Save to mouse keeps one profile after the mouse restarts. Your other profiles stay on this PC.");
  Text("Read from mouse opens the active settings in Control. Restore saved discards temporary changes on the mouse and opens its saved settings.",13);
  Row(ButtonFor("Read from mouse",()=>Explicit("read")),ButtonFor("Restore saved",()=>Explicit("restore")));
  Text("Both actions keep your local edits in the profile library.",13);
  Row(ButtonFor("Check storage",CheckStorage));
  Text("Setup   /   Mouse 4.7.4  ·  Receiver 4.5",18,"White",18);
  Text("Export only for a new pair. Updating an existing pair requires matching firmware files.",13);
  Row(ButtonFor("Export setup pair",ExportPair),ButtonFor("Factory reset",()=>Explicit("reset")));
  Text("Mouse USB diagnostics",18,"White");
  var ports=Ports();var port=Combo(ports,ports.Contains("COM7")?"COM7":ports.FirstOrDefault());
  Row(ButtonFor("Connect",()=>Monitor((string)port.SelectedItem)),ButtonFor("Close port",()=>{StopPort();stats.Text=telemetry;}),ButtonFor("Refresh",()=>Page(4)));
  stats=Text(telemetry,14,Mint);
  Text("The serial monitor is optional. Wireless edits use the receiver.",13);
 }

}
