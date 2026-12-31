using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Controls;


partial class Main {

 TextBlock batteryDetail;
 string powerInfo="Waiting for the receiver…";
 bool warned20,warned10;

 // Approximate resting curve for a conventional 4.2 V single cell.
 static readonly (int mv,int pct)[] curve={
  (3300,0),(3500,5),(3600,10),(3700,20),(3750,30),(3800,40),
  (3850,50),(3900,60),(3980,70),(4050,80),(4130,90),(4200,100)};
 static int ChargeEstimate(int mv){
  if(mv<=curve[0].mv)return 0;
  for(int i=1;i<curve.Length;i++){
   var a=curve[i-1];var b=curve[i];
   if(mv<=b.mv)return a.pct+(int)Math.Round((double)(mv-a.mv)*(b.pct-a.pct)/(b.mv-a.mv));
  }
  return 100;
 }
 int BatteryAlert(int pct){
  if(pct>=24)warned20=false;
  if(pct>=14)warned10=false;
  int alert=pct<=10&&!warned10?10:pct<=20&&!warned20?20:0;
  if(pct<=20)warned20=true;
  if(pct<=10)warned10=true;
  return alert;
 }
 void PowerDisplay(string label,string info,string color,int level=-2){
  UpdateGauge(level,label);
  powerBadge.Background=B(level>=0&&level<=20?(level<=10?"#592424":"#49351C"):"#19202B");
  powerLabel.Text=label;
  powerLabel.Foreground=B(color);
  powerLabel.ToolTip=powerInfo=info;
  if(batteryDetail!=null)batteryDetail.Text=info;

 }
 bool lastMaximum;
 void ShowBattery(byte[] r){
  if(!testing)RecordBattery(r,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
  int stage=r==null||r[24]!=1||r[26]!=0xb4?-1:(r[27]&128)==0?-2:(r[27]>>2)&7;
  sleepStatus=stage==-2?"Sleep status requires Mouse TX 4.5":stage>=0&&stage<stages.Length?"Mouse  ·  "+stages[stage]:"Sleep status unavailable";
  if(r==null)lastMaximum=false;
  else if(r[24]==1 && r[26]==0xb4)lastMaximum=stage==4 && (r[27]&3)==2;
  if(r!=null && r[24]!=1 && lastMaximum){
   sleepStatus="Last seen in Maximum saving. Press a button to wake.";
   if(sleepDetail!=null)sleepDetail.Text=sleepStatus;
   PowerDisplay("Possibly asleep","Radio silent after Maximum saving. Press and release a mouse button to reconnect.",Dim);
   return;
  }
  if(sleepDetail!=null)sleepDetail.Text=sleepStatus;
  if(r==null||r[24]!=1||r[26]!=0xb4){
   PowerDisplay("Battery —",r==null?"Receiver unavailable.":r[24]!=1?"Mouse offline or asleep. Press a button to wake.":"Waiting for battery data. Both boards need firmware 4.3 or newer.",Dim);
   return;
  }
  int mv=r[28]|r[29]<<8;
  bool valid=mv>=2500&&mv<=4350;
  int pct=ChargeEstimate(mv);
  string value=$"{pct}%  ·  {mv/1000.0:F3} V";
  if((r[27]&3)==1){
   PowerDisplay(valid?$"USB · last {pct}%":"USB power",valid?"USB power  ·  Last battery reading "+value:"USB power  ·  No previous battery reading",Mint,-1);
  }else if((r[27]&3)==2&&valid){
   PowerDisplay(pct<=20?$"Low battery {pct}%":$"Battery {pct}%","On battery  ·  "+value,pct<=10?"#FF9077":pct<=20?Gold:Mint,pct);
   int threshold=BatteryAlert(pct);
   if(threshold!=0)AlertBattery("OMMMOM  ·  Low battery",
    $"Estimated battery level is {pct}% ({mv/1000.0:F2} V).");
  }else PowerDisplay("Battery —","Battery voltage unavailable.",Dim);
 }
 async void PollBattery(){
  if(closing||exclusive||!radio.Wait(0))return;
  byte[] reading=null;
  try{
   reading=await Task.Run(()=>{
    using var h=OpenLink();
    var report=new byte[32];
    return Query(h,report)?report:null;
   });
  }catch(IOException){ /* A disconnected receiver is normal. */ }
  finally{radio.Release();}
  if(!closing)ShowBattery(reading);
 }
 void CheckBattery(){
  void Expect(bool success){if(!success)throw new Exception("Battery regression: "+powerInfo);}
  int previous=-1;
  foreach(var (level,expected) in new[]{(21,-1),(20,20),(10,10),(0,0),(-1,0),(-2,0),(19,19),(20,20),(21,-1),(-1,-1)}){
   previous=TrayNumber(level,previous);Expect(previous==expected);
  }
  foreach(int level in new[]{-2,-1,0,5,10,20,21,40,60,80,99,100}){
   using var icon=GaugeIcon(level,TrayNumber(level,-1));
   Expect(icon.Handle!=IntPtr.Zero);
   using var preview=icon.ToBitmap();preview.Save("gauge"+level+".png");
  }
  var r=new byte[32];r[24]=1;r[26]=0xb4;
  void Sample(int flags,int mv){
   r[27]=(byte)flags;r[28]=(byte)mv;r[29]=(byte)(mv>>8);ShowBattery(r);
  }
  Sample(1,4633);Expect(!powerInfo.Contains("%"));
  Sample(1,3700);Expect(powerInfo.Contains("Last")&&powerInfo.Contains("20%")&&!warned20);
  Sample(2,4633);Expect(!powerInfo.Contains("%"));
  Expect(BatteryAlert(20)==20&&BatteryAlert(19)==0&&BatteryAlert(10)==10&&BatteryAlert(10)==0);
  Expect(BatteryAlert(21)==0&&BatteryAlert(20)==0&&BatteryAlert(24)==0&&BatteryAlert(9)==10&&BatteryAlert(16)==0);
  for(int i=0;i<5;i++){
   Sample(130+4*i,3900);Expect(sleepStatus.EndsWith(stages[i])&&powerLabel.Text=="Battery 60%");
  }
  r[24]=0;ShowBattery(r);Expect(powerLabel.Text=="Possibly asleep");
  r[24]=1;Sample(130,3900);Expect(powerLabel.Text=="Battery 60%" && !lastMaximum);
  Sample(2,3600);Expect(powerLabel.Text=="Low battery 10%");
  Sample(2,3903);Expect(powerInfo.Contains("60%"));
  r[24]=0;ShowBattery(r);Expect(!powerInfo.Contains("%"));
  r[24]=1;r[26]=0;ShowBattery(r);Expect(!powerInfo.Contains("%"));
  r[26]=0xb4;Sample(2,3903);
 }
}
