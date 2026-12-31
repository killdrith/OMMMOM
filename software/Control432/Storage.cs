using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

static class Storage {
 internal record Slot(int Id,int Kind,bool Current,uint Sum){
  public bool Repairable=>Kind==2&&!Current;
 }
 static Slot Read(Firmware.Command send,int i){
  var r=send(1,0x7a00+i,null);
  if(r[7]!=0x47||r[8]!='S'||r[9]!='D'||r[6]!=i||r[0]>3||r[1]>1)
   throw new IOException("Storage checks need Mouse TX 4.7. Your receiver can stay on 4.3.");
  return new(i,r[0],r[1]!=0,BitConverter.ToUInt32(r,2));
 }
 internal static Slot[] Scan(Firmware.Command send)=>Enumerable.Range(0,6).Select(i=>Read(send,i)).ToArray();
 internal static (string title,string body) Summary(Slot[] slots){
  var unknown=slots.Count(s=>s.Kind==3);
  bool saved=slots.Any(s=>s.Current&&s.Kind==1);
  bool available=slots.Any(s=>!s.Current&&s.Kind<2);
  string title=slots.Any(s=>s.Current&&s.Kind!=1)?"Check your saved profile":
   slots.Any(s=>s.Repairable)?"Damaged profile data found":
   !available?"No space for another save":saved?"Saved profile verified":"No saved profile found";
  string body=saved?"Your saved profile passed the check. ":"";
  if(slots.Any(s=>s.Repairable))body+="Repair backs up damaged copies to this PC and clears their space. ";
  if(unknown>0)body+="Unrecognized data was left untouched. ";
  body+=available?"You can keep saving settings.":"Keep your PC profiles. Temporary changes still work.";
  return(title,body);
 }
 internal static string Backup(Firmware.Command send,Slot slot,string folder,Action<int> progress){
   var bytes=new byte[16384];
   for(int pos=0;pos<bytes.Length;pos+=10){
    send(1,0x7a10+slot.Id,BitConverter.GetBytes((ushort)pos)).AsSpan(0,Math.Min(10,bytes.Length-pos)).CopyTo(bytes.AsSpan(pos));
    if(pos%200==0)progress(pos*100/bytes.Length);
   }
   if(Firmware.Crc(bytes)!=slot.Sum)throw new IOException("Backup did not match the mouse. Nothing was erased.");
   var path=Path.Combine(folder,$"slot-{slot.Id}.bin");
   using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}
   if(!bytes.SequenceEqual(File.ReadAllBytes(path)))throw new IOException("Backup verification failed. Nothing was erased.");
   return path;
 }
 internal static bool Blocked(Slot[] slots)=>slots.Count(s=>s.Current&&s.Kind==1)==1&&slots.Count(s=>!s.Current&&s.Kind==3)==5;
 internal static bool Reclaim(Firmware.Command send,Slot[] scan,string folder,Action<int> progress,Func<string,bool> confirm){
  if(!Blocked(scan)||!Scan(send).SequenceEqual(scan))throw new IOException("Storage changed. Check again.");
  Slot candidate=null;
  foreach(var s in scan.Where(s=>s.Id>=2&&!s.Current)){
   var info=send(1,0x7a30+s.Id,null);
   if(!info.AsSpan(4).SequenceEqual("BACKUP"u8)||BitConverter.ToUInt32(info)!=s.Sum)continue;
   candidate=s;break;
  }
  if(candidate==null)throw new IOException("No eligible reserve. Check that the mouse has TX 4.7.1.");
  var slot=candidate;
  Directory.CreateDirectory(folder);
  var path=Backup(send,slot,folder,progress);
  if(!confirm(path))return false;
  if(!Scan(send).SequenceEqual(scan)||Firmware.Crc(File.ReadAllBytes(path))!=slot.Sum)
   throw new IOException("Storage or backup changed. Check again.");
  var key=new byte[12];BitConverter.GetBytes(slot.Sum).CopyTo(key,0);"FREE471!"u8.CopyTo(key.AsSpan(4));
  send(1,0x7a40+slot.Id,key);
  if(Read(send,slot.Id).Kind!=0)throw new IOException("Could not verify the cleared area. Check again.");
  return true;
 }
 internal static void Repair(Firmware.Command send,Slot[] scan,string folder,Action<int> progress){
  var targets=scan.Where(s=>s.Repairable).ToArray();
  if(targets.Length==0)return;
  if(!Scan(send).SequenceEqual(scan))throw new IOException("Storage changed. Run the check again.");
  Directory.CreateDirectory(folder);
  int done=0;
  foreach(var slot in targets){
   Backup(send,slot,folder,p=>progress((done*100+p)/targets.Length));
   done++;
  }
  if(!Scan(send).SequenceEqual(scan))throw new IOException("Storage changed. Run the check again.");
  progress(100);
  foreach(var slot in targets){
   var key=new byte[12];BitConverter.GetBytes(slot.Sum).CopyTo(key,0);"REPAIR47"u8.CopyTo(key.AsSpan(4));
   send(1,0x7a20+slot.Id,key);
   if(Read(send,slot.Id).Kind!=0)throw new IOException("Could not verify the repair. Run the check again.");
  }
 }
}
partial class Main {
 void CheckStorage(){
  if(exclusive||closing)return;
  var body=new StackPanel{Margin=new Thickness(24),Resources=Resources};
  var dialog=new Window{Title="OMMMOM Control   /   Storage",Owner=this,Icon=Icon,Background=B(Dark),
   Foreground=Brushes.White,Width=465,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=body};
  var title=new TextBlock{FontSize=21,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
  var note=new TextBlock{FontSize=15,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,18),Foreground=B(Dim)};
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  var close=ButtonFor("Close",()=>dialog.Close());
  Storage.Slot[] scan=null;
  bool busy=false;
  Button repair=null; repair=ButtonFor("Back up and repair",()=>{
   if(Storage.Blocked(scan)){RunCheck(true);return;}
   if(MessageBox.Show(dialog,"Back up the damaged copies to this PC, then erase only those copies from the mouse? Valid profiles and unfamiliar data will stay in place.","Repair storage",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)RunCheck(true);
  },true);
  repair.Margin=new Thickness(0,0,10,0);
  body.Children.Add(title);body.Children.Add(note);body.Children.Add(row);
  row.Children.Add(repair);row.Children.Add(close);
  dialog.Closing+=(_,e)=>e.Cancel=busy;
  async void RunCheck(bool fix){
   if(busy)return;
   bool reclaim=fix&&Storage.Blocked(scan),cancelled=false;
   busy=true;exclusive=true;close.IsEnabled=false;repair.Visibility=Visibility.Collapsed;
   title.Text=fix?"Backing up\u2026":"Checking storage\u2026";title.Foreground=Brushes.White;
   note.Text="Keep the mouse awake and the receiver connected.";
   var dir=Path.Combine(Path.GetDirectoryName(Library.PathName),"Storage backups",DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff"));
   IProgress<int> status=new Progress<int>(p=>{if(busy)title.Text=p==100?"Verifying repair\u2026":$"Backing up\u2026  {p}%";});
   try{
    await latest;
    await radio.WaitAsync();
    try{
     scan=await Task.Run(()=>{
      using var h=OpenLink();
      Firmware.Command send=(op,i,b)=>Exchange(h,op,i,b);
      if(reclaim)cancelled=!Storage.Reclaim(send,scan,dir,status.Report,path=>Dispatcher.Invoke(()=>
       MessageBox.Show(dialog,"Backup verified. Free one 16 KB reserve area for future saves? This permanently clears unfamiliar data that may belong to other firmware. Your saved profile stays in place. The backup is a raw file and cannot be imported in Control.\n\n"+path,"Free space on mouse?",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes));
      else if(fix)Storage.Repair(send,scan,dir,status.Report);
      return Storage.Scan(send);
     });
    }finally{radio.Release();}
    if(device.Text=="Receiver disconnected")State("Receiver connected","Storage check completed.",Mint);
    var result=Storage.Summary(scan);
    title.Text=cancelled?"Backup saved. Nothing cleared.":reclaim?"Space ready for saves":fix?"Repair verified":result.title;note.Text=result.body;
    if(fix)note.Text+="\n\nBackup saved in "+dir;
    bool damaged=scan.Any(s=>s.Repairable);
    title.Foreground=B(damaged||scan.Any(s=>s.Current&&s.Kind!=1)||!scan.Any(s=>s.Kind<2&&!s.Current)?Gold:Mint);
    if(Storage.Blocked(scan)){
     if(!fix)note.Text="Your saved profile is intact. All five other areas contain unfamiliar data. Back up one reserve area first. You will decide whether to clear it afterward.";
     repair.Content="Back up one area";
     repair.Visibility=Visibility.Visible;
    }else if(damaged)repair.Visibility=Visibility.Visible;
   }catch(Exception e){
    title.Foreground=B(Gold);title.Text=fix?"Repair unconfirmed":"Check unavailable";
    note.Text=e.Message+(Directory.Exists(dir)?"\n\nBackup folder "+dir:"");
   }finally{busy=false;exclusive=false;close.IsEnabled=true;}
  }
  dialog.Loaded+=(_,_)=>RunCheck(false);
  dialog.ShowDialog();
 }
}

