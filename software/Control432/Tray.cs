using System;
using System.Windows;
using Forms=System.Windows.Forms;


partial class Main {
 bool exitRequested;
 void SetupTray(){
  if(testing)return;
  var menu=new Forms.ContextMenuStrip();
  var tray=gauge=new Forms.NotifyIcon{ContextMenuStrip=menu};
  UpdateGauge(-2,"Battery unavailable");
  void RestoreWindow(){
   if(closing)return;
   if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
   Show();Activate();
  }
  tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)RestoreWindow();};
  menu.Items.Add("Open Control",null,(_,_)=>RestoreWindow());
  menu.Items.Add("Device",null,(_,_)=>{RestoreWindow();if(!closing&&page!=4)Page(4);});
  menu.Items.Add("Test battery alert",null,(_,_)=>TestBatteryAlert());
  Closing+=Finish;
  Application.Current.SessionEnding+=(_,_)=>exitRequested=true;
  menu.Items.Add("Exit",null,(_,_)=>{
   if(closing)return;
   exitRequested=true;
   Close();
  });
  Closed+=(_,_)=>{
   powerPopup?.Close();
   tray.Visible=false;tray.Dispose();gauge=null;
   gaugeImage?.Dispose();menu.Dispose();
  };
  tray.Visible=true;
 }
}
