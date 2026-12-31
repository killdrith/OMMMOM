using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using D=System.Drawing;
using Forms=System.Windows.Forms;

partial class Main {
 Forms.NotifyIcon gauge;
 D.Icon gaugeImage;
 int gaugeState=int.MinValue;
 Window powerPopup;

 [DllImport("user32.dll",EntryPoint="DestroyIcon")]
 static extern bool ReleaseGaugeIcon(IntPtr handle);

 // -2 = offline, -1 = USB, 0..100 = live battery estimate.
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
 static extern int ReadNoticeStyle(IntPtr window,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
 static extern int WriteNoticeStyle(IntPtr window,int index,int style);
 static D.Color TrayColor(int level){
  if(level==-2)return D.Color.SlateGray;
  if(level==-1)return D.Color.LightSkyBlue;
  if(level<=10)return D.Color.Salmon;
  if(level<=20)return D.Color.Orange;
  // Amber through green to turquoise as the estimate rises.
  var start=level<=60?D.Color.Orange:D.Color.FromArgb(99,221,120);
  var end=level<=60?D.Color.FromArgb(99,221,120):D.Color.Turquoise;
  int t=level<=60?level-20:level-60;
  int Mix(int a,int b)=>a+(b-a)*t/40;
  return D.Color.FromArgb(Mix(start.R,end.R),Mix(start.G,end.G),Mix(start.B,end.B));
 }
 static D.Icon GaugeIcon(int level,int number=-1){
  int size=Math.Max(16,Forms.SystemInformation.SmallIconSize.Width);
  using var bmp=new D.Bitmap(size,size);
  var tint=TrayColor(level);
  if(number<0){
   using var stream=Application.GetResourceStream(new Uri("mouse.ico",UriKind.Relative)).Stream;
   using var head=new D.Icon(stream,size,size);
   using(var g=D.Graphics.FromImage(bmp))g.DrawIcon(head,new D.Rectangle(0,0,size,size));
   // The original orange artwork has a near-full red channel and dark ink.
   for(int y=0;y<size;y++)for(int x=0;x<size;x++){
    var pixel=bmp.GetPixel(x,y);
    int Tone(int c)=>30+(c-30)*Math.Clamp((int)pixel.R-30,0,223)/223;
    bmp.SetPixel(x,y,D.Color.FromArgb(pixel.A,Tone(tint.R),Tone(tint.G),Tone(tint.B)));
   }
  }else{
    using var g=D.Graphics.FromImage(bmp);
    g.Clear(tint);
    g.ScaleTransform(size/16f,size/16f);
    using var font=new D.Font("Arial",13,D.FontStyle.Bold,D.GraphicsUnit.Pixel);
    using var fmt=new D.StringFormat{Alignment=D.StringAlignment.Center,LineAlignment=D.StringAlignment.Center,FormatFlags=D.StringFormatFlags.NoClip|D.StringFormatFlags.NoWrap};
    g.TextRenderingHint=D.Text.TextRenderingHint.AntiAliasGridFit;
    g.DrawString(number.ToString(),font,D.Brushes.Black,new D.PointF(8,8),fmt);
  }
  var handle=bmp.GetHicon();
  try{using var wrapper=D.Icon.FromHandle(handle);return (D.Icon)wrapper.Clone();}
  finally{ReleaseGaugeIcon(handle);}
 }
 int trayNumber=-1;
 static int TrayNumber(int level,int previous){
  if(level<0)return previous;
  return level<=20?level:-1;
 }
 void UpdateGauge(int level,string label){
  if(gauge==null)return;
  int number=TrayNumber(level,trayNumber);
  if(level<0&&number>=0)label=(level==-1?"USB power":"Battery unavailable")+" · last "+number+"%";
  gauge.Text="OMMMOM Control  ·  "+label;
  if(level==gaugeState&&number==trayNumber)return;
  var image=GaugeIcon(level,number);
  trayNumber=number;
  gauge.Icon=image;
  gaugeImage?.Dispose();gaugeImage=image;gaugeState=level;
 }
 void AlertBattery(string title,string body){
  if(testing||closing||gauge==null)return;
  // Keep a visible warning even if the shell suppresses its notification.
  const int width=330,height=94;
  powerPopup?.Close();
  var work=SystemParameters.WorkArea;
  var content=new StackPanel();
  content.Children.Add(new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=B(Gold)});
  content.Children.Add(new TextBlock{Text=body,Margin=new Thickness(0,5,0,0),FontSize=14,TextWrapping=TextWrapping.Wrap,Foreground=B("White")});
  var notice=powerPopup=new Window{
   Width=width,Height=height,Left=work.Right-width-16,Top=work.Top+16,
   WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
   AllowsTransparency=true,Background=System.Windows.Media.Brushes.Transparent,ShowActivated=false,Focusable=false,Topmost=true,IsHitTestVisible=false,
   Content=new Border{Background=B("#19202B"),BorderBrush=B(Gold),BorderThickness=new Thickness(3,0,0,0),Padding=new Thickness(14,10,14,10),Child=content}
  };
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
  timer.Tick+=(_,_)=>notice.Close();
  notice.Closed+=(_,_)=>{timer.Stop();if(powerPopup==notice)powerPopup=null;};
  // Keep this independent of Windows notification preferences.
  notice.SourceInitialized+=(_,_)=>{
   var hwnd=new System.Windows.Interop.WindowInteropHelper(notice).Handle;
   // Pass clicks through the layered window and never activate it.
   WriteNoticeStyle(hwnd,-20,ReadNoticeStyle(hwnd,-20)|0x20|0x08000000);
  };
  notice.Show();timer.Start();
  gauge.ShowBalloonTip(8000,title,body,Forms.ToolTipIcon.Warning);
 }
 void TestBatteryAlert()=>AlertBattery("OMMMOM  ·  Battery alert test","Test only. Your mouse settings and battery reading have not changed.");

 async void CheckTray(){
  try{
   testing=false;SetupTray();
   var r=new byte[32];r[24]=1;r[26]=0xb4;r[27]=2;r[28]=0x3f;r[29]=15;ShowBattery(r);
   if(!gauge.Visible||gaugeState!=60||!gauge.Text.Contains("60%"))throw new Exception("Tray initialization");
   ShowActivated=false;
   Show();
   if(!ViewerVisible()||ViewerRequest(true)[9]!=1||ViewerRequest(false)[9]!=0)throw new Exception("Viewer start");
   WindowState=WindowState.Minimized;
   if(ViewerVisible())throw new Exception("Viewer minimized");
   WindowState=WindowState.Normal;
   Close();
   if(ViewerVisible())throw new Exception("Viewer hidden");
   if(IsVisible||gauge?.Visible!=true||closing)throw new Exception("Close to tray failed");
   gauge.ContextMenuStrip.Items[0].PerformClick();
   if(!ViewerVisible())throw new Exception("Reopen failed");
   Close();
   if(!Environment.GetCommandLineArgs().Contains("--lifecycle")){
   TestBatteryAlert();
   await System.Threading.Tasks.Task.Delay(800);
   if(powerPopup?.IsVisible!=true||powerPopup.IsActive)throw new Exception("Popup visibility or focus");
   await System.Threading.Tasks.Task.Delay(8000);
   if(powerPopup!=null)throw new Exception("Popup timeout");
   }
   var items=gauge.ContextMenuStrip.Items;
   items[items.Count-1].PerformClick();
   if(gauge!=null)throw new Exception("Exit failed");
  }catch(Exception ex){Console.Error.WriteLine(ex);Application.Current.Shutdown(1);}
 }
}
