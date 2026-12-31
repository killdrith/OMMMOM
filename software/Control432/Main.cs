using System;

using System.IO;

using System.Linq;

using System.Windows;

using System.Windows.Controls;

using System.Windows.Media;

using System.Windows.Controls.Primitives;

using System.Windows.Threading;

using System.Threading;

using System.Threading.Tasks;

using System.Text.Json;

using System.Collections.Generic;

using Forms=System.Windows.Forms;

using Microsoft.Win32;

public partial class Main:Window {

 const string Gold="#FFB754",Dim="#AAB6CA",Dark="#131822",Slate="#293240",Mint="#53E6BC";

 static Brush B(string color)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));



 Library lib;

 Profile P=>lib.Items[lib.Active];

 readonly bool[] held=new bool[14];

 int selected,page;

 bool updating;

 string macroName="";



 readonly Button[] pads=new Button[12];

 readonly string[] pages={"Thumb buttons","Macros","Performance","Profiles","Device"};

 public static void Run(){

  using var mutex=new Mutex(true,"Local\\OMMMOMControl",out var first);

  if(!first&&!Environment.GetCommandLineArgs().Contains("--check")){MessageBox.Show("OMMMOM Control is already running. Click its tray icon to reopen it, or right-click it and choose Exit before starting another version.");return;}

  var app=new Application();

  try{
   var w=new Main();
   var args=Environment.GetCommandLineArgs();
   if(args.Contains("--check")&&args.Contains("--tray")){
    app.ShutdownMode=ShutdownMode.OnMainWindowClose;
    app.Startup+=(_,_)=>w.CheckTray();
    Environment.ExitCode=app.Run();
   }else if(args.Contains("--check"))w.Check();else app.Run(w);
  }

  catch(Exception ex){File.WriteAllText(Path.Combine(Path.GetTempPath(),"ommmom-error.txt"),ex.ToString());if(Environment.GetCommandLineArgs().Contains("--check"))throw;MessageBox.Show(ex.Message);}

 }

 public Main(){

  InitializeComponent();

  bool test=Environment.GetCommandLineArgs().Contains("--check");

  lib=test?new():Library.Load();

  testing=test;

  Setup3D();

  foreach(string s in pages){var b=ButtonFor(s,()=>Page(Array.IndexOf(pages,s)));b.Margin=new(0,0,7,0);nav.Children.Add(b);}

  profiles.SelectionChanged+=(_,_)=>{if(!updating&&profiles.SelectedIndex>=0){lib.Active=profiles.SelectedIndex;macroName="";Save("Profile selected.");Page(page);}};

  RefreshList();

  Page(0);

  State("Edit a setting to try it on the mouse","Open Device to read the current mouse settings or restore the last saved profile.",Dim);

  SetupTray();if(test)return;

  Closed+=(_,_)=>StopPort();

  lightsTask=WatchLights();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};

  bool? present=Receiver();

  timer.Tick+=(_,_)=>{

   var now=Receiver();

   if(present==true&&now==false&&latest.IsCompleted)State("Receiver disconnected","Reconnect, then read the mouse in Device or make a new edit.",Dim);

   if(present==false&&now==true&&latest.IsCompleted&&device.Text=="Receiver disconnected")State("Receiver connected","Read from mouse to check the active profile.",Dim);
   present=now;
   PollBattery();

  };timer.Start();PollBattery();
  Closed+=(_,_)=>timer.Stop();

 }

 void RefreshList(){updating=true;profiles.ItemsSource=lib.Items.Select(x=>x.Name).ToArray();profiles.SelectedIndex=lib.Active;updating=false;}

 void Status(string s){status.Text=s;status.ToolTip=s;}

 void Page(int id){

  assignmentMenu=null;
  if(id!=0&&buttonView){buttonView=false;Rotate(true);}
  draftError=null;page=id;panel.Children.Clear();scroll.ScrollToTop();

  for(int i=0;i<nav.Children.Count;i++){

   var b=(Button)nav.Children[i];b.Foreground=B(i==id?Gold:Dim);b.Background=B(i==id?"#352D24":"#171B23");}

  if(id==0)Buttons();else if(id==1)Macros();else if(id==2)Performance();else if(id==3)Profiles();else Device();

  ShowKeys();

 }

 void ShowKeys(){

  var active=Enumerable.Range(0,14).Where(i=>held[i]).Select(i=>i<9?(i+1).ToString():i==12?"Left click":i==13?"Right click":InputName(i));

  live.Text=active.Any()?"Pressed    /    "+string.Join("  +  ",active):InputName(selected)+"    /    "+ActionLabel(selected);

  Paint();
  UpdateLabels();

  if(page==0)for(int i=0;i<12;i++){
   bool pressed=held[i];

   pads[i].Background=B(pressed?Mint:selected==i?Gold:Slate);

   pads[i].Foreground=B(pressed||selected==i?Dark:"#E1E8F4");}

 }

 Button ButtonFor(string s,Action action,bool accent=false){

  Button b=new(){Content=s,FontWeight=FontWeights.SemiBold};

  if(accent){b.Background=B(Gold);b.Foreground=B(Dark);}

  b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,"OMMMOM Control");}};return b;

 }

 T Add<T>(T item,int top=9) where T:FrameworkElement{item.Margin=new(0,top,0,0);panel.Children.Add(item);return item;}

 TextBlock Text(string s,int size=14,string color=Dim,int top=9)=>Add(new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,Foreground=B(color),FontSize=size,FontWeight=size>=18?FontWeights.SemiBold:FontWeights.Normal},top);

 void Heading(string s)=>Text(s,23,"#F6F7FB",0);

 void Row(params Button[] buttons){

  var row=Add(new UniformGrid{Rows=1},12);

  foreach(var b in buttons){b.Margin=new(0,0,5,0);b.Padding=new(4,10,4,10);row.Children.Add(b);}

 }

 ComboBox Combo(IEnumerable<string> items,string pick){

  var c=Add(new ComboBox{ItemsSource=items.ToArray(),SelectedItem=pick});return c;

 }

 static readonly string[] wheelNames={"Wheel up","Wheel down","Middle click"};
 static string InputName(int i)=>i<9?"Thumb "+(i+1):wheelNames[i-9];
 string ActionLabel(int i)=>P[i]=="Original"?(i<9?"F"+(13+i):"Default"):P[i].Replace("Macro · ","");
 void ChooseWheel(int i){
  selected=i;PausePreview(true);
  yaw=-2.92;pitch=.68;width=145;CameraUpdate();
  Page(0);
 }
 readonly TextBlock[] assignments=new TextBlock[12];
 Button AssignmentButton(int i){
  var b=pads[i]=ButtonFor("",()=>{if(i<9)ChooseThumb(i);else ChooseWheel(i);});
  b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  b.Padding=new(8,3,8,6);
  b.Margin=new(0,0,6,i<9?6:0);
  var content=new Grid();
  content.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  content.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var id=new TextBlock{Text=i<9?(i+1).ToString():InputName(i),FontSize=12,
    FontWeight=FontWeights.Medium,Opacity=.74,HorizontalAlignment=HorizontalAlignment.Left};
  var value=assignments[i]=new TextBlock{FontSize=15,TextAlignment=TextAlignment.Center,
    TextTrimming=TextTrimming.CharacterEllipsis};
  Grid.SetRow(value,1);
  content.Children.Add(id);content.Children.Add(value);
  b.Content=content;
  UpdateAssignment(i);
  return b;
 }
 void UpdateAssignment(int i){
  assignments[i].Text=ActionLabel(i);
  pads[i].ToolTip=P[i]=="Original"?"Default":P[i];
  System.Windows.Automation.AutomationProperties.SetName(pads[i],InputName(i)+", "+ActionLabel(i));
 }
 void Buttons(){

  Heading("Thumb buttons");Text("Edits go live automatically. Save to mouse keeps them after a restart.");

  var grid=Add(new UniformGrid{Rows=3,Columns=3},14);

  for(int i=0;i<9;i++)grid.Children.Add(AssignmentButton(i));
  Text("Wheel",18,"White",5);
  var wheelGrid=Add(new UniformGrid{Rows=1,Columns=3},7);
  for(int i=9;i<12;i++)wheelGrid.Children.Add(AssignmentButton(i));
  Text((selected<9?"Button "+(selected+1):InputName(selected))+"   /   Assignment",18,"#F4F5F6",12);

  var cur=P[selected];var type=cur.StartsWith("Macro · ")?"Macro":cur=="Original"?"Default":cur=="Disabled"?"Disabled":"Key or shortcut";

  var mode=Combo(new[]{"Default","Key or shortcut","Macro","Disabled"},type);

  var area=Add(new StackPanel(),0);

  var hint=Text("",13,Gold);

  int index=selected;

  void Assign(string value){

   if(P[index]==value)return;
   PausePreview(true);

   P[index]=value;

   UpdateAssignment(index);ShowKeys();Save("Assignment updated",false);

  }

  void Update(){

   hint.Text="";draftError=null;area.Children.Clear();string t=(string)mode.SelectedItem;

   if(t=="Key or shortcut"){

    var line=new DockPanel{Margin=new(0,10,0,0)};area.Children.Add(line);

    var parts=(P[index] is "Original" or "Disabled"||P[index].StartsWith("Macro · ")?"":P[index]).Split('+');

    var mods=new List<CheckBox>();

    var modifiers=new WrapPanel{Margin=new(0,0,0,8)};
    DockPanel.SetDock(modifiers,Dock.Top);line.Children.Add(modifiers);
    foreach(string m in new[]{"Ctrl","Alt","Shift","Windows"}){

     var box=new CheckBox{Content=m,IsChecked=parts.SkipLast(1).Contains(m),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,9,0)};

     mods.Add(box);modifiers.Children.Add(box);}

    var k=new ComboBox{ItemsSource=Profile.Keys,SelectedItem=parts.Last()};line.Children.Add(k);WatchAssignment(k);

    void Change(){

     if(k.SelectedItem==null){hint.Text=draftError="Choose a key to complete this shortcut.";return;}

     var chord=string.Join("+",mods.Where(c=>c.IsChecked==true).Select(c=>c.Content.ToString()).Append((string)k.SelectedItem));

     try{Profile.Chord(chord);}catch(Exception ex){hint.Text=draftError=ex.Message;return;}

     hint.Text="";draftError=null;Assign(chord);

    }

    foreach(var m in mods)m.Click+=(_,_)=>Change();

    k.SelectionChanged+=(_,_)=>Change();

    if(k.SelectedItem==null)hint.Text=draftError="Choose a key to complete this shortcut.";

   }else if(t=="Macro"){

    var list=new ComboBox{ItemsSource=P.Macros.Keys.ToArray(),Margin=new(0,10,0,0)};

    WatchAssignment(list);
    if(P[index].StartsWith("Macro · "))list.SelectedItem=P[index][8..];

    if(P.Macros.Count>0)area.Children.Add(list);else area.Children.Add(ButtonFor("Create a macro",()=>Page(1)));

    if(list.SelectedItem==null)hint.Text=draftError="Choose a macro to complete this assignment.";
    list.SelectionChanged+=(_,_)=>{if(list.SelectedItem!=null){hint.Text="";draftError=null;Assign("Macro · "+list.SelectedItem);}};

   }else Assign(t=="Default"?"Original":t);

  }

  WatchAssignment(mode);
  mode.SelectionChanged+=(_,_)=>{PausePreview(true);Update();};Update();

  Row(ButtonFor("Reset button",()=>{Assign("Original");Page(0);}));


 }

}

class Entry{[STAThread]static void Main()=>global::Main.Run();}










