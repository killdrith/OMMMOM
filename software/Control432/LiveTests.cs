using System;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Linq;
partial class Main {
 void CheckWheelLabels(){
  if(wheelValues[0].Text!="Ctrl+A"||wheelValues[1].Text!="Heal"||wheelValues[2].Text!="Middle click")
   throw new Exception("Wheel assignment labels");
  foreach(double zoom in new[]{48d,100,145,230}){
   width=zoom;
   foreach(double angle in new[]{0d,.68}){
    pitch=angle;
    for(int i=0;i<360;i++){
     yaw=i*Math.PI/180;
     CameraUpdate();
     if(i==0&&wheelLayer.Opacity>0)throw new Exception("Wheel labels facing away");
     if(i==180&&zoom==145&&wheelLayer.Opacity<.99)throw new Exception("Missing wheel overlay");
     if(wheelLayer.Opacity==0)continue;
     var transform=(System.Windows.Media.TranslateTransform)wheelCard.RenderTransform;
     if(transform.X<0||transform.Y<0||transform.X+cardWidth>scene.ActualWidth||transform.Y+cardHeight>scene.ActualHeight)
      throw new Exception("Clipped wheel labels");
     double x=scene.ActualWidth/2+scene.ActualWidth/camera.Width*(tread.X*Math.Cos(yaw)-tread.Z*Math.Sin(yaw));
     if(Math.Abs(x-wheelLeader.X2)>.001||Math.Abs(x-wheelLeader.X1)<5)throw new Exception("Wheel anchor alignment");
    }
   }
  }
 }
 void CheckLabelMotion(Grid grid){
  // One second of turntable motion across a fractional-pixel boundary.
  pitch=0;width=145;
  double previous=0;
  double[] initial=new double[9];
  double drift=0;
  for(int frame=0;frame<=30;frame++){
   yaw=-.24+frame*2*Math.PI/(30*SecondsPerTurn);
   CameraUpdate();grid.Measure(new System.Windows.Size(1190,802));grid.Arrange(new System.Windows.Rect(0,0,1190,802));grid.UpdateLayout();
   var label=(Image)labels.Children[0];
   var point=label.TranslatePoint(new System.Windows.Point(label.ActualWidth/2,label.ActualHeight/2),labels);
   double expected=scene.ActualWidth/2+scene.ActualWidth/camera.Width*
    (centers[0].X*Math.Cos(yaw)-centers[0].Z*Math.Sin(yaw));
   if(Math.Abs(point.X-expected)>.001||frame>0&&Math.Abs(previous-point.Y)>.001)
    throw new Exception($"Unstable label projection {point} {expected} {label.ActualWidth} {label.Width} {frame} {label.RenderTransform}");
   previous=point.Y;
   var frameImage=new System.Windows.Media.Imaging.RenderTargetBitmap((int)labels.ActualWidth,(int)labels.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   frameImage.Render(labels);
   for(int i=0;i<9;i++){
    var tile=(Image)labels.Children[i];
    var center=tile.TranslatePoint(new System.Windows.Point(tile.ActualWidth/2,tile.ActualHeight/2),labels);
    int left=(int)Math.Round(center.X-tile.Width/2),top=(int)Math.Round(center.Y-tile.Height/2);
    int w=(int)Math.Ceiling(tile.Width),h=(int)Math.Ceiling(tile.Height);
    byte[] pixels=new byte[w*h*4];
    frameImage.CopyPixels(new System.Windows.Int32Rect(left,top,w,h),pixels,w*4,0);
    double mass=0,moment=0;
    for(int j=0;j<w*h;j++){
     double alpha=pixels[j*4+3];mass+=alpha;moment+=alpha*(left+j%w+.5-center.X);
    }
    if(mass==0)throw new Exception("Empty label");
    if(frame==0)initial[i]=moment/mass;
    drift=Math.Max(drift,Math.Abs(moment/mass-initial[i]));
    if(drift>.35)throw new Exception($"Label drift {drift}");
   }
  }
 }
 void CheckLive(){
  if(!testing)throw new Exception();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
  void Wait(Task task){
   var f=new DispatcherFrame();
   task.ContinueWith(_=>Dispatcher.BeginInvoke(new Action(()=>f.Continue=false)));
   Dispatcher.PushFrame(f);task.GetAwaiter().GetResult();
  }
  var foot=((System.Windows.Media.Media3D.MeshGeometry3D)models[12].Geometry).Positions;
  if(foot.Count(p=>Math.Abs(p.Y)<.0001)<3000||foot.Min(p=>p.Y)<-.0001)throw new Exception("Base plane");
  for(int step=0;step<72;step++){
   Advance(SecondsPerTurn/72);
   if(Math.Abs(camera.LookDirection.Y)>1e-7||camera.UpDirection.Y!=1)throw new Exception("Tilted orbit");
  }
  ResetView();
  double angle=yaw;
  Advance(22.5);
  if(Math.Abs(yaw-angle-Math.PI/2)>1e-6)throw new Exception("Rotation speed");
  for(int i=0;i<9;i++){
   pads[i].RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
   Advance(3);
   if(rotating||yaw!=0||pitch!=0||selected!=i||width!=145)throw new Exception("Side view");
  }
  Page(1);
  if(!rotating)throw new Exception("Rotation resume");
  PausePreview();pitch=.4;Advance(4);
  PausePreview();Advance(4.99);
  if(rotating||pitch!=.4)throw new Exception("Early camera resume");
  dragging=true;Advance(6);dragging=false;
  if(rotating)throw new Exception("Drag interrupted");
  Advance(.02);
  if(!rotating||pitch!=0)throw new Exception("Idle camera resume");
  ChooseThumb(0);Advance(5.1);
  if(!rotating)throw new Exception("Idle selection resume");
  PausePreview(true);draftError="Incomplete";Advance(6);
  if(rotating)throw new Exception("Assignment interrupted");
  Page(2);
  home.RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
  if(!rotating||yaw!=angle)throw new Exception("View reset");
  int sends=0,active=0;
  var started=new TaskCompletionSource<bool>();
  var resume=new ManualResetEventSlim();
  Profile last=null;
  bool wrong=false;
  simulate=(p,save,restore,progress)=>{
   if(Interlocked.Increment(ref active)!=1||save)wrong=true;
   sends++;
   if(sends==1){started.SetResult(true);if(!resume.Wait(3000))wrong=true;}
   last=p;
   Interlocked.Decrement(ref active);
   return (p??new Profile(),p!=null);
  };
  Page(0);Page(1);Page(2);
  if(revision!=0)throw new Exception("Unexpected change on navigation");
  var d=panel.Children.OfType<Slider>().Single();
  d.Value=1300;d.Value=1500;d.Value=1700;
  Wait(Task.WhenAny(started.Task,Task.Delay(3500)));
  if(!started.Task.IsCompleted)throw new Exception("Slider did not send "+revision+" "+status.Text);
  d.Value=1900;d.Value=2100;
  panel.Children.OfType<ComboBox>().Single().SelectedItem="250 Hz";
  Page(0);
  panel.Children.OfType<ComboBox>().Single().SelectedItem="Disabled";
  resume.Set();Wait(latest);
  if(sends!=2||last.Dpi!=2100||last.Hz!=250||last.Map[0]!="Disabled"||wrong)throw new Exception("Preview ordering");
  Explicit("restore");Wait(latest);
  if(sends!=3||last!=null||P.Dpi!=1250||lib.Items.Count!=2)throw new Exception("Restore");
  P.Macros["Demo"]="Tap B";
  Page(0);
  panel.Children.OfType<ComboBox>().Single().SelectedItem="Macro";
  panel.Children.OfType<StackPanel>().Single().Children.OfType<ComboBox>().Single().SelectedItem="Demo";
  Wait(latest);
  if(last.Map[0]!="Macro \u00b7 Demo"||draftError!=null)throw new Exception("Macro selection");
  macroName="Demo";Page(1);
  var body=panel.Children.OfType<TextBox>().Last();
  body.Text="Tap";if(draftError==null||P.Macros["Demo"]!="Tap B")throw new Exception("Invalid draft");
  body.Text="Tap Z";Wait(latest);
  if(last.Macros["Demo"]!="Tap Z")throw new Exception("Macro update");
  Page(0);
  var mode=panel.Children.OfType<ComboBox>().Single();
  if((string)mode.SelectedItem!="Macro")throw new Exception("Macro reload");
  mode.SelectedItem="Key or shortcut";
  panel.Children.OfType<StackPanel>().Single().Children.OfType<DockPanel>().Single().Children.OfType<ComboBox>().Single().SelectedItem="A";
  Wait(latest);if(last.Map[0]!="A")throw new Exception("Key assignment");
  var picker=panel.Children.OfType<StackPanel>().Single().Children.OfType<DockPanel>().Single().Children.OfType<ComboBox>().Single();
  picker.SelectedItem="F24";
  if(legends[0].Text!="F24")throw new Exception("Live label");
  Wait(latest);
  SetLights(0x3fff);
  if(Array.Exists(held,x=>!x))throw new Exception("Missing physical highlights");
  SetLights(0x1002);
  if(held[0]||!held[1]||!held[12]||held[13])throw new Exception("Physical identity");
  SetLights(0);
  if(Array.Exists(held,x=>x))throw new Exception("Stuck highlight");
  for(int i=9;i<12;i++){
   ChooseWheel(i);
   panel.Children.OfType<ComboBox>().Single().SelectedItem="Disabled";
   Wait(latest);
   if(wheelValues[i-9].Text!="Disabled")throw new Exception("Stale wheel label");
   if(last[i]!="Disabled"||last.Map[0]!="F24")throw new Exception("Live wheel assignment");
  }
  ChooseThumb(0);
  simulate=(_,_,_,_)=>throw new Exception("No receiver");
  Preview();Wait(latest);
  if(retryLink.Visibility!=System.Windows.Visibility.Visible)throw new Exception("Missing retry");
  simulate=null;lib=new();RefreshList();Page(0);
  State("Edit a setting to try it on the mouse","Open Device to read the current mouse settings or restore the last saved profile.",Dim);
 }
}








