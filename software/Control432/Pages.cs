using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json;
using Microsoft.Win32;
partial class Main {
 void Macros(){
  MacroHeading();
  var list=Combo(new[]{"＋ New macro"}.Concat(P.Macros.Keys),P.Macros.ContainsKey(macroName)?macroName:"＋ New macro");
  var name=Add(new TextBox{MaxLength=36});
  var body=Add(new TextBox{AcceptsReturn=true,Height=142,FontFamily=new FontFamily("Consolas"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var hint=Text("",13,Gold);
  bool loading=false;
  var create=ButtonFor("Create macro",()=>{});
  void Pick(){
   loading=true;hint.Text="";draftError=null;
   macroName=list.SelectedIndex==0?"":(string)list.SelectedItem;
   name.Text=macroName.Length>0?macroName:"New sequence";
   body.Text=P.Macros.GetValueOrDefault(macroName,"Tap A\r\nWait 100\r\nTap B");
   create.Content=macroName==""?"Create macro":"Rename macro";
   loading=false;
  }
  body.TextChanged+=(_,_)=>{
   if(loading||macroName=="")return;
   try{
    var next=P.Copy();next.Macros[macroName]=body.Text;Firmware.Encode(next);
    hint.Text="";draftError=null;lib.Items[lib.Active]=next;
    Save("Macro edited",false);
   }catch(Exception e){hint.Text="Draft only. "+e.Message;draftError=hint.Text;}
  };
  list.SelectionChanged+=(_,_)=>Pick();Pick();
  var row=Add(new DockPanel());var cmd=new ComboBox{ItemsSource=new[]{"Tap","Down","Up","Wait"},SelectedIndex=0,Width=88};
  var key=new ComboBox{ItemsSource=Profile.Keys,SelectedItem="Space",Margin=new(6,0,6,0)};
  var wait=new TextBox{Text="100",Visibility=Visibility.Collapsed};
  cmd.SelectionChanged+=(_,_)=>{key.Visibility=cmd.SelectedIndex==3?Visibility.Collapsed:Visibility.Visible;wait.Visibility=cmd.SelectedIndex==3?Visibility.Visible:Visibility.Collapsed;};
  var add=ButtonFor("Add step",()=>{body.AppendText((body.Text.Length>0?"\r\n":"")+cmd.SelectedItem+" "+(cmd.SelectedIndex==3?wait.Text:key.SelectedItem));body.ScrollToEnd();});
  DockPanel.SetDock(add,Dock.Right);row.Children.Add(add);row.Children.Add(cmd);
  var swap=new Grid();swap.Children.Add(key);swap.Children.Add(wait);row.Children.Add(swap);

  Text("Valid edits to existing macros go live automatically.",13);
  create.Click+=(_,_)=>{
   try{
   string n=name.Text.Trim();
   if(n.Length==0||n=="＋ New macro"||n!=macroName&&P.Macros.ContainsKey(n))throw new Exception("Choose a unique name.");
   Profile.Parse(body.Text);
   
   var next=P.Copy();next.Macros.Remove(macroName);next.Macros[n]=body.Text;
   for(int i=0;i<12;i++)if(next[i]=="Macro · "+macroName)next[i]="Macro · "+n;
   next.Validate();lib.Items[lib.Active]=next;macroName=n;Save("Macro saved. Assign it under Thumb buttons.");Page(1);
   }catch(Exception e){hint.Text=e.Message;}
  };
  Row(create,ButtonFor("Delete",()=>{
   if(macroName==""||!Confirm("Delete this macro and reset its buttons?"))return;
   P.Macros.Remove(macroName);
   for(int i=0;i<12;i++)if(P[i]=="Macro · "+macroName)P[i]="Original";
   macroName="";Save("Macro deleted.");Page(1);
  }));
 }
 void Performance(){
  Heading("Performance");
  Text("Changes go live as you adjust them. Save to mouse keeps them after restart.");
  var dpi=Text("Target sensitivity     "+P.Dpi+" DPI",15,Gold);
  var d=Add(new Slider{Minimum=100,Maximum=26000,TickFrequency=50,Value=P.Dpi,IsSnapToTickEnabled=true});
  d.ValueChanged+=(_,_)=>{P.Dpi=(int)d.Value;dpi.Text="Target sensitivity     "+P.Dpi+" DPI";Save("DPI",false);};
  Text("Target report rate");
  var rate=Combo(new[]{"125 Hz","250 Hz","500 Hz","1000 Hz"},P.Hz+" Hz");
  rate.SelectionChanged+=(_,_)=>{if(rate.SelectedItem is string v){P.Hz=int.Parse(v.Split(' ')[0]);Save("Rate",false);}};

  Text("Windows pointer speed",18,"White",24);
  Text("This system setting affects every mouse on the PC.",13);
  Row(ButtonFor("Open Windows mouse settings",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:mousetouchpad"){UseShellExecute=true})));
 }
 bool Confirm(string question)=>MessageBox.Show(this,question,"OMMMOM Control",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
 void Profiles(){
  Heading("Profiles");Text("Switching profiles sends your selection to the mouse immediately. Edits are also saved on this PC.");
  Text("Profile name");var name=Add(new TextBox{Text=P.Name,MaxLength=40});
  string Unique(string s){s=s.Trim();if(s.Length==0||lib.Items.Any(k=>k.Name.Equals(s,StringComparison.OrdinalIgnoreCase)))throw new Exception("Enter a new, unique name.");return s;}
  void Insert(Profile p){p.Name=Unique(name.Text);p.Validate();lib.Items.Add(p);lib.Active=lib.Items.Count-1;macroName="";Save("Profile created.");Page(3);}
  Row(ButtonFor("New",()=>Insert(new())),ButtonFor("Duplicate",()=>Insert(P.Copy())),ButtonFor("Rename",()=>{P.Name=Unique(name.Text);Save("Profile renamed.");}));
  Text("Enter a different name above to create or duplicate a profile.",13);
  Text("Backup and restore",18,"White",22);
  Row(ButtonFor("Import profile",()=>{
   var f=new OpenFileDialog{Filter="Profile or mouse image|*.json;*.uf2"};if(f.ShowDialog()!=true)return;
   if(new FileInfo(f.FileName).Length>1048576)throw new Exception("Profile is too large.");
   var p=f.FileName.EndsWith(".uf2",StringComparison.OrdinalIgnoreCase)?Firmware.Read(f.FileName):JsonSerializer.Deserialize<Profile>(File.ReadAllText(f.FileName));p.Validate();
   if(!Confirm("Import and activate "+p.Name+" on the mouse? Only import profiles you trust."))return;name.Text=p.Name;
   for(int i=2;lib.Items.Any(x=>x.Name.Equals(name.Text,StringComparison.OrdinalIgnoreCase));i++)name.Text=p.Name[..Math.Min(32,p.Name.Length)]+" "+i;
   Insert(p);
  }),ButtonFor("Export JSON",()=>{
   var f=new SaveFileDialog{Filter="Profile|*.json",FileName="OMMMOM profile.json"};if(f.ShowDialog()==true){File.WriteAllText(f.FileName,Library.Json(P));Status("Profile exported.");}
  }));
  Row(ButtonFor("Reset profile",()=>{if(!Confirm("Clear all assignments and macros in this profile?"))return;lib.Items[lib.Active]=new Profile{Name=P.Name};Save("Defaults restored.");Page(3);}),
   ButtonFor("Delete profile",()=>{if(lib.Items.Count==1)throw new Exception("Keep at least one profile.");if(!Confirm("Delete "+P.Name+"?"))return;lib.Items.RemoveAt(lib.Active);lib.Active=0;Save("Profile deleted.");Page(3);}));
  Text("Storage",18,"White",22);Text(Library.PathName);
 }
 void Check(){
  StorageTests.Run();CheckLive();CheckBattery();CheckGraph();
  var help=ReferenceContent();
  help.Resources.MergedDictionaries.Add(Resources);
  var links=(Panel)((StackPanel)help.Children[0]).Children[1];
  for(int i=0;i<4;i++){
   ((Button)links.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   help.Measure(new Size(634,640));help.Arrange(new Rect(0,0,634,640));help.UpdateLayout();
   var shot=new RenderTargetBitmap(634,640,96,96,PixelFormats.Pbgra32);shot.Render(help);
   var image=new PngBitmapEncoder();image.Frames.Add(BitmapFrame.Create(shot));
   using var file=File.Create("reference"+i+".png");image.Save(file);
  }
  var grid=(Grid)Content;Content=null;grid.Background=Background;System.Windows.Documents.TextElement.SetForeground(grid,Foreground);System.Windows.Documents.TextElement.SetFontSize(grid,15);grid.Resources=Resources;
  for(int i=0;i<11;i++){
   if(i==10){
    P.Wheel=new[]{"Ctrl+A","Macro · Heal","Original"};
    ChooseWheel(9);
    SetLights((1<<1)|(1<<11));
   }
   else if(i==9){
    P.Macros["Heal"]="Tap F24";
    P.Macros["Long sequence"]="Tap F13";
    P.Map=new[]{"F24","Ctrl+F15","Macro · Heal","Shift+A","F22","Macro · Long sequence","Alt+B","Disabled","Space"};
    ChooseThumb(4);
   }
   else if(i<5)Page(i);
   else if(i<8)Advance(22.5);
   else ChooseThumb(4);
   grid.Measure(new Size(1190,802));grid.Arrange(new Rect(0,0,1190,802));grid.UpdateLayout();
   var bm=new RenderTargetBitmap(1190,802,96,96,PixelFormats.Pbgra32);
   bm.Render(grid);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bm));using var f=File.Create("screen"+i+".png");png.Save(f);
  }
  SetLights(0);CheckWheelLabels();ChooseThumb(4);grid.UpdateLayout();CheckLabelMotion(grid);
  yaw=-2.92;pitch=.68;width=36;CameraUpdate();
  camera.Position+=new System.Windows.Media.Media3D.Vector3D(-19.09,-7.54,-19.13);
  PositionLabels();grid.UpdateLayout();
  var close=new RenderTargetBitmap(1190,802,96,96,PixelFormats.Pbgra32);
  close.Render(grid);
  var detail=new PngBitmapEncoder();
  detail.Frames.Add(BitmapFrame.Create(new CroppedBitmap(close,new Int32Rect(125,300,420,270))));
  using(var output=File.Create("cap-detail.png"))detail.Save(output);
  var views=new DrawingVisual();
  using(var dc=views.RenderOpen()){
   int count=0;
   foreach(var (y,p) in new (double,double)[]{(1.95,.05),(2.05,.05),(-2.12,.08),(-2.92,.68)}){
    yaw=y;pitch=p;width=130;CameraUpdate();
    grid.UpdateLayout();
    var snap=new RenderTargetBitmap(1190,802,96,96,PixelFormats.Pbgra32);
    snap.Render(grid);
    var rect=new Rect(540*(count%2),350*(count/2),540,350);
    dc.PushClip(new RectangleGeometry(rect));
    dc.DrawImage(snap,new Rect(rect.X-63,rect.Y-261,1190,802));
    dc.Pop();count++;
   }
  }
  var sheet=new RenderTargetBitmap(1080,700,96,96,PixelFormats.Pbgra32);
  sheet.Render(views);
  var preview=new PngBitmapEncoder();preview.Frames.Add(BitmapFrame.Create(sheet));
  using(var output=File.Create("views.png"))preview.Save(output);
  foreach(var k in Profile.Keys)Profile.Chord(k);
  var a=new Profile();a.Map[0]="Ctrl+C";a.Map[1]="Ctrl+V";a.Macros["Test"]="Down Shift\nTap A\nWait 200\nUp Shift";a.Map[8]="Macro · Test";
  a.Copy().Validate();
  foreach(var k in Profile.Keys){var q=a.Copy();q.Map[2]=k;Firmware.ProgramFor(q);}
  for(int i=13;i<=24;i++){
   var profile=new Profile();
   profile.Map[0]="Ctrl+F"+i;
   profile.Macros["Test"]="Tap F"+i;
   profile.Map[1]="Macro · Test";
   var code=Firmware.ProgramFor(profile);
   if(code[5]!=128||code[9]!=91+i||code[4101]!=91+i)throw new Exception("Extended F key "+i);
  }
  foreach(var (name,alias,usage) in new[]{("PrintScreen","PrtSc",70),("ScrollLock","Scroll Lock",71),("Pause/Break","Pause",72),("Windows","Win",131)}){
   var p=new Profile();
   p.Map[0]=name;p.Map[1]="Macro · Key";p.Wheel[0]=name;
   p.Macros["Key"]="Tap "+alias+"\nDown "+name+"\nUp "+name;
   var code=Firmware.ProgramFor(p);
   if(code[5]!=usage||code[4101]!=usage||code[4109]!=usage||code[4117]!=usage||code[4125]!=usage||
      code[9*4096+5]!=usage||code[9*4096+13]!=usage)throw new Exception("Key mapping "+name);
   if(Library.Json(Firmware.Decode(Firmware.Encode(p)))!=Library.Json(p))throw new Exception("Round trip "+name);
  }
  var shortcut=new Profile();shortcut.Map[0]="Windows+Shift+S";shortcut.Map[1]="Macro · Capture";
  shortcut.Macros["Capture"]="Tap Win+Print Screen";
  var seq=Firmware.ProgramFor(shortcut);
  if(seq[5]!=131||seq[9]!=129||seq[13]!=22||seq[4101]!=131||seq[4105]!=70||seq[4113]!=70||seq[4117]!=131)
   throw new Exception("Windows shortcut");
  LinkTests.Run(shortcut);
  var (tx,rx)=Firmware.Pair();
  File.WriteAllBytes("checkTX.uf2",tx);File.WriteAllBytes("checkRX.uf2",rx);
  var b=Firmware.Encode(a);File.WriteAllBytes("profile.bin",b);
  if(Library.Json(Firmware.Decode(b))!=Library.Json(a)||Firmware.Crc("123456789"u8.ToArray())!=0xcbf43926)throw new Exception("Codec error");
  LinkTests.Run(a);
  var quick=new Profile{SleepSeconds=new[]{5,10,20,30}};
  LinkTests.Run(quick);
  File.WriteAllBytes("quick.bin",Firmware.Encode(quick));
  if(Profile.Ordered(new[]{5,10,10,30})||Profile.Ordered(new[]{0,2,3,4}))throw new Exception("Invalid timers accepted");
  var wheel=new Profile{Wheel=new[]{"Ctrl+A","Macro · Demo","Shift"}};
  wheel.Macros["Demo"]="Tap B";
  LinkTests.Run(wheel);
  File.WriteAllBytes("wheel-profile.bin",Firmware.Encode(wheel));
  wheel.Wheel=new[]{"Original","Disabled","MButton"};
  LinkTests.Run(wheel);
  File.WriteAllBytes("wheel-mixed.bin",Firmware.Encode(wheel));
  File.WriteAllText("passed.txt","OK");
 }
}














