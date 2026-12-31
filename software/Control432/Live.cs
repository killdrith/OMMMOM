using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Main {
 readonly SemaphoreSlim radio=new(1);
 int revision;
 string draftError;
 bool exclusive,closing,testing;
 Task latest=Task.CompletedTask;
 Func<Profile,bool,bool,Action<string>,(Profile profile,bool temporary)> simulate;
 void State(string title,string message,string color=Gold,bool retry=false){
  device.Text=title;device.Foreground=B(color);Status(message);
  retryLink.Visibility=retry?Visibility.Visible:Visibility.Collapsed;
 }
 void Save(string message,bool names=true){
  try{
   P.Validate();
   if(!testing)lib.Save();
   if(names)RefreshList();
   Preview();
  }catch(Exception e){revision++;State("Local save failed",e.Message,"#FF988A");}
 }
 void Preview(){
  if(exclusive||closing)return;
  var snapshot=P.Copy();
  int ticket=++revision;
  State("Applying changes…","Changes are stored on this PC. Save to mouse keeps them after restart.");
  latest=Send("preview",snapshot,ticket);
 }
 async void Explicit(string mode){
  if(exclusive||closing)return;
  if(mode=="save"&&draftError!=null){MessageBox.Show(this,draftError);return;}
  if(mode=="reset"&&!Confirm("Restore F13–F21, 1250 DPI and 500 Hz on the mouse? This replaces its saved profile. Your PC profiles stay intact."))return;
  if(mode=="save"&&!Confirm("Keep "+P.Name+" on the mouse after restart? This replaces the previously saved profile."))return;
  exclusive=true;
  var root=(Grid)Content;root.IsEnabled=false;
  try{
   latest=Send(mode,mode=="reset"?new Profile():mode=="save"?P.Copy():null,++revision);
   await latest;
  }finally{exclusive=false;root.IsEnabled=true;}
 }
 async Task Send(string mode,Profile snapshot,int ticket){
  bool preview=mode=="preview", persist=mode=="save"||mode=="reset";
  if(preview)await Task.Delay(220);
  if(ticket!=revision)return;
  await radio.WaitAsync();
  try{
   if(ticket!=revision)return;
   string action=mode switch{"read"=>"Reading mouse","restore"=>"Restoring saved profile","reset"=>"Restoring defaults","save"=>"Saving to mouse",_=>"Applying changes"};
   State(action+"…","Waiting for confirmation from the mouse…");
   IProgress<string> progress=new Progress<string>(s=>{if(ticket==revision&&sending==ticket)Status(s);});
   sending=ticket;
   var result=await Task.Run(()=>{
    if(snapshot!=null)Firmware.Encode(snapshot);
    if(simulate!=null)return simulate(snapshot,persist,mode=="restore",progress.Report);
    if(testing)throw new InvalidOperationException("No simulated receiver");
    using var h=OpenLink();
    return Firmware.Transfer((op,i,b)=>Exchange(h,op,i,b),snapshot,persist,mode=="restore",progress.Report);
   });
   if(ticket!=revision)return;
   var p=result.profile;
   if(snapshot==null||mode=="reset")SelectVerified(p);
   string details=$"{p.Name}   /   {p.Dpi} DPI   /   {p.Hz} Hz";
   State(result.temporary?"Live on mouse   ·   Unsaved":"Saved on mouse   ·   Verified",
    "Current mouse settings: "+details,result.temporary?Gold:Mint);
  }catch(Exception e){
   if(ticket==revision)State(preview?"Mouse update unconfirmed":"Could not verify mouse",e.Message,"#FF988A",preview);
  }finally{sending=0;radio.Release();}
 }
 int sending;
 void SelectVerified(Profile p){
  int idx=lib.Items.FindIndex(x=>Library.Json(x)==Library.Json(p));
  if(idx<0){
   var copy=p.Copy();
   for(int i=2;lib.Items.Any(x=>x.Name.Equals(copy.Name,StringComparison.OrdinalIgnoreCase));i++)
    copy.Name=p.Name[..Math.Min(32,p.Name.Length)]+" "+i;
   lib.Items.Add(copy);idx=lib.Items.Count-1;
  }
  lib.Active=idx;macroName="";
  if(!testing)lib.Save();
  RefreshList();Page(page);
 }
 void SaveMouse(object sender,RoutedEventArgs args)=>Explicit("save");
 void RetryLink(object sender,RoutedEventArgs args)=>Preview();
 bool lightsStopped;
 async void Finish(object sender,System.ComponentModel.CancelEventArgs e){
  if(!exitRequested){
   e.Cancel=true;
   reference?.Close();
   Hide();
   return;
  }
  if(latest.IsCompleted && (lightsTask.IsCompleted||lightsStopped))return;
  e.Cancel=true;
  if(closing)return;
  closing=true;IsEnabled=false;
  await latest;
  await Task.WhenAny(lightsTask,Task.Delay(650));
  lightsStopped=true;
  _ = Dispatcher.BeginInvoke(new Action(Close));
 }
}

