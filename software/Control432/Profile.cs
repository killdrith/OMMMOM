using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using K=System.Windows.Forms.Keys;

class Profile {
 public string Name {get;set;}="Default";
 public string[] Map {get;set;}=Enumerable.Repeat("Original",9).ToArray();
 public string[] Wheel {get;set;}={"Original","Original","Original"};
 public string this[int i]{
  get=>i<9?Map[i]:Wheel[i-9];
  set{if(i<9)Map[i]=value;else Wheel[i-9]=value;}
 }
 public Dictionary<string,string> Macros {get;set;}=new();
 public int Dpi {get;set;}=1250;
 public int Hz {get;set;}=500;
 public int[] SleepSeconds {get;set;}={60,300,900,3600};
 public static bool Ordered(int[] values)=>values?.Length==4 && values[0]>0 && values[3]<=65535 &&
    values[0]<values[1] && values[1]<values[2] && values[2]<values[3];
 public int Speed {get;set;}=10;
 public bool UseSpeed {get;set;}
 public Profile Copy()=>JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(this));
 public void Validate(){
  if(!Ordered(SleepSeconds))throw new Exception("Sleep times must increase from 1 to 65535 seconds.");
  if(string.IsNullOrWhiteSpace(Name)||Name.Length>40||Map?.Length!=9||Wheel?.Length!=3||Macros==null||Macros.Count>64||Speed<1||Speed>20||Dpi<100||Dpi>26000||!new[]{125,250,500,1000}.Contains(Hz))throw new Exception("Invalid profile values.");
  foreach(var (key,body) in Macros){if(string.IsNullOrWhiteSpace(key)||key.Length>36)throw new Exception("Macro name must be 1 to 36 characters."); Parse(body);}
  foreach(var a in Map.Concat(Wheel))if(a=="Original"||a=="Disabled")continue;else if(a.StartsWith("Macro · ")){if(!Macros.ContainsKey(a[8..]))throw new Exception("Missing macro.");}else Chord(a);
 }
 public static string[] Keys="Ctrl Shift Alt Windows A B C D E F G H I J K L M N O P Q R S T U V W X Y Z 0 1 2 3 4 5 6 7 8 9 F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23 F24 Space Enter Tab Escape Back Delete Insert Home End PageUp PageDown Up Down Left Right CapsLock PrintScreen ScrollLock Pause/Break OemMinus Oemplus Oemcomma OemPeriod OemQuestion OemOpenBrackets OemCloseBrackets Oemtilde VolumeUp VolumeDown VolumeMute MediaPlayPause MediaNextTrack MediaPreviousTrack BrowserBack BrowserForward LButton RButton MButton XButton1 XButton2".Split();
 public static int[] Chord(string s){
  int[] keys=s.Split('+').Select(part=>{
   var key=part.Trim();
   key=key.ToUpperInvariant() switch{
    "WIN" or "LWIN" or "WINDOWS KEY"=>"Windows",
    "PRINT SCREEN" or "PRTSC" or "PRTSCN" or "SNAPSHOT"=>"PrintScreen",
    "SCROLL LOCK"=>"ScrollLock",
    "PAUSE" or "BREAK"=>"Pause/Break",
    _=>key
   };
   var k=Keys.FirstOrDefault(x=>x.Equals(key,StringComparison.OrdinalIgnoreCase))??throw new Exception("Unknown key ["+part+"]. Choose a key from the list.");
   return (int)Enum.Parse<K>(k switch{"Ctrl"=>"ControlKey","Shift"=>"ShiftKey","Alt"=>"Menu","Windows"=>"LWin","Pause/Break"=>"Pause","ScrollLock"=>"Scroll",_=>char.IsDigit(k[0])?"D"+k:k},true);
  }).ToArray();
  if(keys.Length>5||keys.Distinct().Count()!=keys.Length)throw new Exception("Use up to five distinct keys.");
  return keys;
 }
 public static List<(string cmd,int[] keys,int ms)> Parse(string body){
  var steps=new List<(string,int[],int)>(); int time=0;
  if(body==null||body.Length>5000)throw new Exception("Check macro length.");
  foreach(var line in body.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){
   var parts=line.Split(' ',2,StringSplitOptions.TrimEntries);
   if(parts.Length!=2)throw new Exception("Use Tap, Down, Up or Wait followed by a value.");
   var cmd=parts[0].ToLowerInvariant();
   if(cmd=="wait"&&int.TryParse(parts[1],out int ms)&&ms>=1&&ms<=10000){steps.Add((cmd,null,ms));time+=ms;}
   else if(cmd is "tap" or "down" or "up"){steps.Add((cmd,Chord(parts[1]),0));time+=35;}
   else throw new Exception("Check step ["+line+"]. Wait accepts 1–10000 ms.");
  }
  if(steps.Count<1||steps.Count>128||time>60000)throw new Exception("Use 1–128 steps lasting under one minute.");
  return steps;
 }
}
class Library {
 public List<Profile> Items {get;set;}=new(){new Profile()};
 public int Active {get;set;}
 public static string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OMMMOM","profiles.json");
 public static string Json(object o)=>JsonSerializer.Serialize(o,new JsonSerializerOptions{WriteIndented=true});
 public static Library Load(){
  if(!File.Exists(PathName))return new();
  var lib=JsonSerializer.Deserialize<Library>(File.ReadAllText(PathName));
  foreach(var p in lib.Items)p.Validate();
  if(lib.Active<0||lib.Active>=lib.Items.Count)throw new Exception("Bad profile index.");
  return lib;
 }
 public void Save(){
  Directory.CreateDirectory(Path.GetDirectoryName(PathName));
  var tmp=PathName+".new";
  File.WriteAllText(tmp,Json(this));
  if(File.Exists(PathName))File.Replace(tmp,PathName,PathName+".bak");else File.Move(tmp,PathName);
 }
}

