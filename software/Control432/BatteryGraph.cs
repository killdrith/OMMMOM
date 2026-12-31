using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path=System.IO.Path;

partial class Main {
 const long Retain=30*86400;
 record struct Reading(long Time,int Mv,int Stage,bool Break);
 string historyFile=Path.Combine(Path.GetDirectoryName(Library.PathName),"battery.csv");
 long lastReading,cleanDay=-1;
 int recordedStage=-1;
 record struct SleepSpan(Reading Before,Reading? After,long Until){
  public string Duration {
   get {
    long minutes=(Until-Before.Time)/60;
    return minutes<1?"<1 min":minutes<60?$"{minutes} min":$"{minutes/60}h {minutes%60:00}m";
   }
  }
 }
 static List<SleepSpan> SleepGaps(List<Reading> log,long from,long now){
  var result=new List<SleepSpan>();
  for(int i=0;i<log.Count;i++){
   var before=log[i];
   if(before.Stage!=4)continue;
   Reading? after=i+1<log.Count?log[i+1]:null;
   long until=after?.Time??now;
   if(until<=from||until<=before.Time||before.Time>=now)continue;
   if(until-before.Time>95||after?.Break==true)result.Add(new(before,after,until));
  }
  return result;
 }
 bool interrupted=true,logError;
 Window graph;
 Action refreshGraph;
 void RecordBattery(byte[] r,long now){
  int mv=r==null?0:r[28]+256*r[29];
  if(r==null||r[24]!=1||r[26]!=0xb4||(r[27]&3)!=2||mv<2500||mv>4350){
   interrupted=true;return;
  }
  int level=(r[27]&128)==0?-1:(r[27]>>2)&7;
  // The final radio announcement only lasts about four seconds.
  if(!interrupted && now>=lastReading && now-lastReading<60 && (level==4)==(recordedStage==4))return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(historyFile));
   if(cleanDay!=now/86400){
    if(File.Exists(historyFile)){
     var keep=ReadLog(now);
     File.WriteAllLines(historyFile+".tmp",keep.Select(LogLine));
     File.Move(historyFile+".tmp",historyFile,true);
    }
    cleanDay=now/86400;
   }
   File.AppendAllText(historyFile,LogLine(new(now,mv,level,interrupted))+Environment.NewLine);
   lastReading=now;recordedStage=level;interrupted=false;logError=false;
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){logError=true;}
  refreshGraph?.Invoke();
 }
 static string LogLine(Reading r)=>FormattableString.Invariant($"{r.Time},{r.Mv},{r.Stage},{(r.Break?1:0)}");
 List<Reading> ReadLog(long now){
  var entries=new List<Reading>();
  if(File.Exists(historyFile))foreach(var line in File.ReadLines(historyFile)){
   var p=line.Split(',');
   if(p.Length==4&&long.TryParse(p[0],out var t)&&t>=now-Retain&&t<=now&&
      int.TryParse(p[1],out int mv)&&mv>=2500&&mv<=4350&&int.TryParse(p[2],out int level))
     entries.Add(new(t,mv,level,p[3]=="1"));
  }
  return entries.OrderBy(x=>x.Time).ToList();
 }
 void CheckGraph(){
  string original=historyFile;
  historyFile=Path.Combine(Environment.CurrentDirectory,Guid.NewGuid()+".csv");
  long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
  File.WriteAllText(historyFile,$"{now-Retain-86400},3933,1,1\n");
  var report=new byte[32];report[24]=1;report[26]=0xb4;
  for(int i=0;i<=660;i++){
   int mv=3960-i/8+(int)(3*Math.Sin(i*.3));
   report[27]=(byte)(i>200&&i<240?129:130+4*Math.Min(4,i/15));
   report[28]=(byte)mv;report[29]=(byte)(mv>>8);
   RecordBattery(report,now-60*(660-i));RecordBattery(report,now-60*(660-i)+2);
  }
  var log=ReadLog(now);
  if(log.Count!=622||!log[201].Break||log.Last().Stage!=4||File.ReadAllLines(historyFile).Length!=622)throw new Exception("Battery log regression");
  if(SleepGaps(log,now-43200,now).Count!=1)throw new Exception("Sleep gap detection");
  File.WriteAllText(historyFile,"");
  interrupted=true;
  long bedtime=now-28600;
  report[27]=142;RecordBattery(report,bedtime-12);
  report[27]=146;RecordBattery(report,bedtime);
  RecordBattery(null,bedtime+6);
  report[27]=130;RecordBattery(report,now-90);
  var sample=ReadLog(now);
  if(sample.Count!=3||sample[1].Stage!=4||SleepGaps(sample,now-3600,now).Single().After==null||
    SleepGaps(sample.Take(2).ToList(),now-3600,now).Single().After!=null||
    SleepGaps(new(){sample[0],sample[2]},now-43200,now).Count!=0)throw new Exception("Sleep history regression");
  File.WriteAllLines(historyFile,new[]{new Reading(now-36000,4080,0,true),new Reading(bedtime-60,4060,3,true),
    new Reading(bedtime,4060,4,false),new Reading(now-120,4031,0,true),new Reading(now-60,3943,0,false),new Reading(now,3940,0,false)}.Select(LogLine));
  long? previewTime=null;
  if(File.Exists("preview.csv")){
   historyFile=Path.GetFullPath("preview.csv");
   previewTime=ReadLog(now).Last().Time;
  }
  var root=GraphContent(previewTime);
  var frame=new Border{Background=B("#0E1117"),Child=root};
  frame.Measure(new Size(818,478));frame.Arrange(new Rect(0,0,818,478));frame.UpdateLayout();
  var top=(DockPanel)root.Children[0];
  for(int i=0;i<7;i++)((ComboBox)top.Children[0]).SelectedIndex=i;
  ((ComboBox)top.Children[0]).SelectedIndex=2;
  ((ComboBox)top.Children[1]).SelectedIndex=1;frame.UpdateLayout();
  var chart=(Canvas)root.Children[root.Children.Count-1];
  if(!chart.Children.OfType<Line>().Any(l=>l.StrokeDashArray?.Count>0)||!chart.Children.OfType<TextBlock>().Any(b=>b.Text=="Maximum Saving"))throw new Exception("Missing sleep overlay");
  ((ComboBox)top.Children[1]).SelectedIndex=0;frame.UpdateLayout();
  var bitmap=new RenderTargetBitmap(818,478,96,96,PixelFormats.Pbgra32);bitmap.Render(frame);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
  using var file=File.Create("graph.png");png.Save(file);
  historyFile=original;refreshGraph=null;
 }
 void OpenGraph(){
  if(graph!=null){graph.WindowState=WindowState.Normal;graph.Activate();return;}
  var root=GraphContent();
  graph=new Window{Title="OMMMOM Control   /   Battery Graph",Owner=this,Icon=Icon,
   Width=834,Height=518,MinWidth=680,MinHeight=430,Background=B("#0E1117"),Foreground=Brushes.White,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
  timer.Tick+=(_,_)=>refreshGraph?.Invoke();
  graph.Closed+=(_,_)=>{timer.Stop();refreshGraph=null;graph=null;};
  graph.Show();timer.Start();
 }
 DockPanel GraphContent(long? previewTime=null){
  var root=new DockPanel{Margin=new Thickness(24),Resources=Resources};
  TextBlock Label(string s,int size=14,string color=Dim)=>new(){Text=s,FontSize=size,Foreground=B(color),VerticalAlignment=VerticalAlignment.Center};
  void Place(UIElement e,Dock dock){DockPanel.SetDock(e,dock);root.Children.Add(e);}
  var top=new DockPanel();
  var title=Label("Battery Graph",24,"White");title.FontWeight=FontWeights.SemiBold;
  var range=new ComboBox{ItemsSource=new[]{"Last hour","Last 6 hours","Last 12 hours","Last 24 hours","Last 3 days","Last 7 days","Last 30 days"},SelectedIndex=2,Width=164};
  var unit=new ComboBox{ItemsSource=new[]{"Level (%)","Voltage (V)"},SelectedIndex=0,Width=144,Margin=new Thickness(0,0,10,0)};
  DockPanel.SetDock(range,Dock.Right);top.Children.Add(range);
  DockPanel.SetDock(unit,Dock.Right);top.Children.Add(unit);top.Children.Add(title);Place(top,Dock.Top);
  var summary=Label("",16,Mint);summary.Margin=new Thickness(0,17,0,14);Place(summary,Dock.Top);
  var note=Label("Recorded locally each minute while Control runs. Gaps include sleep, USB power and missing readings.",13);
  note.TextWrapping=TextWrapping.Wrap;Place(note,Dock.Bottom);
  var info=Label("",14,Gold);info.Margin=new Thickness(0,12,0,8);Place(info,Dock.Bottom);
  var plot=new Canvas{Background=B("#191F29"),ClipToBounds=true};root.Children.Add(plot);
  Reading[] data=Array.Empty<Reading>();
  var sleep=new List<SleepSpan>();
  long end=0,start=0;
  double left=64,width=1;
  var bar=new Line{Stroke=B(Gold),StrokeThickness=1,Visibility=Visibility.Hidden};
  DateTime Local(long t)=>DateTimeOffset.FromUnixTimeSeconds(t).LocalDateTime;
  string Detail(Reading r)=>$"{Local(r.Time):MMM d, HH:mm:ss}     ·     {ChargeEstimate(r.Mv)}%     ·     {r.Mv/1000d:F3} V"+
    (r.Stage>=0&&r.Stage<stages.Length?"     ·     "+stages[r.Stage]:"");
  double X(long t)=>left+width*(t-start)/(end-start);
  void ResetHover(){
   bar.Visibility=Visibility.Hidden;
   info.Text=data.Length>0?"Latest in range     "+Detail(data[^1]):"Keep Control running in the tray to collect battery readings.";
  }
  plot.MouseLeave+=(_,_)=>ResetHover();
  plot.MouseMove+=(_,e)=>{
   double x=e.GetPosition(plot).X;
   foreach(var span in sleep){
    if(x<left||x>left+width||x<=X(span.Before.Time)||x>=X(span.Until))continue;
    bar.Visibility=Visibility.Hidden;
    string finish=span.After.HasValue?Local(span.Until).ToString("MMM d HH:mm"):"now";
    info.Text=$"After Maximum Saving   ·   {Local(span.Before.Time):MMM d HH:mm} – {finish}   ·   {span.Duration}";
    return;
   }
   if(data.Length==0){ResetHover();return;}
   int lo=0,hi=data.Length-1;
   while(lo<hi){int m=(lo+hi)/2;if(X(data[m].Time)<x)lo=m+1;else hi=m;}
   if(lo>0&&x-X(data[lo-1].Time)<X(data[lo].Time)-x)lo--;
   var r=data[lo];bar.X1=bar.X2=X(r.Time);bar.Visibility=Visibility.Visible;info.Text=Detail(r);
  };
  void Draw(){
   double h=plot.ActualHeight-60;width=plot.ActualWidth-left-42;
   if(h<30||width<50)return;
   plot.Children.Clear();ResetHover();
   void At(UIElement element,double x,double y){
    Canvas.SetLeft(element,x);Canvas.SetTop(element,y);plot.Children.Add(element);
   }
   bool volts=unit.SelectedIndex==1;
   double Value(Reading r)=>volts?r.Mv:ChargeEstimate(r.Mv);
   string Format(double v)=>volts?$"{v/1000:F3} V":$"{v:0}%";
   var scale=data.Concat(sleep.Where(s=>s.After.HasValue&&s.Before.Time<start).Select(s=>s.Before)).ToArray();
   double min=scale.Length==0?0:scale.Min(Value),max=scale.Length==0?(volts?20:100):scale.Max(Value);
   double step=Math.Ceiling((max-min)/4/(volts?5:1))*(volts?5:1);
   step=Math.Max(step,volts?5:1);
   double low=Math.Max(0,Math.Floor((min+max)/2-2*step));
   if(!volts)low=Math.Min(low,100-4*step);
   double Y(Reading r)=>20+h*(1-(Value(r)-low)/(4*step));
   if(logError)summary.Text="Unable to save battery history. Check access to the local profile folder.";
   else if(data.Length==0)summary.Text="No battery readings in this period";
   else {
    var first=data[0];var last=data[^1];double change=Value(last)-Value(first);
    string delta=volts?$"{change:+0;-0;0} mV":$"{change:+0;-0;0} percentage points";
    summary.Text=data.Length==1?"First reading     "+Format(Value(first)):
     $"{Format(Value(first))}   →   {Format(Value(last))}      ·      {delta}      ·      {data.Length:N0} readings";
   }
   note.Text=sleep.Count==0?"Recorded locally while Control runs. Blank gaps indicate USB power or missing readings.":
    "Shading marks gaps after Maximum Saving. Dashes connect measured endpoints. Sleep duration is inferred.";
   if(data.Length==0&&sleep.Count==0){At(Label("Run the mouse on battery with the receiver connected."),left,h/2);return;}
   if(data.Length==0)info.Text="Last report before this period    ·    "+Detail(sleep[0].Before);
   foreach(var span in sleep){
    double x=Math.Max(left,X(span.Before.Time)),w=X(span.Until)-x;
    At(new Rectangle{Width=w,Height=h,Fill=B("#243751")},x,20);
   }
   for(int i=0;i<=4;i++){
    double y=20+h*i/4;
    plot.Children.Add(new Line{X1=left,X2=left+width,Y1=y,Y2=y,Stroke=B("#374150")});
    if(data.Length>0)At(Label(Format(low+(4-i)*step),12),8,y-8);
    long t=start+(end-start)*i/4;
    var tick=Label(Local(t).ToString(end-start>86400?"MMM d HH:mm":"HH:mm"),12);
    tick.Measure(new Size(double.PositiveInfinity,40));At(tick,X(t)-tick.DesiredSize.Width/2,h+30);
   }
   foreach(var span in sleep){
    double x0=X(span.Before.Time),x=Math.Max(left,x0),x1=X(span.Until),w=x1-x;
    double center=20+h/2;
    if(span.After is Reading wake){
     double y0=Y(span.Before),y1=Y(wake);
     double y=y0+(y1-y0)*(x-x0)/(x1-x0);
     plot.Children.Add(new Line{X1=x,X2=x1,Y1=y,Y2=y1,Stroke=B("#91BCEB"),StrokeThickness=1.8,StrokeDashArray=new DoubleCollection{5,4}});
     if(x0>=left)At(new Ellipse{Width=6,Height=6,Fill=B(Mint)},x0-3,y0-3);
     center=20+h*((y+y1)/2<20+h/2?.74:.26);
    }
    if(w<54)continue;
    string label=w>=148?"Maximum Saving":"Sleep";
    var text=Label(label,13,"#C5DEFF");text.FontWeight=FontWeights.SemiBold;
    text.Measure(new Size(double.PositiveInfinity,40));
    At(text,x+(w-text.DesiredSize.Width)/2,center-18);
    string duration=(span.After==null?"So far  ":"")+span.Duration;
    var length=Label(duration,12,"#A8C7ED");length.Measure(new Size(double.PositiveInfinity,40));
    if(length.DesiredSize.Width<w-6)At(length,x+(w-length.DesiredSize.Width)/2,center+2);
   }
   var line=new StreamGeometry();
   using(var ctx=line.Open()){
    for(int i=0;i<data.Length;i++){
     var r=data[i];var pt=new Point(X(r.Time),Y(r));
     bool gap=i==0||r.Break||r.Time-data[i-1].Time>95;
     if(gap)ctx.BeginFigure(pt,false,false);else ctx.LineTo(pt,true,false);
     if(gap||i==data.Length-1)At(new Ellipse{Height=6,Width=6,Fill=B(Mint)},pt.X-3,pt.Y-3);
    }
   }
   line.Freeze();plot.Children.Add(new System.Windows.Shapes.Path{Data=line,Stroke=B(Mint),StrokeThickness=2});
   bar.Y1=20;bar.Y2=h+20;plot.Children.Add(bar);
  }
  void Refresh(){
   end=previewTime??DateTimeOffset.UtcNow.ToUnixTimeSeconds();
   start=end-3600L*new[]{1,6,12,24,72,168,720}[range.SelectedIndex];
   sleep.Clear();
   try{var log=ReadLog(end);sleep=SleepGaps(log,start,end);data=log.Where(r=>r.Time>=start).ToArray();}
   catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){logError=true;data=Array.Empty<Reading>();}
   Draw();
  }
  range.SelectionChanged+=(_,_)=>Refresh();unit.SelectionChanged+=(_,_)=>Draw();
  plot.SizeChanged+=(_,_)=>Draw();refreshGraph=Refresh;Refresh();return root;
 }
}
